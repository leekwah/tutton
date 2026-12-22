using System.IO;
using System.Windows;
using Tutton.Services;
using Tutton.ViewModels;

namespace Tutton;

/// <summary>앱의 수명을 맡는다. 단일 실행, 트레이, 종료가 모두 여기에 모인다.</summary>
public partial class App : Application
{
    private SingleInstance? _instance;
    private TrayIcon? _tray;
    private MainWindow? _window;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _instance = SingleInstance.TryAcquire();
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

        var settings = new SettingsViewModel(store, new StartupRegistration());
        var palette = new ColorPalette(store, (TodoColor[])FindResource("DefaultColors"), (System.Windows.Media.Color)FindResource("SurfaceColor"));
        _window = new MainWindow(new MainViewModel(store, new FontCatalog(), settings, palette), store);
        _window.Closed += (_, _) => Shutdown(); // ShutdownMode가 OnExplicitShutdown이라 창이 닫혀도 저절로 끝나지 않는다.
        _tray = new TrayIcon(open: _window.ShowAndActivate, exit: ExitApp);
        store.SaveFailed += ex => _tray?.Notify("저장하지 못했습니다", ex.Message);
        settings.StartupChangeFailed += ex => _tray?.Notify("자동 실행 설정을 바꾸지 못했습니다", ex.Message);

        // 신호는 스레드 풀에서 오므로 UI 스레드로 넘긴다.
        _instance.OnShowRequested(() => Dispatcher.BeginInvoke(_window.ShowAndActivate));

        _window.ShowAndActivate();

        if (store.BackupPath is { } backup)
            _tray.Notify("저장 파일이 손상되어 새 목록으로 시작합니다", $"기존 파일은 {Path.GetFileName(backup)}로 남겨 두었습니다.");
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
