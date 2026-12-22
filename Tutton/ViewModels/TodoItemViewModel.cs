namespace Tutton.ViewModels;

public sealed class TodoItemViewModel(string text, bool isDone = false, string? colorKey = null) : ObservableObject
{
    private string _text = text;
    private bool _isDone = isDone;
    private string? _colorKey = colorKey;
    private TodoColor? _color;
    private bool _isEditing;

    /// <summary>할 일의 내용. 고치면서 모두 지우면 실수로 보고 원래 내용을 그대로 둔다.</summary>
    public string Text
    {
        get => _text;
        set
        {
            var text = value.Trim();
            if (text.Length > 0 && Set(ref _text, text))
                OnPropertyChanged(nameof(AccessibleName));
        }
    }

    /// <summary>지금 내용을 고치는 중인지. 줄의 모양을 바꾸는 데만 쓰고 저장하지 않는다.</summary>
    public bool IsEditing
    {
        get => _isEditing;
        set => Set(ref _isEditing, value);
    }

    public bool IsDone
    {
        get => _isDone;
        set => Set(ref _isDone, value);
    }

    /// <summary>고른 색의 이름(<see cref="TodoColor.Key"/>). 색이 없으면 null. 저장되는 값이다.</summary>
    public string? ColorKey
    {
        get => _colorKey;
        set => Set(ref _colorKey, value);
    }

    /// <summary>색 목록에서 <see cref="ColorKey"/>에 해당하는 실제 색. MainViewModel이 맞춰 준다.</summary>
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
