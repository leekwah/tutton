using System.Windows.Input;

namespace TodoList.ViewModels;

/// <summary>항상 실행할 수 있는 명령. 실행 조건이 필요한 명령이 없어서 CanExecute는 단순하게 둔다.</summary>
public sealed class RelayCommand<T>(Action<T> execute) : ICommand
{
    event EventHandler? ICommand.CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter)
    {
        if (parameter is T value)
            execute(value);
    }
}
