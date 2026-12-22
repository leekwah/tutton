using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using Tutton.Models;

namespace Tutton.Services;

/// <summary>앱 상태를 JSON 파일 하나로 읽고 쓴다. UI 스레드에서만 사용한다.</summary>
public sealed class StateStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // 기본 인코더는 한글을 \uXXXX로 바꾼다. 웹 페이지에 넣을 JSON이 아니므로 읽기 쉽게 둔다.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _path;

    private StateStore(string path, AppState state, string? backupPath)
    {
        _path = path;
        State = state;
        BackupPath = backupPath;
    }

    public static string DefaultPath => InAppData("Tutton");

    /// <summary>0.0.1까지 쓰던 자리.</summary>
    public static string OldPath => InAppData("TodoList");

    private static string InAppData(string folder) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), folder, "data.json");

    public AppState State { get; }

    /// <summary>이번 실행에서 손상된 파일을 발견해 옮겨 두었다면 그 경로.</summary>
    public string? BackupPath { get; }

    public event Action<Exception>? SaveFailed;

    /// <summary>
    /// 상태를 읽는다. JSON이 손상됐으면 백업하고 빈 상태로 시작한다.
    /// 파일이 잠겼거나 권한이 없는 경우는 손상이 아니므로 예외를 그대로 던진다.
    /// 그때 빈 목록으로 시작하면 다음 저장이 멀쩡한 파일을 덮어쓴다.
    /// </summary>
    /// <param name="oldPath">예전에 저장하던 자리. <paramref name="path"/>에 아직 파일이 없을 때만 여기 것을 가져온다.</param>
    public static StateStore Load(string path, string? oldPath = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (oldPath is not null && !File.Exists(path) && File.Exists(oldPath))
        {
            // 옮기지 않고 복사한다. 무엇이 잘못되어도 원본이 남고, 이전 버전으로 돌아가도 켜진다.
            // 읽지 못하면 예외가 그대로 나가 앱이 시작하지 않는다. 빈 목록으로 시작하면 다음부터는 가져오지 않게 된다.
            var old = Retry(() => File.ReadAllBytes(oldPath));
            Retry(() => { WriteSafely(path, stream => stream.Write(old)); return true; });
        }
        if (!File.Exists(path))
            return new StateStore(path, new AppState(), null);

        var bytes = Retry(() => File.ReadAllBytes(path));
        try
        {
            // 메모장이 붙인 BOM 때문에 손상으로 오해하지 않게 건너뛴다.
            ReadOnlySpan<byte> json = bytes;
            if (json.StartsWith("\uFEFF"u8))
                json = json[3..];

            var state = JsonSerializer.Deserialize<AppState>(json, Options);
            if (state?.Items is null || state.Items.Any(i => i?.Text is null))
                throw new JsonException("필수 값이 없습니다.");
            return new StateStore(path, state, null);
        }
        catch (JsonException)
        {
            var backup = Path.Combine(
                Path.GetDirectoryName(path)!, $"data.corrupt-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json");
            Retry(() => { File.Move(path, backup); return true; });
            return new StateStore(path, new AppState(), backup);
        }
    }

    /// <summary>상태를 바꾸고 바로 저장한다. 실패하면 <see cref="SaveFailed"/>로 알린다.</summary>
    public void Update(Action<AppState> change)
    {
        change(State);
        try
        {
            Retry(() => { Write(); return true; });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SaveFailed?.Invoke(e);
        }
    }

    private void Write() => WriteSafely(_path, stream => JsonSerializer.Serialize(stream, State, Options));

    private static void WriteSafely(string path, Action<Stream> write)
    {
        // 1. 같은 폴더의 임시 파일에 끝까지 쓰고 디스크까지 내린다.
        // 2. 완성된 파일로 이름만 바꾼다. 같은 볼륨에서의 이름 바꾸기라 도중에 꺼져도
        //    data.json은 이전 내용이거나 새 내용이지, 반쯤 쓰인 상태가 되지 않는다.
        var temp = path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            write(stream);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>백신이나 백업 프로그램이 파일을 잠깐 잡고 있는 경우를 넘긴다.</summary>
    internal static T Retry<T>(Func<T> action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return action();
            }
            catch (Exception e) when (attempt < 4 && e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(40 * attempt);
            }
        }
    }
}
