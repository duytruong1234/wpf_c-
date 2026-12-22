using QuanLyKhoNguyenLieuPizza.Services;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

public class MainViewModel : BaseViewModel
{
    private object? _currentView;
    private readonly LoginViewModel _loginViewModel;
    private readonly VerifyInfoViewModel _verifyInfoViewModel;
    private readonly OTPViewModel _otpViewModel;
    private readonly ChangePasswordViewModel _changePasswordViewModel;
    private ShellViewModel? _shellViewModel;
    private bool _isChangingPasswordFromShell;

    public object? CurrentView
    {
        get => _currentView;
        set => SetProperty(ref _currentView, value);
    }

    public MainViewModel()
    {
        _loginViewModel = new LoginViewModel();
        _verifyInfoViewModel = new VerifyInfoViewModel();
        _otpViewModel = new OTPViewModel();
        _changePasswordViewModel = new ChangePasswordViewModel();

        // Thiết lập các sự kiện điều hướng
        _loginViewModel.OnLoginSuccess += OnLoginSuccess;
        _loginViewModel.OnForgotPassword += async () =>
        {
            CurrentView = _verifyInfoViewModel;
            await _verifyInfoViewModel.ReloadChucVusAsync();
        };

        _verifyInfoViewModel.OnVerifySuccess += OnVerifyInfoSuccess;
        _verifyInfoViewModel.OnBack += () => CurrentView = _loginViewModel;

        _otpViewModel.OnVerifySuccess += () =>
        {
            _isChangingPasswordFromShell = false;
            _changePasswordViewModel.Reset();
            _changePasswordViewModel.Email = _otpViewModel.Email;
            CurrentView = _changePasswordViewModel;
        };
        _otpViewModel.OnClose += () => CurrentView = _loginViewModel;

        _changePasswordViewModel.OnChangePasswordSuccess += () =>
        {
            if (_isChangingPasswordFromShell && _shellViewModel != null)
            {
                _isChangingPasswordFromShell = false;
                System.Windows.MessageBox.Show(
                    "Đổi mật khẩu thành công!",
                    "Thành công",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
                CurrentView = _shellViewModel;
            }
            else
            {
                CurrentView = _loginViewModel;
            }
        };
        _changePasswordViewModel.OnBack += () =>
        {
            if (_isChangingPasswordFromShell && _shellViewModel != null)
            {
                _isChangingPasswordFromShell = false;
                CurrentView = _shellViewModel;
            }
            else
            {
                CurrentView = _otpViewModel;
            }
        };

        // Bắt đầu với màn hình đăng nhập
        CurrentView = _loginViewModel;
    }

    /// <summary>
    /// Chuyển sang màn hình nhập mã OTP và gửi mã xác thực tới email sau khi xác minh thông tin tài khoản thành công trên cửa sổ chính.
    /// </summary>
    private async void OnVerifyInfoSuccess(string email)
    {
        try
        {
            App.LogToFile($"OnVerifyInfoSuccess START - email: {email}");

            // Chuyển sang view OTP trước để user thấy loading
            App.LogToFile("Setting CurrentView = _otpViewModel");
            CurrentView = _otpViewModel;
            App.LogToFile("CurrentView set OK");

            // Khởi tạo và gửi OTP đến email
            App.LogToFile("Calling InitializeAndSendOTPAsync");
            await _otpViewModel.InitializeAndSendOTPAsync(email);

            App.LogToFile("OnVerifyInfoSuccess DONE");
        }
        catch (Exception ex) {
            App.LogToFile($"OnVerifyInfoSuccess ERROR: {ex}");
            System.Windows.MessageBox.Show(
                $"Lỗi khi gửi OTP: {ex.Message}",
                "Lỗi",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
            CurrentView = _verifyInfoViewModel;
        }
    }

    /// <summary>
    /// Khởi tạo ShellViewModel gắn sự kiện đăng xuất, đổi mật khẩu và chuyển sang giao diện làm việc chính sau khi đăng nhập thành công.
    /// </summary>
    private void OnLoginSuccess()
    {
        // Tạo ShellViewModel SAU khi đăng nhập thành công, khi CurrentUserSession đã được điền
        _shellViewModel = new ShellViewModel();
        _shellViewModel.OnLogout += OnLogout;
        _shellViewModel.OnChangePassword += OnShellChangePassword;

        CurrentView = _shellViewModel;
    }

    /// <summary>
    /// Kiểm tra email tài khoản đang đăng nhập và điều hướng từ màn hình chính (Shell) sang màn hình Đổi mật khẩu.
    /// </summary>
    private void OnShellChangePassword()
    {
        var email = CurrentUserSession.Instance.CurrentUser?.NhanVien?.Email;
        if (string.IsNullOrWhiteSpace(email))
        {
            System.Windows.MessageBox.Show(
                "Tài khoản hiện tại chưa có địa chỉ Email để thực hiện đổi mật khẩu. Vui lòng cập nhật Email trong Hồ sơ cá nhân trước.",
                "Thiếu thông tin Email",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            return;
        }

        _isChangingPasswordFromShell = true;
        _changePasswordViewModel.Reset();
        _changePasswordViewModel.Email = email;
        CurrentView = _changePasswordViewModel;
    }

    /// <summary>
    /// Hủy đăng ký sự kiện của ShellViewModel, xóa phiên đăng nhập hiện tại và đưa ứng dụng về màn hình Đăng nhập.
    /// </summary>
    private void OnLogout()
    {
        // Xóa shell view model khi đăng xuất
        _isChangingPasswordFromShell = false;
        if (_shellViewModel != null)
        {
            _shellViewModel.OnLogout -= OnLogout;
            _shellViewModel.OnChangePassword -= OnShellChangePassword;
            _shellViewModel = null;
        }

        _loginViewModel.Reset();
        CurrentUserSession.Instance.Logout();
        CurrentView = _loginViewModel;
    }
}
