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
    private ColorSet _colorSet;
    private LineWidthOption _lineWidth;

    public SettingsViewModel(StateStore store, StartupRegistration startup, IReadOnlyList<ColorSet> colorSets)
    {
        _store = store;
        _startup = startup;
        _runsAtStartup = startup.IsEnabled;
        _inputHint = OrDefault(store.State.InputHint, DefaultInputHint);
        _emptyHint = OrDefault(store.State.EmptyHint, DefaultEmptyHint);
        ColorSets = colorSets;
        _colorSet = colorSets.FirstOrDefault(s => s.Key == store.State.ColorSet) ?? colorSets[0];
        _lineWidth = LineWidths.FirstOrDefault(w => w.Width == store.State.LineWidth) ?? LineWidths[1];
    }

    public event Action<Exception>? StartupChangeFailed;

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

    public IReadOnlyList<ColorSet> ColorSets { get; }

    /// <summary>할 일에 쓰는 색 조합. 바꾸면 이미 색을 고른 할 일도 새 조합의 같은 자리 색이 된다.</summary>
    public ColorSet ColorSet
    {
        get => _colorSet;
        set
        {
            if (value is not null && Set(ref _colorSet, value))
                _store.Update(s => s.ColorSet = value.Key);
        }
    }

    public IReadOnlyList<LineWidthOption> LineWidths { get; } = [new(1, "얇게"), new(2, "보통"), new(3, "굵게")];

    public LineWidthOption LineWidth
    {
        get => _lineWidth;
        set
        {
            if (value is null || !Set(ref _lineWidth, value))
                return;
            OnPropertyChanged(nameof(LineThickness));
            _store.Update(s => s.LineWidth = value.Width);
        }
    }

    public Thickness LineThickness => new(_lineWidth.Width);

    /// <summary>앱에 들어 있는 글꼴, 색 조합, .NET의 라이선스 전문.</summary>
    public string LicenseText { get; } = LicenseNotices.Load();

    private static string OrDefault(string? text, string fallback) =>
        string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
}