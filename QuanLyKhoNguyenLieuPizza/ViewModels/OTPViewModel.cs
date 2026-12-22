using System.Windows.Input;
using System.Windows.Threading;
using QuanLyKhoNguyenLieuPizza.Services;
using QuanLyKhoNguyenLieuPizza.Core.Commands;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

public class OTPViewModel : BaseViewModel
{
    private readonly EmailService _emailService;
    private string _otpCode = string.Empty;
    private string _errorMessage = string.Empty;
    private string _successMessage = string.Empty;
    private string _countdownText = "05:00";
    private bool _canResend;
    private bool _isLoading;
    private int _remainingSeconds = 300;
    private readonly DispatcherTimer _timer;
    private bool _isSending;

    private string _email = string.Empty;
    private string _currentOTP = string.Empty;

    public string Email
    {
        get => _email;
        set => SetProperty(ref _email, value);
    }

    public string OTPCode
    {
        get => _otpCode;
        set => SetProperty(ref _otpCode, value);
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set => SetProperty(ref _errorMessage, value);
    }

    public string SuccessMessage
    {
        get => _successMessage;
        set => SetProperty(ref _successMessage, value);
    }

    public string CountdownText
    {
        get => _countdownText;
        set => SetProperty(ref _countdownText, value);
    }

    public bool CanResend
    {
        get => _canResend;
        set => SetProperty(ref _canResend, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public ICommand VerifyOTPCommand { get; }
    public ICommand ResendOTPCommand { get; }
    public ICommand CloseCommand { get; }

    public event Action? OnVerifySuccess;
    public event Action? OnClose;

    public OTPViewModel()
    {
        _emailService = new EmailService();

        VerifyOTPCommand = new RelayCommand(ExecuteVerifyOTP, CanExecuteVerifyOTP);
        ResendOTPCommand = new AsyncRelayCommand(async () => await ExecuteResendOTPAsync(), () => CanResend && !IsLoading);
        CloseCommand = new RelayCommand(_ => OnClose?.Invoke());

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += Timer_Tick;
    }

    /// <summary>
    /// Khởi tạo và gửi OTP đến email
    /// </summary>
    public async Task InitializeAndSendOTPAsync(string email)
    {
        // Ngăn gửi nhiều lần cùng lúc
        if (_isSending)
        {
            return;
        }

        _isSending = true;
        try
        {
            Email = email;
            await SendOTPAsync();
            StartCountdown();
        }
        catch (Exception ex) {
            ErrorMessage = $"Lỗi khởi tạo OTP: {ex.Message}";
        }
        finally
        {
            _isSending = false;
        }
    }

    /// <summary>
    /// Tạo mã OTP 6 chữ số mới và gửi qua email đến người dùng trên màn hình Xác thực OTP.
    /// </summary>
    private async Task SendOTPAsync()
    {
        IsLoading = true;
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;

        try
        {
            // Tạo mã OTP mới
            _currentOTP = _emailService.GenerateOTP(6);

            // Gửi OTP qua email
            var (success, message) = await _emailService.SendOTPAsync(Email, _currentOTP);

            if (success)
            {
                SuccessMessage = message;
            }
            else
            {
                ErrorMessage = message;
            }
        }
        catch (Exception ex) {
            ErrorMessage = $"Lỗi gửi OTP: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Khởi động bộ đếm ngược 5 phút và tạm khóa chức năng gửi lại mã trên màn hình Xác thực OTP.
    /// </summary>
    private void StartCountdown()
    {
        _remainingSeconds = 300; // 5 phút
        CanResend = false;
        _timer.Start();
    }

    /// <summary>
    /// Giảm thời gian đếm ngược mỗi giây và mở lại nút gửi lại mã OTP khi hết thời gian chờ trên màn hình Xác thực OTP.
    /// </summary>
    private void Timer_Tick(object? sender, EventArgs e)
    {
        _remainingSeconds--;

        if (_remainingSeconds <= 0)
        {
            _timer.Stop();
            CanResend = true;
            CountdownText = "00:00";
        }
        else
        {
            var minutes = _remainingSeconds / 60;
            var seconds = _remainingSeconds % 60;
            CountdownText = $"{minutes:D2}:{seconds:D2}";
        }
    }

    /// <summary>
    /// Kiểm tra điều kiện cho phép xác nhận khi mã OTP có đủ 6 ký tự và không đang xử lý trên màn hình Xác thực OTP.
    /// </summary>
    private bool CanExecuteVerifyOTP(object? parameter)
    {
        return !string.IsNullOrWhiteSpace(OTPCode) &&
               OTPCode.Length == 6 &&
               !IsLoading;
    }

    /// <summary>
    /// Kiểm tra tính hợp lệ của mã OTP đã nhập với EmailService và phát sự kiện chuyển sang màn hình Đổi mật khẩu nếu hợp lệ.
    /// </summary>
    private void ExecuteVerifyOTP(object? parameter)
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
        IsLoading = true;

        try
        {

            // Xác thực OTP bằng EmailService (nơi lưu OTP thực tế)
            bool isValid = _emailService.VerifyOTP(Email, OTPCode);

            if (isValid)
            {
                SuccessMessage = "Xác thực OTP thành công!";
                _timer.Stop();

                // Gọi thành công trên UI thread để tránh lỗi cross-thread
                try
                {
                    var dispatcher = System.Windows.Application.Current?.Dispatcher;
                    if (dispatcher != null)
                    {
                        dispatcher.BeginInvoke(new Action(() =>
                        {
                            try
                            {
                                OnVerifySuccess?.Invoke();
                            }
                            catch { }
                        }));
                    }
                    else
                    {
                        try
                        {
                            OnVerifySuccess?.Invoke();
                        }
                        catch { }
                    }
                }
                catch { }
                finally
                {
                    // Xóa mã OTP đã nhập
                    OTPCode = string.Empty;
                }
            }
            else
            {
                ErrorMessage = "Mã OTP không chính xác hoặc đã hết hạn!";
            }
        }
        catch (Exception ex) {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Kiểm tra email và gửi lại mã OTP mới kèm khởi động lại bộ đếm ngược trên màn hình Xác thực OTP.
    /// </summary>
    private async Task ExecuteResendOTPAsync()
    {
        if (string.IsNullOrWhiteSpace(Email))
        {
            ErrorMessage = "Email không hợp lệ!";
            return;
        }

        await SendOTPAsync();

        if (string.IsNullOrEmpty(ErrorMessage))
        {
            StartCountdown();
        }
    }
}
