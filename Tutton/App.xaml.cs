using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Tutton.Controls;
using Tutton.Services;
using Tutton.ViewModels;

namespace Tutton;

/// <summary>앱의 수명을 맡는다. 단일 실행, 트레이, 종료가 모두 여기에 모인다.</summary>
public partial class App : Application
{
    private SingleInstance? _instance;
    private TrayIcon? _tray;
    private ListWindows? _windows;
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

        var settings = new SettingsViewModel(store, new StartupRegistration(), new UpdateViewModel(_updater), new FontCatalog(),
            (ThemeOption[])FindResource("Themes"), (NoteColor[])FindResource("NoteColors"), WindowsMode.IsDark());
        Motion.Time = settings.MotionTime;
        settings.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(SettingsViewModel.MotionTime))
                Motion.Time = settings.MotionTime;
        };
        var lists = new TodoLists(store, settings, new ColorList(store, (TodoColor[])FindResource("DefaultColors")));
        var windows = _windows = new ListWindows(store, lists, settings);
        windows.Exited += Shutdown; // ShutdownMode가 OnExplicitShutdown이라 창이 닫혀도 저절로 끝나지 않는다.
        _tray = new TrayIcon(
            windows: () => [.. lists.Items.Select(l => new TrayWindow(l.Title, ColorOf(l.Look.Back), !l.IsOpen, () => windows.Show(l)))],
            openHidden: windows.OpenHidden, hideAll: windows.HideAll, openNew: () => windows.OpenNew(), openLists: () => windows.OpenLists(),
            isTransparent: () => settings.Transparency > 0,
            resetTransparency: () =>
            {
                settings.Transparency = 0;
                settings.SaveSliders();
                windows.ShowAll();
            },
            checkUpdate: windows.CheckUpdate, exit: windows.Exit);
        windows.FirstHidden += what => _tray?.Notify(what, "트레이 아이콘을 누르면 다시 열 수 있어요.", isProblem: false);
        store.SaveFailed += ex => _tray?.Notify("저장하지 못했습니다", ex.Message);
        settings.StartupChangeFailed += ex => _tray?.Notify("자동 실행 설정을 바꾸지 못했습니다", ex.Message);

        settings.Update.ReadyToRestart += RestartUpdated;

        // 신호는 스레드 풀에서 오므로 UI 스레드로 넘긴다.
        _instance.OnShowRequested(() => Dispatcher.BeginInvoke(windows.ShowAll));

        RenewDaily(lists);
        windows.ShowAll();

        _ = _updater.CleanUpAsync(); // 새 앱이 여기까지 켜졌으니 이전 exe는 필요 없다.

        if (store.BackupPath is { } backup)
            _tray.Notify("저장 파일이 손상되어 새 목록으로 시작합니다", $"기존 파일은 {Path.GetFileName(backup)}로 남겨 두었습니다.");
    }

    /// <summary>
    /// 지금과 날짜가 바뀔 때마다 반복하는 할 일의 체크를 푼다.
    /// 자정까지 한 번에 기다리지 않는 이유: 그사이 PC가 절전에 들어가거나 시계가 바뀌면 자정을 놓친다.
    /// </summary>
    private static void RenewDaily(TodoLists lists)
    {
        DateOnly? renewed = null;
        void Renew()
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            if (today == renewed)
                return;
            renewed = today;
            lists.Renew(today);
        }
        Renew();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        timer.Tick += (_, _) => Renew();
        timer.Start();
    }

    /// <summary>WPF의 색을 트레이 메뉴에서 쓰는 WinForms의 색으로 바꾼다.</summary>
    private static System.Drawing.Color ColorOf(Brush? brush) =>
        brush is SolidColorBrush { Color: var c } ? System.Drawing.Color.FromArgb(c.R, c.G, c.B) : System.Drawing.Color.White;

    /// <summary>
    /// 고치던 것을 저장하고 새 exe로 다시 켠다. 저장은 exe를 바꾸기 전에 한다.
    /// 바꾼 뒤에 .NET이 아직 읽지 않은 부분을 찾으면 이미 새 파일이 있어서 읽지 못할 수 있다.
    /// </summary>
    private void RestartUpdated()
    {
        _windows!.SaveForRestart();
        try
        {
            _updater.SwapAndStart();
        }
        catch
        {
            _windows.ForgetDrafts();
            throw;
        }
        _windows.Exit();
    }

    /// <summary>Windows 종료나 로그아웃은 막지 않는다.</summary>
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        if (_windows is not null)
            _windows.IsExiting = true;
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
