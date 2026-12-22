using System.IO;
using System.Windows;
using System.Windows.Media;
using Tutton.Services;
using Tutton.ViewModels;

namespace Tutton;

/// <summary>앱의 수명을 맡는다. 단일 실행, 트레이, 종료가 모두 여기에 모인다.</summary>
public partial class App : Application
{
    private SingleInstance? _instance;
    private TrayIcon? _tray;
    private MainWindow? _window;
    private readonly Updater _updater = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 업데이트로 다시 켜졌으면 이전 앱이 끝날 때까지 기다린다.
        _instance = SingleInstance.TryAcquire(TimeSpan.FromSeconds(e.Args.Contains(Updater.RestartArgument) ? 20 : 0));
        if (_instance is null)
        {
            Shutdown();
            return;
        }

        StateStore store;
        try
        {
            store = StateStore.Load(StateStore.DefaultPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"저장된 할 일을 읽을 수 없어 시작하지 않았습니다.\n\n{ex.Message}", "할 일",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }

        var settings = new SettingsViewModel(store, new StartupRegistration(), new UpdateViewModel(_updater),
            (ThemeOption[])FindResource("Themes"), (NoteColor[])FindResource("NoteColors"), WindowsMode.IsDark());
        var theme = new ThemeResources(Resources);
        theme.Apply(settings.ThemeFiles);
        var palette = new ColorPalette(store, (TodoColor[])FindResource("DefaultColors"), ItemBackColor);
        settings.LookChanged += () =>
        {
            theme.Apply(settings.ThemeFiles);
            palette.UseSurface(ItemBackColor);
        };
        _window = new MainWindow(new MainViewModel(store, new FontCatalog(), settings, palette), store);
        _window.Closed += (_, _) => Shutdown(); // ShutdownMode가 OnExplicitShutdown이라 창이 닫혀도 저절로 끝나지 않는다.
        _tray = new TrayIcon(open: _window.ShowAndActivate, isTransparent: () => settings.Transparency > 0,
            resetTransparency: _window.ResetTransparency, checkUpdate: _window.CheckUpdate, exit: ExitApp);
        store.SaveFailed += ex => _tray?.Notify("저장하지 못했습니다", ex.Message);
        settings.StartupChangeFailed += ex => _tray?.Notify("자동 실행 설정을 바꾸지 못했습니다", ex.Message);

        settings.Update.ReadyToRestart += RestartUpdated;

        // 신호는 스레드 풀에서 오므로 UI 스레드로 넘긴다.
        _instance.OnShowRequested(() => Dispatcher.BeginInvoke(_window.ShowAndActivate));

        _window.ShowAndActivate();

        _ = _updater.CleanUpAsync(); // 새 앱이 여기까지 켜졌으니 이전 exe는 필요 없다.

        if (store.BackupPath is { } backup)
            _tray.Notify("저장 파일이 손상되어 새 목록으로 시작합니다", $"기존 파일은 {Path.GetFileName(backup)}로 남겨 두었습니다.");
    }

    /// <summary>지금 테마에서 할 일 글자 뒤에 보이는 색.</summary>
    private Color ItemBackColor => (Color)FindResource("ItemBackColor");

    /// <summary>
    /// 고치던 것을 저장하고 새 exe로 다시 켠다. 저장은 exe를 바꾸기 전에 한다.
    /// 바꾼 뒤에 .NET이 아직 읽지 않은 부분을 찾으면 이미 새 파일이 있어서 읽지 못할 수 있다.
    /// </summary>
    private void RestartUpdated()
    {
        _window!.SaveForRestart();
        try
        {
            _updater.SwapAndStart();
        }
        catch
        {
            _window.ForgetDraft();
            throw;
        }
        ExitApp();
    }

    private void ExitApp()
    {
        if (_window is not null)
        {
            _window.AllowClose = true;
            _window.Close(); // Closed에서 앱을 끝낸다.
        }
    }

    /// <summary>Windows 종료나 로그아웃은 막지 않는다.</summary>
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        if (_window is not null)
            _window.AllowClose = true;
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
