using System.Windows.Input;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

public class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Predicate<object?>? _canExecute;

    public RelayCommand(Action<object?> execute, Predicate<object?>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    /// <summary>
    /// Kiểm tra điều kiện cho phép thực thi lệnh đồng bộ không định kiểu trong cơ chế điều khiển lệnh MVVM.
    /// </summary>
    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    /// <summary>
    /// Thực thi hành động đồng bộ được gán cho lệnh không định kiểu và bỏ qua ngoại lệ phát sinh trong cơ chế điều khiển lệnh MVVM.
    /// </summary>
    public void Execute(object? parameter)
    {
        try
        {
            _execute(parameter);
        }
        catch { }
    }
}

public class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    private readonly Predicate<T?>? _canExecute;

    public RelayCommand(Action<T?> execute, Predicate<T?>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    /// <summary>
    /// Kiểm tra điều kiện cho phép thực thi lệnh đồng bộ có tham số định kiểu T trong cơ chế điều khiển lệnh MVVM.
    /// </summary>
    public bool CanExecute(object? parameter)
    {
        if (parameter is T typedParameter)
            return _canExecute?.Invoke(typedParameter) ?? true;
        return _canExecute?.Invoke(default) ?? true;
    }

    /// <summary>
    /// Thực thi hành động đồng bộ với tham số đã ép kiểu T cho lệnh định kiểu trong cơ chế điều khiển lệnh MVVM.
    /// </summary>
    public void Execute(object? parameter)
    {
        try
        {
            if (parameter is T typedParameter)
                _execute(typedParameter);
            else
                _execute(default);
        }
        catch { }
    }
}
