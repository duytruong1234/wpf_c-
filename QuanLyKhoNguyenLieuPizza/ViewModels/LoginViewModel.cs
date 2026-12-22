using System.Windows.Input;
using QuanLyKhoNguyenLieuPizza.Core.Commands;
using QuanLyKhoNguyenLieuPizza.Core.Interfaces;
using QuanLyKhoNguyenLieuPizza.Services;
using QuanLyKhoNguyenLieuPizza.Utilities;
using Microsoft.Extensions.DependencyInjection;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

public class LoginViewModel : BaseViewModel
{
    private readonly DatabaseService _databaseService;
    private readonly UserPreferencesService _preferencesService;
    private string _username = string.Empty;
    private string _password = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isLoading;
    private bool _rememberMe;

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public bool RememberMe
    {
        get => _rememberMe;
        set => SetProperty(ref _rememberMe, value);
    }

    public ICommand LoginCommand { get; }
    public ICommand ForgotPasswordCommand { get; }

    public event Action? OnLoginSuccess;
    public event Action? OnForgotPassword;

    public LoginViewModel()
    {
        _databaseService = App.Services.GetRequiredService<DatabaseService>();

        _preferencesService = UserPreferencesService.Instance;

        LoginCommand = new AsyncRelayCommand(ExecuteLoginAsync, CanExecuteLogin);
        ForgotPasswordCommand = new RelayCommand(ExecuteForgotPassword);

        // T?i thông tin dang nh?p dã luu (n?u có)
        LoadSavedCredentials();

        // Ki?m tra k?t n?i khi kh?i d?ng
        _ = TestConnectionAsync();
    }

    /// <summary>
    /// Tải lại thông tin tên đăng nhập và mật khẩu đã ghi nhớ từ lần đăng nhập trước lên màn hình Đăng nhập.
    /// </summary>
    private void LoadSavedCredentials()
    {
        try
        {
            var (rememberMe, savedUsername, savedPassword) = _preferencesService.LoadLoginCredentials();

            if (rememberMe && !string.IsNullOrEmpty(savedUsername))
            {
                Username = savedUsername;
                Password = savedPassword;
                RememberMe = true;

            }
        }
        catch { }
    }

    /// <summary>
    /// Kiểm tra kết nối cơ sở dữ liệu khi khởi động màn hình Đăng nhập và hiển thị thông báo lỗi nếu kết nối thất bại.
    /// </summary>
    private async Task TestConnectionAsync()
    {
        var (success, message) = await DatabaseConnectionTester.TestConnectionAsync();
        if (!success)
        {
            ErrorMessage = message;
        }
    }

    /// <summary>
    /// Kiểm tra điều kiện cho phép nhấn nút đăng nhập khi đã nhập đủ tài khoản, mật khẩu và không đang xử lý trên màn hình Đăng nhập.
    /// </summary>
    private bool CanExecuteLogin()
    {
        return !string.IsNullOrWhiteSpace(Username) &&
               !string.IsNullOrWhiteSpace(Password) &&
               !IsLoading;
    }

    /// <summary>
    /// Xác thực tài khoản với cơ sở dữ liệu, lưu tùy chọn ghi nhớ đăng nhập, thiết lập phiên làm việc và điều hướng vào ứng dụng trên màn hình Đăng nhập.
    /// </summary>
    private async Task ExecuteLoginAsync()
    {
        ErrorMessage = string.Empty;
        IsLoading = true;

        try
        {
            if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
            {
                ErrorMessage = "Vui lòng nhập đầy đủ thông tin đăng nhập!";
                return;
            }

            var taiKhoan = await _databaseService.AuthenticateAsync(Username, Password);

            if (taiKhoan != null)
            {
                // X? lý ghi nh? dang nh?p
                if (RememberMe)
                {
                    _preferencesService.SaveLoginCredentials(Username, Password);
                }
                else
                {
                    _preferencesService.ClearLoginCredentials();
                }

                CurrentUserSession.Instance.SetUser(taiKhoan);
                OnLoginSuccess?.Invoke();
            }
            else
            {
                ErrorMessage = "Tên đăng nhập hoặc mật khẩu không đúng!";
            }
        }
        catch (Exception ex) {
            ErrorMessage = $"Lỗi: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Kích hoạt sự kiện chuyển sang luồng khôi phục mật khẩu khi người dùng chọn Quên mật khẩu trên màn hình Đăng nhập.
    /// </summary>
    private void ExecuteForgotPassword(object? parameter)
    {
        OnForgotPassword?.Invoke();
    }

    /// <summary>
    /// Đặt lại thông báo lỗi và xóa thông tin tài khoản trên màn hình Đăng nhập nếu người dùng không bật tùy chọn ghi nhớ.
    /// </summary>
    public void Reset()
    {
        // Ch? xóa password và error n?u KHÔNG ghi nh? dang nh?p
        if (!RememberMe)
        {
            Username = string.Empty;
            Password = string.Empty;
        }
        ErrorMessage = string.Empty;
    }
}
