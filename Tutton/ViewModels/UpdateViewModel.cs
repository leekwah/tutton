using Tutton.Services;

namespace Tutton.ViewModels;

public enum UpdateStep { Idle, Checking, Available, Downloading }

/// <summary>설정의 업데이트 줄. 버튼 하나가 "업데이트 확인"이었다가 새 버전을 찾으면 "업데이트"가 된다.</summary>
public sealed class UpdateViewModel(Updater updater) : ObservableObject
{
    private UpdateStep _step;
    private string _status = "";
    private Release? _release;
    private CancellationTokenSource? _download;

    /// <summary>새 파일이 준비됐다. 받는 쪽이 exe를 바꾸고 앱을 끝낸다. 바꾸지 못하면 <see cref="UpdateException"/>을 던진다.</summary>
    public event Action? ReadyToRestart;

    public UpdateStep Step
    {
        get => _step;
        private set
        {
            if (!Set(ref _step, value))
                return;
            OnPropertyChanged(nameof(ActionText));
            OnPropertyChanged(nameof(VersionText));
        }
    }

    /// <summary>버튼 아래의 안내. 알릴 것이 없으면 빈 문자열이다.</summary>
    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public string ActionText => _release is null ? "업데이트 확인" : "업데이트";

    public string VersionText => _release is null
        ? $"버전 {Updater.CurrentVersion}"
        : $"{Updater.CurrentVersion} → {_release.Version}";

    /// <summary>버튼을 눌렀을 때. 확인하거나 내려받는 중이면 아무 일도 하지 않는다.</summary>
    public Task RunAsync() => _step == UpdateStep.Available ? InstallAsync() : CheckAsync();

    public async Task CheckAsync()
    {
        if (_step is UpdateStep.Checking or UpdateStep.Downloading)
            return;
        _release = null;
        Step = UpdateStep.Checking;
        Status = "확인하고 있어요.";
        // 답이 너무 빨리 오면 두 번 누른 것의 두 번째가 "업데이트"를 누르게 되므로 잠깐은 기다린다.
        var pause = Task.Delay(700);
        var status = "최신 버전을 쓰고 있어요.";
        try
        {
            _release = await updater.FindAsync();
        }
        catch (UpdateException e)
        {
            status = e.Message;
        }
        await pause;
        Status = _release is null ? status : "새 버전이 있어요. 누르면 내려받고 앱을 다시 켜요.";
        Step = _release is null ? UpdateStep.Idle : UpdateStep.Available;
    }

    private async Task InstallAsync()
    {
        using var download = _download = new CancellationTokenSource();
        Step = UpdateStep.Downloading;
        Status = "내려받고 있어요.";
        // 취소한 뒤에 늦게 도착한 진행률이 안내를 덮어쓰지 않게 한다.
        var progress = new Progress<int>(percent =>
        {
            if (_download == download)
                Status = percent < 100 ? $"내려받고 있어요. {percent}%" : "받은 파일을 확인하고 있어요.";
        });
        string status;
        try
        {
            await Task.Run(() => updater.DownloadAsync(_release!, progress, download.Token));
            ReadyToRestart?.Invoke();
            return; // 이제 앱이 끝난다.
        }
        catch (OperationCanceledException)
        {
            Status = "취소했어요.";
            Step = UpdateStep.Available; // 바로 다시 받을 수 있다.
            return;
        }
        catch (UpdateException e)
        {
            status = e.Message;
        }
        finally
        {
            _download = null;
        }
        // 올라온 파일이 그사이 바뀌었을 수도 있으므로 확인부터 다시 하게 한다.
        _release = null;
        Status = status;
        Step = UpdateStep.Idle;
    }

    public void Cancel() => _download?.Cancel();
}
