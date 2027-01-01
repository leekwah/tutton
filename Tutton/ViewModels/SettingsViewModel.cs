using System.IO;
using System.Security;
using System.Windows;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>모든 창이 함께 쓰는 설정. 바꾸면 바로 저장한다. 테마처럼 창마다 다른 것은 <see cref="LookViewModel"/>에 있다.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private const string DefaultInputHint = "할 일을 적고 Enter";
    private const string DefaultEmptyHint = "할 일이 없어요";

    private readonly StateStore _store;
    private readonly StartupRegistration _startup;
    private bool _runsAtStartup;
    private string _inputHint;
    private string _emptyHint;
    private LineWidthOption _lineWidth;
    private bool _windowsIsDark;
    private bool _slidersChanged;
    private readonly FontCatalog _fontCatalog;
    private FontOption _selectedFont;
    private IReadOnlyList<FontOption> _fonts = [];

    /// <param name="themes">고를 수 있는 테마. 값은 Themes/Theme.xaml에 있고 첫 번째가 기본이다.</param>
    /// <param name="noteColors">포스트잇의 종이 색. 첫 번째가 기본이다.</param>
    public SettingsViewModel(StateStore store, StartupRegistration startup, UpdateViewModel update, FontCatalog fontCatalog,
        IReadOnlyList<ThemeOption> themes, IReadOnlyList<NoteColor> noteColors, bool windowsIsDark)
    {
        Themes = themes;
        NoteColors = noteColors;
        _windowsIsDark = windowsIsDark;
        _fontCatalog = fontCatalog;
        _selectedFont = fontCatalog.Find(store.State.Font);
        Update = update;
        _store = store;
        _startup = startup;
        _runsAtStartup = startup.IsEnabled;
        _inputHint = OrDefault(store.State.InputHint, DefaultInputHint);
        _emptyHint = OrDefault(store.State.EmptyHint, DefaultEmptyHint);
        _lineWidth = LineWidths.FirstOrDefault(w => w.Width == store.State.LineWidth) ?? LineWidths[1];
    }

    public event Action<Exception>? StartupChangeFailed;

    public UpdateViewModel Update { get; }

    public bool RunsAtStartup
    {
        get => _runsAtStartup;
        set
        {
            if (value == _runsAtStartup)
                return;
            try
            {
                _startup.SetEnabled(value);
                _runsAtStartup = value;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
            {
                StartupChangeFailed?.Invoke(e);
            }
            OnPropertyChanged(); // 실패했을 때도 알려서 체크 표시를 원래대로 되돌린다.
        }
    }

    /// <summary>창이 보이는 동안 작업표시줄에도 아이콘을 둘지. 창의 ShowInTaskbar에 바인딩되어 바로 적용된다.</summary>
    public bool ShowsInTaskbar
    {
        get => _store.State.ShowInTaskbar;
        set
        {
            if (value == _store.State.ShowInTaskbar)
                return;
            _store.Update(s => s.ShowInTaskbar = value);
            OnPropertyChanged();
        }
    }

    /// <summary>화면에 남은 마지막 창의 X를 누르면 트레이에 남을지. 고르기 전에는 켜진 것으로 보이고, <see cref="AsksOnClose"/>가 true다.</summary>
    public bool ClosesToTray
    {
        get => _store.State.CloseToTray ?? true;
        set
        {
            if (value == _store.State.CloseToTray)
                return;
            _store.Update(s => s.CloseToTray = value);
            OnPropertyChanged();
        }
    }

    /// <summary>X를 눌렀을 때 어떻게 할지 아직 고른 적이 없는지.</summary>
    public bool AsksOnClose => _store.State.CloseToTray is null;

    /// <summary>완료한 할 일을 목록 아래로 보낼지. 끄면 원래 자리에 둔다.</summary>
    public bool SinksDone
    {
        get => _store.State.SinkDone;
        set
        {
            if (value == _store.State.SinkDone)
                return;
            _store.Update(s => s.SinkDone = value);
            OnPropertyChanged();
        }
    }

    /// <summary>입력칸이 비었을 때의 문구. 비우면 기본 문구로 돌아간다.</summary>
    public string InputHint
    {
        get => _inputHint;
        set
        {
            var hint = OrDefault(value, DefaultInputHint);
            if (Set(ref _inputHint, hint))
                _store.Update(s => s.InputHint = hint == DefaultInputHint ? null : hint);
        }
    }

    /// <summary>할 일이 하나도 없을 때의 문구. 비우면 기본 문구로 돌아간다.</summary>
    public string EmptyHint
    {
        get => _emptyHint;
        set
        {
            var hint = OrDefault(value, DefaultEmptyHint);
            if (Set(ref _emptyHint, hint))
                _store.Update(s => s.EmptyHint = hint == DefaultEmptyHint ? null : hint);
        }
    }

    // ───────── 테마 ─────────

    public IReadOnlyList<ThemeOption> Themes { get; }
    public IReadOnlyList<NoteColor> NoteColors { get; }

    /// <summary>Windows가 다크 모드면 다크로, 밝은 모드면 고른 테마로 보일지.</summary>
    public bool FollowsWindows
    {
        get => _store.State.FollowWindows;
        set
        {
            if (value == _store.State.FollowWindows)
                return;
            _store.Update(s => s.FollowWindows = value);
            OnPropertyChanged();
        }
    }

    /// <summary>Windows가 다크 모드인지. 바뀌면 MainWindow가 알려 준다.</summary>
    public bool WindowsIsDark
    {
        get => _windowsIsDark;
        set => Set(ref _windowsIsDark, value);
    }

    // ───────── 글꼴 ─────────

    /// <summary>글꼴 목록. <see cref="LoadFonts"/>를 부르기 전에는 비어 있다.</summary>
    public IReadOnlyList<FontOption> Fonts
    {
        get => _fonts;
        private set => Set(ref _fonts, value);
    }

    public FontOption SelectedFont
    {
        get => _selectedFont;
        set
        {
            // 목록이 비어 있거나 바뀌는 동안 ListBox가 null을 보낼 수 있다.
            if (value is not null && Set(ref _selectedFont, value))
                _store.Update(s => s.Font = value.Key);
        }
    }

    public void LoadFonts()
    {
        if (_fonts.Count > 0)
            return;
        Fonts = _fontCatalog.GetAll();
        OnPropertyChanged(nameof(SelectedFont)); // 이제 목록이 생겼으니 선택 표시를 맞춘다.
    }

    // ───────── 선 굵기 ─────────

    public IReadOnlyList<LineWidthOption> LineWidths { get; } = [new(1, "얇게"), new(2, "보통"), new(3, "굵게")];

    public LineWidthOption LineWidth
    {
        get => _lineWidth;
        set
        {
            if (value is not null && Set(ref _lineWidth, value))
                _store.Update(s => s.LineWidth = value.Width);
        }
    }

    // ───────── 투명도 ─────────

    /// <summary>100이면 창이 아예 안 보이므로 조금 남긴다.</summary>
    public static double MaxTransparency => 90;

    /// <summary>
    /// 창이 비치는 정도(%). 파일을 직접 고쳐 범위를 벗어난 값이 있어도 창이 안 보이게 되지는 않는다.
    /// 슬라이더를 끄는 동안 쉴 새 없이 바뀌므로 여기서는 저장하지 않는다. 멈춘 뒤에 <see cref="SaveSliders"/>를 부른다.
    /// </summary>
    public double Transparency
    {
        get => Math.Clamp(_store.State.Transparency, 0, MaxTransparency);
        set
        {
            if (value == Transparency)
                return;
            _store.State.Transparency = value;
            _slidersChanged = true;
            OnPropertyChanged();
            OnPropertyChanged(nameof(WindowOpacity));
        }
    }

    /// <summary>슬라이더는 모든 창에서 함께 움직이므로 창마다 부르지만, 파일에는 한 번만 쓴다.</summary>
    public void SaveSliders()
    {
        if (!_slidersChanged)
            return;
        _slidersChanged = false;
        _store.Update(s => s.Transparency = Math.Round(Transparency, 1)); // 움직임 시간도 이미 State에 있어 함께 쓰인다.
    }

    /// <summary>WPF의 Opacity는 반대로 1이 불투명, 0이 투명이다.</summary>
    public double WindowOpacity => 1 - Transparency / 100;

    // ───────── 움직임 ─────────

    private const double DefaultMotion = 220;

    /// <summary>더 길면 누를 때마다 기다리게 된다.</summary>
    public static double MaxMotion => 500;

    /// <summary>움직이는 시간(밀리초). 투명도처럼 슬라이더로 바꾸므로 멈춘 뒤에 <see cref="SaveSliders"/>로 저장한다.</summary>
    public double MotionMilliseconds
    {
        get => Math.Clamp(_store.State.MotionTime ?? DefaultMotion, 0, MaxMotion);
        set
        {
            if (value == MotionMilliseconds)
                return;
            _store.State.MotionTime = value == DefaultMotion ? null : value;
            _slidersChanged = true;
            OnPropertyChanged();
            OnPropertyChanged(nameof(MotionTime));
            OnPropertyChanged(nameof(MotionText));
        }
    }

    public TimeSpan MotionTime => TimeSpan.FromMilliseconds(MotionMilliseconds);

    public string MotionText => MotionMilliseconds == 0 ? "없음" : $"{MotionMilliseconds / 1000:0.00}초";

    private static string OrDefault(string? text, string fallback) =>
        string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
}