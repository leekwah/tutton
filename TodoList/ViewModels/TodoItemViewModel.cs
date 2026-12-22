namespace TodoList.ViewModels;

public sealed class TodoItemViewModel(string text, bool isDone = false) : ObservableObject
{
    private bool _isDone = isDone;

    public string Text { get; } = text;

    public bool IsDone
    {
        get => _isDone;
        set => Set(ref _isDone, value);
    }
}
