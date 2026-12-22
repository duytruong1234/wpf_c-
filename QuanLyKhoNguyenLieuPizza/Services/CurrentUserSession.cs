using QuanLyKhoNguyenLieuPizza.Models;

namespace QuanLyKhoNguyenLieuPizza.Services;

/// <summary>
/// Singleton lưu trữ phiên đăng nhập của người dùng hiện tại
/// </summary>
public class CurrentUserSession
{
    private static CurrentUserSession? _instance;
    private TaiKhoan? _currentUser;

    public static CurrentUserSession Instance => _instance ??= new CurrentUserSession();

    private CurrentUserSession() { }

    public TaiKhoan? CurrentUser => _currentUser;

    public string TenNguoiDung => _currentUser?.NhanVien?.HoTen ?? _currentUser?.Username ?? "Ng??i đãng";

    public bool IsLoggedIn => _currentUser != null;

    /// <summary>
    /// Lưu thông tin tài khoản người dùng hiện tại vào phiên làm việc sau khi đăng nhập thành công.
    /// </summary>
    public void SetUser(TaiKhoan taiKhoan)
    {
        _currentUser = taiKhoan;
    }

    /// <summary>
    /// Xóa thông tin tài khoản hiện tại để kết thúc phiên làm việc khi người dùng đăng xuất khỏi hệ thống.
    /// </summary>
    public void Logout()
    {
        _currentUser = null;
    }
}
