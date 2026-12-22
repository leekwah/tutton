using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace Tutton.Services;

/// <summary>GitHub Releases에 올라온 새 버전.</summary>
public sealed record Release(Version Version, Uri Url, long Size, string Sha256);

/// <summary>업데이트하지 못한 이유. Message를 그대로 화면에 보여 준다.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// 새 버전을 찾고, 내려받아 확인하고, 실행 중인 exe와 바꾼다. 부르기 전에는 인터넷에 접속하지 않는다.
/// 새 파일은 내용을 다 확인한 뒤에만 exe 자리에 넣으므로, 그 전에 무엇이 실패해도 지금 exe는 그대로다.
/// </summary>
public sealed class Updater
{
    /// <summary>업데이트로 다시 켜졌다는 표시. 이전 앱이 끝나기를 기다리게 한다.</summary>
    public const string RestartArgument = "--updated";

    private const string LatestUrl = "https://api.github.com/repos/leekwah/tutton/releases/latest";
    private const string DownloadUrl = "https://github.com/leekwah/tutton/releases/download/";
    private const string AssetName = "Tutton.exe";
    private const string HashPrefix = "sha256:";

    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly HttpClient _http = new() { Timeout = Timeout.InfiniteTimeSpan }; // 기다리는 시간은 아래에서 따로 잰다.
    private readonly string _exe = Environment.ProcessPath!;

    public Updater() => _http.DefaultRequestHeaders.UserAgent.ParseAdd(AssetName); // GitHub는 이름 없는 요청을 거절한다.

    /// <summary>지금 버전. Tutton.csproj의 Version에서 온다.</summary>
    public static Version CurrentVersion { get; } = Normalize(Assembly.GetExecutingAssembly().GetName().Version!);

    // 이름 바꾸기만으로 끝나도록 exe와 같은 폴더에 둔다. 사용자가 만들었을 법한 이름은 피한다.
    private string NewFile => _exe + ".tutton-new";
    private string OldFile => _exe + ".tutton-old";

    /// <summary>지금보다 새로운 버전. 없으면 null.</summary>
    public async Task<Release?> FindAsync()
    {
        GitHubRelease? latest;
        try
        {
            using var timeout = new CancellationTokenSource(Patience);
            using var response = await _http.GetAsync(LatestUrl, timeout.Token);
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new UpdateException("아직 공개된 버전이 없어요.");
            ThrowIfRefused(response);
            latest = JsonSerializer.Deserialize<GitHubRelease>(await response.Content.ReadAsStringAsync(timeout.Token), Options);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException)
        {
            throw new UpdateException("GitHub에 연결하지 못했어요. 인터넷 연결을 확인해 주세요.", e);
        }
        catch (JsonException e)
        {
            throw new UpdateException("GitHub의 답을 읽지 못했어요. 나중에 다시 해 주세요.", e);
        }

        if (!Version.TryParse(latest?.TagName?.TrimStart('v'), out var tag))
            throw new UpdateException("새 버전의 번호를 읽지 못했어요.");
        var version = Normalize(tag);
        if (version <= CurrentVersion)
            return null;

        var asset = latest.Assets?.FirstOrDefault(a => a.Name == AssetName);
        if (asset is not { Size: > 0, Digest: { } digest, BrowserDownloadUrl: { } url }
            || !digest.StartsWith(HashPrefix, StringComparison.Ordinal)
            || !url.StartsWith(DownloadUrl, StringComparison.Ordinal))
            throw new UpdateException("새 버전이 있지만 받을 파일이 아직 준비되지 않았어요.");
        return new Release(version, new Uri(url), asset.Size, digest[HashPrefix.Length..]);
    }

    /// <summary>새 exe를 옆에 내려받고 온전한지 확인한다. 실패하거나 취소하면 받던 파일을 지운다.</summary>
    /// <param name="progress">받은 정도(0~100). 값이 바뀔 때만 알린다.</param>
    public async Task DownloadAsync(Release release, IProgress<int> progress, CancellationToken cancel)
    {
        // Visual Studio나 dotnet run으로 만든 exe는 옆의 Tutton.dll을 켜는 껍데기라서 바꾸면 안 된다.
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "Tutton.dll")))
            throw new UpdateException("개발용으로 실행한 앱은 업데이트할 수 없어요.");
        try
        {
            await SaveAsync(release, progress, cancel);
            await VerifyAsync(release, cancel);
        }
        catch (Exception e)
        {
            TryDelete(NewFile);
            cancel.ThrowIfCancellationRequested();
            if (e is UnauthorizedAccessException)
                throw new UpdateException("이 폴더에 파일을 쓸 수 없어요. Tutton.exe를 다른 폴더로 옮긴 뒤 다시 해 주세요.", e);
            if (e is IOException)
                throw new UpdateException("새 파일을 저장하지 못했어요. 디스크에 빈 공간이 있는지 확인해 주세요.", e);
            throw;
        }
    }

    private async Task SaveAsync(Release release, IProgress<int> progress, CancellationToken cancel)
    {
        // 폴더에 쓸 수 있는지 먼저 알 수 있도록 접속하기 전에 파일부터 만든다.
        await using var file = new FileStream(NewFile, FileMode.Create, FileAccess.Write, FileShare.None);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(Patience);
        HttpResponseMessage? response = null;
        try
        {
            // https에서 http로 넘기는 주소는 HttpClient가 따라가지 않는다.
            response = await FromNetwork(() => _http.GetAsync(release.Url, HttpCompletionOption.ResponseHeadersRead, timeout.Token), cancel);
            ThrowIfRefused(response);
            await using var body = await FromNetwork(() => response.Content.ReadAsStreamAsync(timeout.Token), cancel);

            var buffer = new byte[128 * 1024];
            long received = 0;
            var shown = -1;
            while (true)
            {
                // 전체 시간은 재지 않는다. 느려도 조금씩 오고 있으면 계속 받고, 한동안 아무것도 오지 않으면 그만둔다.
                timeout.CancelAfter(Patience);
                var count = await FromNetwork(() => body.ReadAsync(buffer, timeout.Token).AsTask(), cancel);
                if (count == 0)
                    break;
                received += count;
                if (received > release.Size)
                    throw Damaged();
                await file.WriteAsync(buffer.AsMemory(0, count), cancel);
                var percent = (int)(received * 100 / release.Size);
                if (percent != shown)
                    progress.Report(shown = percent);
            }
            file.Flush(flushToDisk: true);
        }
        finally
        {
            response?.Dispose();
        }
    }

    /// <summary>인터넷에서 난 오류를 파일을 쓰다가 난 오류와 구별한다. 사용자가 취소한 것은 그대로 던진다.</summary>
    private static async Task<T> FromNetwork<T>(Func<Task<T>> action, CancellationToken cancel)
    {
        try
        {
            return await action();
        }
        catch (Exception e) when (!cancel.IsCancellationRequested
                                  && e is HttpRequestException or IOException or OperationCanceledException)
        {
            throw new UpdateException("내려받다가 연결이 끊겼어요. 다시 해 주세요.", e);
        }
    }

    /// <summary>디스크에 적힌 파일을 다시 읽어 GitHub가 알려 준 크기, SHA-256, 버전과 맞는지 본다.</summary>
    private async Task VerifyAsync(Release release, CancellationToken cancel)
    {
        await using (var file = File.OpenRead(NewFile))
        {
            if (file.Length != release.Size
                || !Convert.ToHexString(await SHA256.HashDataAsync(file, cancel)).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw Damaged();
        }
        // 버전 번호를 올리지 않고 만든 exe가 올라오면 업데이트가 끝없이 되풀이된다.
        var info = FileVersionInfo.GetVersionInfo(NewFile);
        if (new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart) != release.Version)
            throw new UpdateException("받은 파일의 버전이 달라서 바꾸지 않았어요.");
    }

    /// <summary>
    /// 확인을 마친 새 exe를 지금 exe의 자리에 넣고 켠다. 실패하면 원래대로 되돌린다.
    /// 실행 중인 exe는 덮어쓸 수 없지만 이름은 바꿀 수 있다. 성공하면 앱을 바로 끝내야 한다.
    /// </summary>
    public void SwapAndStart()
    {
        try
        {
            StateStore.Retry(() => { File.Move(_exe, OldFile, overwrite: true); return true; });
            try
            {
                StateStore.Retry(() => { File.Move(NewFile, _exe); return true; });
                using var started = Process.Start(new ProcessStartInfo(_exe, RestartArgument)
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(_exe),
                });
            }
            catch
            {
                PutBack();
                throw;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            TryDelete(NewFile);
            throw new UpdateException("새 파일로 바꾸지 못해서 지금 버전을 그대로 두었어요. 잠시 뒤에 다시 해 주세요.", e);
        }
    }

    private void PutBack()
    {
        try
        {
            StateStore.Retry(() => { File.Move(OldFile, _exe, overwrite: true); return true; });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new UpdateException($"원래 파일을 되돌리지 못했어요. {Path.GetFileName(OldFile)}의 이름을 {Path.GetFileName(_exe)}로 바꿔 주세요.", e);
        }
    }

    /// <summary>지난 업데이트가 남긴 파일을 지운다. 이전 앱이 완전히 끝나기 전에는 지워지지 않아서 몇 번 더 해 본다.</summary>
    public async Task CleanUpAsync()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            if (TryDelete(NewFile) & TryDelete(OldFile))
                return;
            await Task.Delay(500);
        }
    }

    private static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path); // 파일이 없으면 아무 일도 하지 않는다.
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void ThrowIfRefused(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new UpdateException($"GitHub가 지금은 요청을 받지 않아요({(int)response.StatusCode}). 나중에 다시 해 주세요.");
    }

    private static UpdateException Damaged() => new("받은 파일이 온전하지 않아서 바꾸지 않았어요. 다시 해 주세요.");

    /// <summary>1.2와 1.2.0, 1.2.0.0을 같은 버전으로 본다.</summary>
    private static Version Normalize(Version version) => new(version.Major, version.Minor, Math.Max(0, version.Build));

    // GitHub API의 답에서 쓰는 것만 적는다.
    private sealed record GitHubRelease(string? TagName, List<GitHubAsset>? Assets);

    private sealed record GitHubAsset(string? Name, long Size, string? Digest, string? BrowserDownloadUrl);
}
