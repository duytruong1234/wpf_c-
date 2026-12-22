using System.Windows.Input;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

/// <summary>
/// Lệnh bất đồng bộ an toàn - tránh lỗi async void trong RelayCommand.
/// Tự động vô hiệu hóa khi đang thực thi để tránh click đúp.
/// </summary>
public class AsyncRelayCommand : ICommand
{
    private readonly Func<object?, Task> _execute;
    private readonly Predicate<object?>? _canExecute;
    private bool _isExecuting;

    public AsyncRelayCommand(Func<object?, Task> execute, Predicate<object?>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    /// <summary>
    /// Tạo AsyncRelayCommand từ hàm không tham số.
    /// </summary>
    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute != null ? _ => canExecute() : null)
    {
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    /// <summary>
    /// Kiểm tra xem lệnh bất đồng bộ có thể thực thi hay không (vô hiệu hóa khi đang chạy) trong cơ chế điều khiển lệnh chung của ứng dụng.
    /// </summary>
    public bool CanExecute(object? parameter)
    {
        return !_isExecuting && (_canExecute?.Invoke(parameter) ?? true);
    }

    /// <summary>
    /// Thực thi bất đồng bộ tác vụ được gán cho lệnh và tự động khóa chống nhấn đúp trong cơ chế điều khiển lệnh chung của ứng dụng.
    /// </summary>
    public async void Execute(object? parameter)
    {
        if (_isExecuting) return;

        _isExecuting = true;
        RaiseCanExecuteChanged();

        try
        {
            await _execute(parameter);
        }
        catch { }
        finally
        {
            _isExecuting = false;
            RaiseCanExecuteChanged();
        }
    }

    /// <summary>
    /// Yêu cầu WPF đánh giá lại trạng thái có thể thực thi của lệnh bất đồng bộ trên giao diện.
    /// </summary>
    public void RaiseCanExecuteChanged()
    {
        CommandManager.InvalidateRequerySuggested();
    }
}
