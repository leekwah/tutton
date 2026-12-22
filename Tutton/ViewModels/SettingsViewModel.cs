using System.IO;
using System.Security;
using System.Windows;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>설정 화면의 값. 바꾸면 바로 저장한다.</summary>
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
    private ThemeOption _theme;
    private NoteColor _noteColor;
    private bool _windowsIsDark;

    /// <param name="themes">고를 수 있는 테마. 값은 Themes/Theme.xaml에 있고 첫 번째가 기본이다.</param>
    /// <param name="noteColors">포스트잇의 종이 색. 첫 번째가 기본이다.</param>
    public SettingsViewModel(StateStore store, StartupRegistration startup, UpdateViewModel update,
        IReadOnlyList<ThemeOption> themes, IReadOnlyList<NoteColor> noteColors, bool windowsIsDark)
    {
        Themes = themes;
        NoteColors = noteColors;
        _windowsIsDark = windowsIsDark;
        _theme = themes.FirstOrDefault(t => t.Key == store.State.Theme) ?? themes[0];
        _noteColor = noteColors.FirstOrDefault(c => c.Key == store.State.NoteColor) ?? noteColors[0];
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

    /// <summary>X를 누르면 트레이에 남을지. 고르기 전에는 켜진 것으로 보이고, <see cref="AsksOnClose"/>가 true다.</summary>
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

    /// <summary>보이는 테마가 바뀌었을 때. App이 새 테마의 파일을 덧입힌다.</summary>
    public event Action? LookChanged;

    /// <summary>고른 테마. Windows 설정을 따르는 중이면 보이는 테마(<see cref="ShownTheme"/>)와 다를 수 있다.</summary>
    public ThemeOption Theme
    {
        get => _theme;
        set
        {
            if (value is null || !Set(ref _theme, value))
                return;
            _store.Update(s => s.Theme = SavedKey(value.Key));
            OnLookChanged();
        }
    }

    public NoteColor NoteColor
    {
        get => _noteColor;
        set
        {
            if (value is null || !Set(ref _noteColor, value))
                return;
            _store.Update(s => s.NoteColor = SavedKey(value.Key));
            OnLookChanged();
        }
    }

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
            OnLookChanged();
        }
    }

    /// <summary>Windows 설정이 바뀌면 MainWindow가 알려 준다.</summary>
    public bool WindowsIsDark
    {
        set
        {
            if (Set(ref _windowsIsDark, value) && FollowsWindows)
                OnLookChanged();
        }
    }

    /// <summary>실제로 보이는 테마. 밝은 모드인데 다크를 골라 두었으면 기본으로 보인다.</summary>
    public ThemeOption ShownTheme => !FollowsWindows || _windowsIsDark == (_theme.Key == ThemeOption.DarkKey) ? _theme
        : _windowsIsDark ? Themes.First(t => t.Key == ThemeOption.DarkKey)
        : Themes[0];

    /// <summary>보이는 테마가 고른 것과 다를 때의 설명. 같으면 비어 있다.</summary>
    public string FollowNote => ShownTheme == _theme ? ""
        : $"지금은 Windows가 {(_windowsIsDark ? "다크" : "밝은")} 모드라 {ShownTheme.Name}{(_windowsIsDark ? "로" : "으로")} 보여요";

    /// <summary>보이는 테마의 파일들. 뒤의 것이 앞의 것을 덮는다.</summary>
    public IEnumerable<string> ThemeFiles =>
        new[] { ShownTheme.File, ShownTheme.HasNoteColors ? _noteColor.File : null }.OfType<string>();

    private void OnLookChanged()
    {
        LookChanged?.Invoke();
        OnPropertyChanged(nameof(FollowNote));
        OnPropertyChanged(nameof(LineThickness));
        OnPropertyChanged(nameof(RingThickness));
        OnPropertyChanged(nameof(HasRing));
    }

    private static string? SavedKey(string key) => key.Length == 0 ? null : key;

    // ───────── 선 굵기 ─────────

    public IReadOnlyList<LineWidthOption> LineWidths { get; } = [new(1, "얇게"), new(2, "보통"), new(3, "굵게")];

    public LineWidthOption LineWidth
    {
        get => _lineWidth;
        set
        {
            if (value is null || !Set(ref _lineWidth, value))
                return;
            OnPropertyChanged(nameof(LineThickness));
            OnPropertyChanged(nameof(RingThickness));
            _store.Update(s => s.LineWidth = value.Width);
        }
    }

    /// <summary>할 일 줄에 긋는 선의 굵기. 테마에 따라 둘레에, 아래에만, 또는 긋지 않는다.</summary>
    public Thickness LineThickness => ShownTheme.LinePlace switch
    {
        LinePlace.Under => new(0, 0, 0, _lineWidth.Width),
        LinePlace.Check => new(0),
        _ => new(_lineWidth.Width),
    };

    /// <summary>선을 줄이 아니라 체크의 둘레에 긋는 테마인지.</summary>
    public bool HasRing => ShownTheme.LinePlace == LinePlace.Check;

    public Thickness RingThickness => new(_lineWidth.Width);

    // ───────── 투명도 ─────────

    /// <summary>100이면 창이 아예 안 보이므로 조금 남긴다.</summary>
    public static double MaxTransparency => 90;

    /// <summary>
    /// 창이 비치는 정도(%). 파일을 직접 고쳐 범위를 벗어난 값이 있어도 창이 안 보이게 되지는 않는다.
    /// 슬라이더를 끄는 동안 쉴 새 없이 바뀌므로 여기서는 저장하지 않는다. 멈춘 뒤에 <see cref="SaveTransparency"/>를 부른다.
    /// </summary>
    public double Transparency
    {
        get => Math.Clamp(_store.State.Transparency, 0, MaxTransparency);
        set
        {
            if (value == Transparency)
                return;
            _store.State.Transparency = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(WindowOpacity));
        }
    }

    public void SaveTransparency() => _store.Update(s => s.Transparency = Math.Round(Transparency, 1));

    /// <summary>WPF의 Opacity는 반대로 1이 불투명, 0이 투명이다.</summary>
    public double WindowOpacity => 1 - Transparency / 100;

    private static string OrDefault(string? text, string fallback) =>
        string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
}