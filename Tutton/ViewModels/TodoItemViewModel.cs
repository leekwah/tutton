namespace Tutton.ViewModels;

public sealed class TodoItemViewModel(string text, bool isDone = false, string? colorKey = null) : ObservableObject
{
    private bool _isDone = isDone;
    private string? _colorKey = colorKey;
    private TodoColor? _color;

    public string Text { get; } = text;

    public bool IsDone
    {
        get => _isDone;
        set => Set(ref _isDone, value);
    }

    /// <summary>고른 색의 자리 이름. 색이 없으면 null. 저장되는 값이다.</summary>
    public string? ColorKey
    {
        get => _colorKey;
        set => Set(ref _colorKey, value);
    }

    /// <summary>지금 색 조합에서 <see cref="ColorKey"/>에 해당하는 실제 색. MainViewModel이 맞춰 준다.</summary>
    public TodoColor? Color
    {
        get => _color;
        set
        {
            if (!Set(ref _color, value))
                return;
            OnPropertyChanged(nameof(HasColor));
            OnPropertyChanged(nameof(AccessibleName));
        }
    }

    public bool HasColor => _color is not null;

    /// <summary>화면 읽기 프로그램이 읽는 이름. 색을 보지 못해도 구분할 수 있게 색 이름을 붙인다.</summary>
    public string AccessibleName => _color is null ? Text : $"{Text}, {_color.Name}";
}
