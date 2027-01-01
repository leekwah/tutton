using Tutton.Models;
using Tutton.Services;

namespace Tutton.ViewModels;

public sealed class TodoItemViewModel(string text, bool isDone = false, string? colorKey = null) : ObservableObject
{
    private string _text = text;
    private bool _isDone = isDone;
    private string? _colorKey = colorKey;
    private TodoColor? _color;
    private bool _isEditing;
    private bool _isHeld;
    private bool _isPicked;
    private bool _isDragged;
    private Due? _due;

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

    /// <summary>마우스로 꾹 누르고 있는 중인지. 줄이 차오르는 모습을 보여 주는 데만 쓴다.</summary>
    public bool IsHeld
    {
        get => _isHeld;
        set => Set(ref _isHeld, value);
    }

    /// <summary>이 할 일의 마감일을 정하는 창이 떠 있는지. 어느 줄의 창인지 테두리로 보여 준다.</summary>
    public bool IsPicked
    {
        get => _isPicked;
        set => Set(ref _isPicked, value);
    }

    /// <summary>끌어서 옮기거나 저절로 옮겨 가는 중인지. 줄이 떠오른 모습을 보여 주는 데만 쓴다.</summary>
    public bool IsDragged
    {
        get => _isDragged;
        set => Set(ref _isDragged, value);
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

    /// <summary>마감일이나 반복. 정하지 않았으면 null. 저장되는 값이다.</summary>
    public Due? Due
    {
        get => _due;
        set
        {
            if (!Set(ref _due, value))
                return;
            OnPropertyChanged(nameof(HasDue));
            OnPropertyChanged(nameof(IsRepeating));
            OnPropertyChanged(nameof(AccessibleName));
        }
    }

    /// <summary>반복하는 할 일을 완료한 날. MainViewModel이 맞춰 준다. 저장되는 값이다.</summary>
    public DateOnly? DoneOn { get; set; }

    /// <summary>완료한 순서. 클수록 나중에 완료했다. 완료하지 않은 할 일에서는 뜻이 없고 저장할 때 0으로 적는다. MainViewModel이 맞춰 준다. 저장되는 값이다.</summary>
    public int DoneOrder { get; set; }

    /// <summary>완료해서 목록 아래로 내려가 있는지. 체크하고 조금 뒤에 내려가므로 <see cref="IsDone"/>과 잠깐 다를 수 있다.</summary>
    public bool IsSunk { get; set; }

    public bool HasDue => _due is not null;
    public bool IsRepeating => _due is { IsRepeating: true };

    /// <summary>"내일, 12.24 목요일 오후 3:00까지"처럼 풀어 쓴 일정. 시간이 지나면 달라지므로 보여 주기 직전에 <see cref="RefreshDueText"/>를 부른다.</summary>
    public string DueText => _due is null ? "" : DueDates.Describe(_due, IsDone, DateTime.Now);

    public void RefreshDueText()
    {
        OnPropertyChanged(nameof(DueText));
        OnPropertyChanged(nameof(AccessibleName));
    }

    /// <summary>화면 읽기 프로그램이 읽는 이름. 색과 표시를 보지 못해도 알 수 있게 색 이름과 일정을 붙인다.</summary>
    public string AccessibleName => string.Join(", ", new[] { Text, _color?.Name, DueText }.Where(s => !string.IsNullOrEmpty(s)));
}
