using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using Tutton.Models;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>창 하나의 테마. 고른 테마와, 모든 창이 함께 쓰는 설정(Windows 설정 따르기, 선 굵기)을 합쳐 실제로 보일 모양을 정한다.</summary>
public sealed class LookViewModel : ObservableObject
{
    private readonly StateStore _store;
    private readonly ListState _state;
    private readonly SettingsViewModel _settings;
    private ThemeOption _theme;
    private NoteColor _noteColor;

    public LookViewModel(StateStore store, ListState state, SettingsViewModel settings)
    {
        _store = store;
        _state = state;
        _settings = settings;
        _theme = Themes.FirstOrDefault(t => t.Key == state.Theme) ?? Themes[0];
        _noteColor = NoteColors.FirstOrDefault(c => c.Key == state.NoteColor) ?? NoteColors[0];
        settings.PropertyChanged += Settings_PropertyChanged;
    }

    public void Detach() => _settings.PropertyChanged -= Settings_PropertyChanged;

    public IReadOnlyList<ThemeOption> Themes => _settings.Themes;
    public IReadOnlyList<NoteColor> NoteColors => _settings.NoteColors;

    /// <summary>보이는 테마가 바뀌었을 때. 창이 새 테마의 파일을 덧입힌다.</summary>
    public event Action? Changed;

    /// <summary>고른 테마. Windows 설정을 따르는 중이면 보이는 테마(<see cref="ShownTheme"/>)와 다를 수 있다.</summary>
    public ThemeOption Theme
    {
        get => _theme;
        set
        {
            if (value is null || !Set(ref _theme, value))
                return;
            _store.Update(_ => _state.Theme = SavedKey(value.Key));
            OnChanged();
        }
    }

    public NoteColor NoteColor
    {
        get => _noteColor;
        set
        {
            if (value is null || !Set(ref _noteColor, value))
                return;
            _store.Update(_ => _state.NoteColor = SavedKey(value.Key));
            OnChanged();
        }
    }

    /// <summary>실제로 보이는 테마. 밝은 모드인데 다크를 골라 두었으면 기본으로 보인다.</summary>
    public ThemeOption ShownTheme => !_settings.FollowsWindows || _settings.WindowsIsDark == (_theme.Key == ThemeOption.DarkKey) ? _theme
        : _settings.WindowsIsDark ? Themes.First(t => t.Key == ThemeOption.DarkKey)
        : Themes[0];

    /// <summary>보이는 테마가 고른 것과 다를 때의 설명. 같으면 비어 있다.</summary>
    public string FollowNote => ShownTheme == _theme ? ""
        : $"지금은 Windows가 {(_settings.WindowsIsDark ? "다크" : "밝은")} 모드라 {ShownTheme.Name}{(_settings.WindowsIsDark ? "로" : "으로")} 보여요";

    /// <summary>보이는 테마의 파일들. 뒤의 것이 앞의 것을 덮는다.</summary>
    public IEnumerable<string> ThemeFiles =>
        new[] { ShownTheme.File, ShownTheme.HasNoteColors ? _noteColor.File : null }.OfType<string>();

    /// <summary>창의 바탕색. 창 목록에서 창을 구별하는 데 쓴다.</summary>
    public Brush? Back => ShownTheme.HasNoteColors ? _noteColor.Fill : ShownTheme.Back;

    /// <summary>할 일 줄에 긋는 선의 굵기. 테마에 따라 둘레에, 아래에만, 또는 긋지 않는다.</summary>
    public Thickness LineThickness => ShownTheme.LinePlace switch
    {
        LinePlace.Under => new(0, 0, 0, _settings.LineWidth.Width),
        LinePlace.Check => new(0),
        _ => new(_settings.LineWidth.Width),
    };

    /// <summary>선을 줄이 아니라 체크의 둘레에 긋는 테마인지.</summary>
    public bool HasRing => ShownTheme.LinePlace == LinePlace.Check;

    public Thickness RingThickness => new(_settings.LineWidth.Width);

    private void Settings_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SettingsViewModel.FollowsWindows):
            case nameof(SettingsViewModel.WindowsIsDark) when _settings.FollowsWindows:
                OnChanged();
                break;
            case nameof(SettingsViewModel.LineWidth):
                OnPropertyChanged(nameof(LineThickness));
                OnPropertyChanged(nameof(RingThickness));
                break;
        }
    }

    private void OnChanged()
    {
        Changed?.Invoke();
        OnPropertyChanged(nameof(Back));
        OnPropertyChanged(nameof(FollowNote));
        OnPropertyChanged(nameof(LineThickness));
        OnPropertyChanged(nameof(RingThickness));
        OnPropertyChanged(nameof(HasRing));
    }

    private static string? SavedKey(string key) => key.Length == 0 ? null : key;
}
