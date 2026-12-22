using System.Text;
using System.Globalization;
using Microsoft.Data.SqlClient;
using System.Data;
using QuanLyKhoNguyenLieuPizza.Models;
using QuanLyKhoNguyenLieuPizza.Core.Interfaces;
using QuanLyKhoNguyenLieuPizza.Services.Repositories;

namespace QuanLyKhoNguyenLieuPizza.Services;

/// <summary>
/// Facade class ủy quyền (delegate) mọi method calls xuống các service con.
/// Giữ nguyên interface IDatabaseService để backward-compatible với tất cả ViewModels.
/// </summary>
public class DatabaseService : IDatabaseService
{
    private readonly string _connectionString;

    // Sub-services
    private readonly AuthService _auth;
    private readonly NguyenLieuService _nguyenLieu;
    private readonly TonKhoService _tonKho;
    private readonly PhieuNhapService _phieuNhap;
    private readonly PhieuXuatService _phieuXuat;
    private readonly NhaCungCapService _nhaCungCap;
    private readonly NhanVienService _nhanVien;
    private readonly PizzaService _pizza;
    private readonly BanHangService _banHang;
    private readonly DashboardService _dashboard;
    private readonly KiemKeService _kiemKe;
    private readonly TieuHaoDuBaoService _tieuHaoDuBao;

    public DatabaseService()
    {
        _connectionString = ConfigurationService.Instance.GetConnectionString();
        _auth = new AuthService(_connectionString);
        _nguyenLieu = new NguyenLieuService(_connectionString);
        _tonKho = new TonKhoService(_connectionString);
        _phieuNhap = new PhieuNhapService(_connectionString);
        _phieuXuat = new PhieuXuatService(_connectionString);
        _nhaCungCap = new NhaCungCapService(_connectionString);
        _nhanVien = new NhanVienService(_connectionString);
        _pizza = new PizzaService(_connectionString);
        _banHang = new BanHangService(_connectionString);
        _dashboard = new DashboardService(_connectionString);
        _kiemKe = new KiemKeService(_connectionString);
        _tieuHaoDuBao = new TieuHaoDuBaoService(_connectionString);
    }

    public DatabaseService(string connectionString)
    {
        _connectionString = connectionString;
        _auth = new AuthService(_connectionString);
        _nguyenLieu = new NguyenLieuService(_connectionString);
        _tonKho = new TonKhoService(_connectionString);
        _phieuNhap = new PhieuNhapService(_connectionString);
        _phieuXuat = new PhieuXuatService(_connectionString);
        _nhaCungCap = new NhaCungCapService(_connectionString);
        _nhanVien = new NhanVienService(_connectionString);
        _pizza = new PizzaService(_connectionString);
        _banHang = new BanHangService(_connectionString);
        _dashboard = new DashboardService(_connectionString);
        _kiemKe = new KiemKeService(_connectionString);
        _tieuHaoDuBao = new TieuHaoDuBaoService(_connectionString);
    }

    // MIGRATION ═══════════════
    /// <summary>
    /// Ủy quyền kiểm tra và bổ sung các cột chữ ký số cho bảng phiếu nhập, phiếu xuất và phiếu kiểm kê khi khởi động hệ thống.
    /// </summary>
    public Task EnsureChuKySoColumnsAsync() => _phieuNhap.EnsureChuKySoColumnsAsync();

    // AUTH ═══════════════
    /// <summary>
    /// Ủy quyền xác thực tên đăng nhập và mật khẩu người dùng cho màn hình Đăng nhập.
    /// </summary>
    public Task<TaiKhoan?> AuthenticateAsync(string username, string password)
        => _auth.AuthenticateAsync(username, password);
    /// <summary>
    /// Ủy quyền lấy danh sách chức vụ cho màn hình Xác minh thông tin và Quản lý nhân viên.
    /// </summary>
    public Task<List<ChucVu>> GetChucVusAsync()
        => _auth.GetChucVusAsync();
    /// <summary>
    /// Ủy quyền xác minh thông tin nhân viên (email, họ tên, ngày sinh, chức vụ) cho chức năng Quên mật khẩu.
    /// </summary>
    public Task<NhanVien?> VerifyUserInfoAsync(string email, string hoTen, DateTime ngaySinh, int chucVuId)
        => _auth.VerifyUserInfoAsync(email, hoTen, ngaySinh, chucVuId);
    /// <summary>
    /// Ủy quyền cập nhật mật khẩu mới theo email cho màn hình Đổi mật khẩu và Hồ sơ cá nhân.
    /// </summary>
    public Task<bool> ChangePasswordAsync(string email, string newPassword)
        => _auth.ChangePasswordAsync(email, newPassword);

    // NGUYÊN LIỆU ═══════════════
    /// <summary>
    /// Ủy quyền lấy danh sách loại nguyên liệu cho trang Quản lý loại nguyên liệu và Quản lý nguyên liệu.
    /// </summary>
    public Task<List<LoaiNguyenLieu>> GetLoaiNguyenLieusAsync()
        => _nguyenLieu.GetLoaiNguyenLieusAsync();

    /// <summary>
    /// Ủy quyền kiểm tra mã nguyên liệu đã tồn tại hay chưa khi thêm hoặc sửa trên trang Quản lý nguyên liệu.
    /// </summary>
    public Task<bool> CheckMaNguyenLieuExistAsync(string maNguyenLieu, int? excludeId = null)
        => _nguyenLieu.CheckMaNguyenLieuExistAsync(maNguyenLieu, excludeId);
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật loại nguyên liệu cho trang Quản lý loại nguyên liệu.
    /// </summary>
    public Task<bool> SaveLoaiNguyenLieuAsync(LoaiNguyenLieu loaiNguyenLieu)
        => _nguyenLieu.SaveLoaiNguyenLieuAsync(loaiNguyenLieu);
    /// <summary>
    /// Ủy quyền xóa loại nguyên liệu theo ID cho trang Quản lý loại nguyên liệu.
    /// </summary>
    public Task<bool> DeleteLoaiNguyenLieuAsync(int loaiNLID)
        => _nguyenLieu.DeleteLoaiNguyenLieuAsync(loaiNLID);
    /// <summary>
    /// Ủy quyền truy vấn danh sách nguyên liệu có lọc theo loại nguyên liệu cho trang Quản lý nguyên liệu.
    /// </summary>
    public Task<List<NguyenLieu>> GetNguyenLieusAsync(int? loaiNLID = null)
        => _nguyenLieu.GetNguyenLieusAsync(loaiNLID);
    /// <summary>
    /// Ủy quyền lấy toàn bộ nguyên liệu kèm thông tin loại, đơn vị tính và tồn kho cho trang Quản lý nguyên liệu và Tồn kho.
    /// </summary>
    public Task<List<NguyenLieu>> GetAllNguyenLieusWithDetailsAsync()
        => _nguyenLieu.GetAllNguyenLieusWithDetailsAsync();
    /// <summary>
    /// Ủy quyền lấy thông tin chi tiết một nguyên liệu theo ID cho trang Quản lý nguyên liệu.
    /// </summary>
    public Task<NguyenLieu?> GetNguyenLieuByIdAsync(int id)
        => _nguyenLieu.GetNguyenLieuByIdAsync(id);
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật thông tin nguyên liệu cho trang Quản lý nguyên liệu.
    /// </summary>
    public Task<bool> SaveNguyenLieuAsync(NguyenLieu nguyenLieu)
        => _nguyenLieu.SaveNguyenLieuAsync(nguyenLieu);
    /// <summary>
    /// Ủy quyền xóa hoặc ngừng hoạt động nguyên liệu theo ID cho trang Quản lý nguyên liệu.
    /// </summary>
    public Task<bool> DeleteNguyenLieuAsync(int nguyenLieuId)
        => _nguyenLieu.DeleteNguyenLieuAsync(nguyenLieuId);
    /// <summary>
    /// Ủy quyền lấy danh sách đơn vị tính cho các trang Quản lý nguyên liệu, Quy đổi đơn vị, Nhập kho và Xuất kho.
    /// </summary>
    public Task<List<DonViTinh>> GetDonViTinhsAsync()
        => _nguyenLieu.GetDonViTinhsAsync();
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật đơn vị tính cho trang Quản lý nguyên liệu.
    /// </summary>
    public Task<bool> SaveDonViTinhAsync(DonViTinh donVi)
        => _nguyenLieu.SaveDonViTinhAsync(donVi);
    /// <summary>
    /// Ủy quyền xóa đơn vị tính theo ID cho trang Quản lý nguyên liệu.
    /// </summary>
    public Task<bool> DeleteDonViTinhAsync(int donViId)
        => _nguyenLieu.DeleteDonViTinhAsync(donViId);
    /// <summary>
    /// Ủy quyền lấy danh sách cấu hình quy đổi đơn vị của một nguyên liệu cho màn hình Quy đổi đơn vị, Nhập kho, Xuất kho và Kiểm kê.
    /// </summary>
    public Task<List<QuyDoiDonVi>> GetQuyDoiDonVisAsync(int nguyenLieuID)
        => _nguyenLieu.GetQuyDoiDonVisAsync(nguyenLieuID);
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật cấu hình quy đổi đơn vị cho màn hình Quy đổi đơn vị.
    /// </summary>
    public Task<bool> SaveQuyDoiDonViAsync(QuyDoiDonVi quyDoi)
        => _nguyenLieu.SaveQuyDoiDonViAsync(quyDoi);
    /// <summary>
    /// Ủy quyền xóa cấu hình quy đổi đơn vị theo ID cho màn hình Quy đổi đơn vị.
    /// </summary>
    public Task<bool> DeleteQuyDoiDonViAsync(int quyDoiId)
        => _nguyenLieu.DeleteQuyDoiDonViAsync(quyDoiId);
    /// <summary>
    /// Ủy quyền cập nhật số lượng tồn kho của một nguyên liệu cho trang Quản lý tồn kho và Quản lý nguyên liệu.
    /// </summary>
    public Task<bool> UpdateTonKhoAsync(int nguyenLieuId, decimal soLuong)
        => _nguyenLieu.UpdateTonKhoAsync(nguyenLieuId, soLuong);
    /// <summary>
    /// Ủy quyền cập nhật số lượng và đơn vị lưu trữ tồn kho cho nguyên liệu trên trang Quản lý tồn kho và Quản lý nguyên liệu.
    /// </summary>
    public Task<bool> UpdateTonKhoDonViAsync(int nguyenLieuId, decimal soLuong, int donViId)
        => _nguyenLieu.UpdateTonKhoDonViAsync(nguyenLieuId, soLuong, donViId);

    // TỒN KHO ═══════════════
    /// <summary>
    /// Ủy quyền truy vấn danh sách tồn kho tất cả nguyên liệu cho trang Quản lý tồn kho.
    /// </summary>
    public Task<List<TonKho>> GetTonKhosAsync()
        => _tonKho.GetTonKhosAsync();
    /// <summary>
    /// Ủy quyền lấy thông tin tồn kho hiện tại của một nguyên liệu theo ID cho trang Quản lý tồn kho và Quản lý nguyên liệu.
    /// </summary>
    public Task<TonKho?> GetTonKhoByNguyenLieuIdAsync(int nguyenLieuId)
        => _nguyenLieu.GetTonKhoByNguyenLieuIdAsync(nguyenLieuId);

    // NHÀ CUNG CẤP ═══════════════
    /// <summary>
    /// Ủy quyền lấy danh sách nhà cung cấp đang hoạt động cho màn hình Quản lý phiếu nhập và Quản lý nguyên liệu.
    /// </summary>
    public Task<List<NhaCungCap>> GetNhaCungCapsAsync()
        => _nhaCungCap.GetNhaCungCapsAsync();
    /// <summary>
    /// Ủy quyền lấy danh sách nhà cung cấp cung ứng một nguyên liệu cụ thể cho trang Quản lý nguyên liệu và Quản lý phiếu nhập.
    /// </summary>
    public Task<List<NhaCungCap>> GetNhaCungCapsByNguyenLieuAsync(int nguyenLieuId)
        => _nhaCungCap.GetNhaCungCapsByNguyenLieuAsync(nguyenLieuId);
    /// <summary>
    /// Ủy quyền lấy danh sách liên kết nguyên liệu - nhà cung cấp kèm giá nhập cho trang Quản lý nguyên liệu và Nhà cung cấp.
    /// </summary>
    public Task<List<NguyenLieuNhaCungCap>> GetNguyenLieuNhaCungCapsAsync(int nguyenLieuId)
        => _nhaCungCap.GetNguyenLieuNhaCungCapsAsync(nguyenLieuId);
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật giá nhập giữa nguyên liệu và nhà cung cấp cho trang Quản lý nguyên liệu và Nhà cung cấp.
    /// </summary>
    public Task<bool> UpsertNguyenLieuNhaCungCapAsync(int nguyenLieuId, int nhaCungCapId, decimal giaNhap)
        => _nhaCungCap.UpsertNguyenLieuNhaCungCapAsync(nguyenLieuId, nhaCungCapId, giaNhap);

    // DASHBOARD ═══════════════
    /// <summary>
    /// Ủy quyền đếm tổng số nguyên liệu đang hoạt động cho thẻ thống kê trên trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<int> GetTotalNguyenLieuCountAsync()
        => _dashboard.GetTotalNguyenLieuCountAsync();
    /// <summary>
    /// Ủy quyền đếm số nguyên liệu còn tồn kho dương cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<int> GetTotalTonKhoCountAsync()
        => _dashboard.GetTotalTonKhoCountAsync();
    /// <summary>
    /// Ủy quyền đếm số nguyên liệu có mức tồn kho thấp dưới ngưỡng cảnh báo cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<int> GetLowStockCountAsync(decimal threshold = 20)
        => _dashboard.GetLowStockCountAsync(threshold);
    /// <summary>
    /// Ủy quyền đếm số lô nguyên liệu sắp hết hạn sử dụng theo FEFO cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<int> GetNearExpiryCountAsync(int days = 7)
        => _dashboard.GetNearExpiryCountAsync(days);
    /// <summary>
    /// Ủy quyền đếm số lô nguyên liệu còn tồn đã quá hạn sử dụng cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<int> GetExpiredCountAsync()
        => _dashboard.GetExpiredCountAsync();
    /// <summary>
    /// Ủy quyền lấy danh sách nguyên liệu tồn kho thấp cho bảng cảnh báo trên trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(string TenNguyenLieu, decimal SoLuongTon, string DonVi, DateTime? HanSuDung)>> GetLowStockItemsAsync(decimal threshold = 20)
        => _dashboard.GetLowStockItemsAsync(threshold);
    /// <summary>
    /// Ủy quyền lấy danh sách lô nguyên liệu sắp hết hạn sử dụng cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(string TenNguyenLieu, decimal SoLuongTon, string DonVi, DateTime? HanSuDung)>> GetNearExpiryItemsAsync(int days = 7)
        => _dashboard.GetNearExpiryItemsAsync(days);
    /// <summary>
    /// Ủy quyền lấy danh sách lô nguyên liệu đã hết hạn sử dụng cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(string TenNguyenLieu, decimal SoLuongTon, string DonVi, DateTime? HanSuDung)>> GetExpiredItemsAsync()
        => _dashboard.GetExpiredItemsAsync();
    /// <summary>
    /// Ủy quyền lấy danh sách nguyên liệu có tồn kho ổn định từ ngưỡng tối thiểu trở lên cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(string TenNguyenLieu, decimal SoLuongTon, string DonVi, DateTime? HanSuDung)>> GetNormalStockItemsAsync(decimal lowThreshold = 20)
        => _dashboard.GetNormalStockItemsAsync(lowThreshold);
    /// <summary>
    /// Ủy quyền lấy danh sách nguyên liệu đã hết tồn kho cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(string TenNguyenLieu, decimal SoLuongTon, string DonVi, DateTime? HanSuDung)>> GetOutOfStockItemsAsync()
        => _dashboard.GetOutOfStockItemsAsync();

    // NHÂN VIÊN ═══════════════
    /// <summary>
    /// Ủy quyền lấy danh sách nhân viên đang làm việc cho bộ lọc trên các trang Phiếu nhập, Phiếu xuất và Kiểm kê.
    /// </summary>
    public Task<List<NhanVien>> GetNhanViensAsync()
        => _phieuNhap.GetNhanViensAsync();

    // PIZZA ═══════════════
    /// <summary>
    /// Ủy quyền lấy danh sách món Pizza kèm kích thước và giá bán cho trang Quản lý Pizza.
    /// </summary>
    public Task<List<Pizza>> GetPizzasAsync()
        => _pizza.GetPizzasAsync();
    /// <summary>
    /// Ủy quyền lấy thông tin món Pizza theo PizzaID (tương thích giao diện cũ) cho trang Quản lý Pizza.
    /// </summary>
    public Task<Pizza?> GetPizzaByIdAsync(int pizzaId)
        => _pizza.GetPizzaByIdAsync(pizzaId);
    /// <summary>
    /// Ủy quyền kiểm tra trùng mã hàng hóa khi tạo mới món Pizza trên trang Quản lý Pizza.
    /// </summary>
    public Task<bool> CheckMaPizzaExistAsync(string maPizza)
        => _pizza.CheckMaPizzaExistAsync(maPizza);
    /// <summary>
    /// Ủy quyền lưu thông tin món Pizza và giá bán theo kích thước cho trang Quản lý Pizza.
    /// </summary>
    public Task<bool> SavePizzaAsync(Pizza pizza)
        => _pizza.SavePizzaAsync(pizza);
    /// <summary>
    /// Ủy quyền xóa món Pizza theo PizzaID (tương thích giao diện cũ) cho trang Quản lý Pizza.
    /// </summary>
    public Task<bool> DeletePizzaAsync(int pizzaId)
        => _pizza.DeletePizzaAsync(pizzaId);
    /// <summary>
    /// Ủy quyền xóa hoặc chuyển sang ngừng bán món ăn theo mã hàng hóa cho trang Quản lý Pizza.
    /// </summary>
    public Task<bool> DeletePizzaByMaAsync(string maHangHoa)
        => _pizza.DeletePizzaByMaAsync(maHangHoa);
    /// <summary>
    /// Ủy quyền bật hoặc tắt trạng thái kinh doanh của món ăn trên trang Quản lý Pizza.
    /// </summary>
    public Task<bool> TogglePizzaTrangThaiAsync(string maHangHoa, bool newStatus)
        => _pizza.TogglePizzaTrangThaiAsync(maHangHoa, newStatus);
    /// <summary>
    /// Ủy quyền lấy danh sách công thức nguyên liệu theo PizzaID cho trang Quản lý Pizza.
    /// </summary>
    public Task<List<CongThuc>> GetCongThucsAsync(int pizzaId)
        => _pizza.GetCongThucsAsync(pizzaId);
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật dòng công thức nguyên liệu theo PizzaID cho trang Quản lý Pizza.
    /// </summary>
    public Task<bool> SaveCongThucAsync(CongThuc congThuc)
        => _pizza.SaveCongThucAsync(congThuc);
    /// <summary>
    /// Ủy quyền xóa dòng công thức nguyên liệu theo CongThucID cho trang Quản lý Pizza.
    /// </summary>
    public Task<bool> DeleteCongThucAsync(int congThucId)
        => _pizza.DeleteCongThucAsync(congThucId);
    /// <summary>
    /// Ủy quyền tính giá vốn theo PizzaID (tương thích giao diện cũ) cho trang Quản lý Pizza.
    /// </summary>
    public Task<decimal> CalculateGiaVonAsync(int pizzaId)
        => _pizza.CalculateGiaVonAsync(pizzaId);
    /// <summary>
    /// Ủy quyền tính giá vốn món Pizza theo mã hàng hóa và kích thước cho trang Quản lý Pizza.
    /// </summary>
    public Task<decimal> CalculateGiaVonByMaAsync(string maHangHoa, string sizeId)
        => _pizza.CalculateGiaVonByMaAsync(maHangHoa, sizeId);
    /// <summary>
    /// Ủy quyền lấy danh sách hàng hóa đang bán đã có công thức chế biến cho màn hình Bán hàng (POS).
    /// </summary>
    public Task<List<HangHoa>> GetHangHoasAsync()
        => _pizza.GetHangHoasAsync();
    /// <summary>
    /// Ủy quyền lấy thông tin chi tiết một hàng hóa theo mã MaHangHoa cho màn hình Bán hàng và Quản lý Pizza.
    /// </summary>
    public Task<HangHoa?> GetHangHoaByIdAsync(string maHangHoa)
        => _pizza.GetHangHoaByIdAsync(maHangHoa);
    /// <summary>
    /// Ủy quyền kiểm tra các nguyên liệu bị thiếu tồn kho theo danh sách hàng hóa để cảnh báo trên màn hình Bán hàng (POS).
    /// </summary>
    public Task<Dictionary<string, List<string>>> GetOutOfStockIngredientsByHangHoaAsync(IEnumerable<string> maHangHoas)
        => _pizza.GetOutOfStockIngredientsByHangHoaAsync(maHangHoas);
    /// <summary>
    /// Ủy quyền lấy danh mục kích thước bánh Pizza cho trang Quản lý Pizza, Quy định và Bán hàng.
    /// </summary>
    public Task<List<DoanhMuc_Size>> GetDoanhMucSizesAsync()
        => _pizza.GetDoanhMucSizesAsync();
    /// <summary>
    /// Ủy quyền lấy danh mục loại đế bánh Pizza cho trang Quản lý quy định và Bán hàng.
    /// </summary>
    public Task<List<DoanhMuc_De>> GetDoanhMucDesAsync()
        => _pizza.GetDoanhMucDesAsync();
    /// <summary>
    /// Ủy quyền lấy danh sách loại hàng hóa cho trang Quản lý Pizza và Bán hàng.
    /// </summary>
    public Task<List<LoaiHangHoa>> GetLoaiHangHoasAsync()
        => _pizza.GetLoaiHangHoasAsync();
    /// <summary>
    /// Ủy quyền lấy bảng giá bán theo kích thước của một hàng hóa cho màn hình Bán hàng và Quản lý Pizza.
    /// </summary>
    public Task<List<GiaTheo_Size>> GetGiaTheoSizeByHangHoaAsync(string maHangHoa)
        => _pizza.GetGiaTheoSizeByHangHoaAsync(maHangHoa);
    /// <summary>
    /// Ủy quyền lấy bảng giá phụ thu theo loại đế tương ứng với kích thước bánh cho hộp thoại Chọn size/đế màn hình Bán hàng.
    /// </summary>
    public Task<List<GiaTheo_De>> GetGiaTheoDeAsync(string sizeId)
        => _pizza.GetGiaTheoDeAsync(sizeId);
    /// <summary>
    /// Ủy quyền lấy định lượng nguyên liệu trong công thức Pizza theo mã hàng hóa và kích thước cho trang Quản lý Pizza.
    /// </summary>
    public Task<List<CongThuc_Pizza>> GetCongThucPizzaAsync(string maHangHoa, string sizeId)
        => _pizza.GetCongThucPizzaAsync(maHangHoa, sizeId);
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật nguyên liệu trong công thức Pizza cho trang Quản lý Pizza.
    /// </summary>
    public Task<bool> SaveCongThucPizzaAsync(CongThuc_Pizza congThuc)
        => _pizza.SaveCongThucPizzaAsync(congThuc);
    /// <summary>
    /// Ủy quyền xóa một nguyên liệu khỏi công thức Pizza theo mã hàng hóa và kích thước cho trang Quản lý Pizza.
    /// </summary>
    public Task<bool> DeleteCongThucPizzaAsync(string maHangHoa, string sizeId, int nguyenLieuId)
        => _pizza.DeleteCongThucPizzaAsync(maHangHoa, sizeId, nguyenLieuId);

    // BÁN HÀNG ═══════════════
    /// <summary>
    /// Ủy quyền lấy danh sách đơn hàng tổng hợp theo khoảng thời gian cho trang Quản lý đơn hàng.
    /// </summary>
    public Task<List<DonHang>> GetDonHangsAsync(DateTime? fromDate = null, DateTime? toDate = null)
        => _banHang.GetDonHangsAsync(fromDate, toDate);
    /// <summary>
    /// Ủy quyền lấy thông tin một đơn hàng theo DonHangID cho trang Quản lý đơn hàng.
    /// </summary>
    public Task<DonHang?> GetDonHangByIdAsync(int donHangId)
        => _banHang.GetDonHangByIdAsync(donHangId);
    /// <summary>
    /// Ủy quyền lấy danh sách chi tiết món ăn của một đơn hàng theo DonHangID cho hộp thoại Chi tiết đơn hàng.
    /// </summary>
    public Task<List<CT_DonHang>> GetDonHangChiTietsAsync(int donHangId)
        => _banHang.GetDonHangChiTietsAsync(donHangId);
    /// <summary>
    /// Ủy quyền lưu đơn hàng mới cùng chi tiết và tự động trừ tồn kho theo công thức cho chức năng Bán hàng.
    /// </summary>
    public Task<int> SaveDonHangAsync(DonHang donHang, List<CT_DonHang> chiTiets)
        => _banHang.SaveDonHangAsync(donHang, chiTiets);
    /// <summary>
    /// Ủy quyền cập nhật trạng thái đơn hàng theo DonHangID cho trang Quản lý đơn hàng.
    /// </summary>
    public Task<bool> UpdateDonHangStatusAsync(int donHangId, byte trangThai)
        => _banHang.UpdateDonHangStatusAsync(donHangId, trangThai);
    /// <summary>
    /// Ủy quyền xóa đơn hàng hoặc xóa phiếu bán hàng kèm hoàn trả tồn kho cho trang Quản lý đơn hàng.
    /// </summary>
    public Task<bool> DeleteDonHangAsync(DonHang donHang)
        => _banHang.DeleteDonHangAsync(donHang);
    /// <summary>
    /// Ủy quyền truy vấn danh sách phiếu bán hàng tại quầy theo khoảng thời gian cho trang Quản lý đơn hàng và Bán hàng.
    /// </summary>
    public Task<List<PhieuBanHang>> GetPhieuBanHangsAsync(DateTime? fromDate = null, DateTime? toDate = null)
        => _banHang.GetPhieuBanHangsAsync(fromDate, toDate);
    /// <summary>
    /// Ủy quyền lấy thông tin chi tiết một phiếu bán hàng theo mã phiếu cho hộp thoại Chi tiết đơn hàng.
    /// </summary>
    public Task<PhieuBanHang?> GetPhieuBanHangByIdAsync(string maPhieuBan)
        => _banHang.GetPhieuBanHangByIdAsync(maPhieuBan);
    /// <summary>
    /// Ủy quyền lấy danh sách chi tiết món ăn của một phiếu bán hàng cho hộp thoại Chi tiết đơn hàng.
    /// </summary>
    public Task<List<CT_PhieuBan>> GetChiTietPhieuBanAsync(string maPhieuBan)
        => _banHang.GetChiTietPhieuBanAsync(maPhieuBan);
    /// <summary>
    /// Ủy quyền lưu phiếu bán hàng tại quầy, trừ kho theo lô FEFO và ghi nhận tiêu hao cho màn hình Bán hàng (POS).
    /// </summary>
    public Task<string> SavePhieuBanHangAsync(PhieuBanHang phieuBan, List<CT_PhieuBan> chiTiets)
        => _banHang.SavePhieuBanHangAsync(phieuBan, chiTiets);
    /// <summary>
    /// Ủy quyền sinh mã phiếu bán hàng tự động tăng dần cho màn hình Bán hàng (POS).
    /// </summary>
    public Task<string> GenerateMaPhieuBanAsync()
        => _banHang.GenerateMaPhieuBanAsync();
    /// <summary>
    /// Ủy quyền cập nhật phương thức thanh toán và ghi chú phiếu bán hàng cho hộp thoại Chỉnh sửa đơn hàng.
    /// </summary>
    public Task<bool> UpdatePhieuBanHangAsync(PhieuBanHang pb)
        => _banHang.UpdatePhieuBanHangAsync(pb);
    /// <summary>
    /// Ủy quyền xóa phiếu bán hàng không hoàn trả tồn kho cho trang Quản lý đơn hàng.
    /// </summary>
    public Task<bool> DeletePhieuBanHangAsync(string maPhieuBan)
        => _banHang.DeletePhieuBanHangAsync(maPhieuBan);
    /// <summary>
    /// Ủy quyền xóa phiếu bán hàng kèm hoàn trả tồn kho, lô FEFO và dữ liệu tiêu hao cho trang Quản lý đơn hàng.
    /// </summary>
    public Task<bool> DeletePhieuBanHangWithRestoreAsync(string maPhieuBan)
        => _banHang.DeletePhieuBanHangWithRestoreAsync(maPhieuBan);

    // THỐNG KÊ BÁN HÀNG ═══════════════
    /// <summary>
    /// Ủy quyền tính tổng doanh thu bán hàng trong khoảng thời gian cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<decimal> GetDoanhThuAsync(DateTime fromDate, DateTime toDate)
        => _dashboard.GetDoanhThuAsync(fromDate, toDate);
    /// <summary>
    /// Ủy quyền đếm tổng số đơn hàng và phiếu bán hoàn thành trong khoảng thời gian cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<int> GetTotalDonHangCountAsync(DateTime fromDate, DateTime toDate)
        => _dashboard.GetTotalDonHangCountAsync(fromDate, toDate);
    /// <summary>
    /// Ủy quyền tính tổng lợi nhuận ước tính trong khoảng thời gian cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<decimal> GetTotalLoiNhuanAsync(DateTime fromDate, DateTime toDate)
        => _dashboard.GetTotalLoiNhuanAsync(fromDate, toDate);
    /// <summary>
    /// Ủy quyền tính tổng chi phí nguyên liệu tiêu hao theo công thức bán hàng cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<decimal> GetChiPhiNguyenLieuAsync(DateTime fromDate, DateTime toDate)
        => _dashboard.GetChiPhiNguyenLieuAsync(fromDate, toDate);
    /// <summary>
    /// Ủy quyền lấy danh sách các món Pizza bán chạy nhất theo số lượng cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(string TenPizza, string KichThuoc, int SoLuongBan, decimal DoanhThu)>> GetTopPizzasAsync(DateTime fromDate, DateTime toDate, int top = 5)
        => _dashboard.GetTopPizzasAsync(fromDate, toDate, top);
    /// <summary>
    /// Ủy quyền lấy danh sách các đơn hàng gần đây nhất cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<DonHang>> GetRecentDonHangsAsync(int top = 10)
        => _dashboard.GetRecentDonHangsAsync(top);
    /// <summary>
    /// Ủy quyền tính tổng doanh thu bán hàng từ quầy POS và đơn hàng hoàn thành cho trang Bảng điều khiển và Quản lý đơn hàng.
    /// </summary>
    public Task<decimal> GetDoanhThuBanHangAsync(DateTime fromDate, DateTime toDate)
        => _dashboard.GetDoanhThuBanHangAsync(fromDate, toDate);
    /// <summary>
    /// Ủy quyền đếm tổng số phiếu bán hàng và đơn hàng hoàn thành cho trang Bảng điều khiển và Quản lý đơn hàng.
    /// </summary>
    public Task<int> GetTotalPhieuBanCountAsync(DateTime fromDate, DateTime toDate)
        => _dashboard.GetTotalPhieuBanCountAsync(fromDate, toDate);

    // ĐỐI SOÁT TIÊU HAO & LÔ HÀNG ═══════════════
    /// <summary>
    /// Ủy quyền lấy bảng đối soát tổng lượng nhập và xuất nguyên liệu theo ngày cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(int NguyenLieuID, string TenNguyenLieu, string DonVi, decimal LuongXuatCheBien, decimal LuongTieuHaoBanHang)>> GetDoiSoatTieuHaoAsync(DateTime ngay)
        => _dashboard.GetDoiSoatTieuHaoAsync(ngay);
    /// <summary>
    /// Ủy quyền lấy danh sách lô hàng còn tồn kho theo FEFO kèm hạn sử dụng cho trang Bảng điều khiển và Tồn kho.
    /// </summary>
    public Task<List<(int PhieuNhapID, string MaPhieuNhap, DateTime NgayNhap, int NguyenLieuID, string TenNguyenLieu, string DonVi, decimal SoLuongNhap, DateTime? HSD, int? HanCanhBao)>> GetTonKhoTheoLoHangAsync()
        => _dashboard.GetTonKhoTheoLoHangAsync();
    /// <summary>
    /// Ủy quyền lấy danh sách các lô hàng sắp hết hạn hoặc đã hết hạn cần cảnh báo cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(int PhieuNhapID, string MaPhieuNhap, DateTime NgayNhap, int NguyenLieuID, string TenNguyenLieu, string DonVi, decimal SoLuongNhap, DateTime HSD, int SoNgayConLai)>> GetLoHangCanhBaoHSDAsync()
        => _dashboard.GetLoHangCanhBaoHSDAsync();
    /// <summary>
    /// Ủy quyền lấy dữ liệu đối soát tổng nhập và xuất nguyên liệu theo khoảng thời gian cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(string MaNL, string TenNL, string DonVi, decimal TongNhap, decimal TongTieuHao)>> GetDoiSoatTieuHaoByRangeAsync(DateTime fromDate, DateTime toDate)
        => _dashboard.GetDoiSoatTieuHaoByRangeAsync(fromDate, toDate);
    /// <summary>
    /// Ủy quyền lấy danh sách biến động hao hụt phát sinh từ các phiếu kiểm kê đã duyệt cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(DateTime NgayKiem, string MaNL, string TenNL, string HSD, decimal TonHeThong, decimal TonThucTe, decimal ChenhLech, string LoaiDieuChinh, string MaPhieuDieuChinh)>> GetBienDongHaoHutAsync(DateTime fromDate, DateTime toDate)
        => _dashboard.GetBienDongHaoHutAsync(fromDate, toDate);
    /// <summary>
    /// Ủy quyền lấy danh sách top món ăn bán chạy theo doanh thu và tỷ trọng cho trang Bảng điều khiển (Dashboard).
    /// </summary>
    public Task<List<(string MaMon, string TenMon, int SoLuongBan, decimal DoanhThu, double TyTrong)>> GetTopMonAnBanChayAsync(DateTime fromDate, DateTime toDate, int top = 10)
        => _dashboard.GetTopMonAnBanChayAsync(fromDate, toDate, top);

    // PHIẾU NHẬP ═══════════════
    /// <summary>
    /// Ủy quyền truy vấn danh sách phiếu nhập kho theo bộ lọc cho trang Quản lý phiếu nhập.
    /// </summary>
    public Task<List<PhieuNhap>> GetPhieuNhapsAsync(string? searchText = null, int? nhanVienId = null, int? nhaCungCapId = null, DateTime? tuNgay = null, DateTime? denNgay = null, List<byte>? trangThaiFilter = null)
        => _phieuNhap.GetPhieuNhapsAsync(searchText, nhanVienId, nhaCungCapId, tuNgay, denNgay, trangThaiFilter);
    /// <summary>
    /// Ủy quyền lấy thông tin chi tiết một phiếu nhập kho theo ID cho trang Quản lý phiếu nhập.
    /// </summary>
    public Task<PhieuNhap?> GetPhieuNhapByIdAsync(int phieuNhapId)
        => _phieuNhap.GetPhieuNhapByIdAsync(phieuNhapId);
    /// <summary>
    /// Ủy quyền lấy danh sách chi tiết nguyên liệu của một phiếu nhập kho cho trang Quản lý phiếu nhập.
    /// </summary>
    public Task<List<CT_PhieuNhap>> GetChiTietPhieuNhapAsync(int phieuNhapId)
        => _phieuNhap.GetChiTietPhieuNhapAsync(phieuNhapId);
    /// <summary>
    /// Ủy quyền xóa phiếu nhập kho và hoàn tác tồn kho nếu phiếu đã duyệt cho trang Quản lý phiếu nhập.
    /// </summary>
    public Task<bool> DeletePhieuNhapAsync(int phieuNhapId)
        => _phieuNhap.DeletePhieuNhapAsync(phieuNhapId);
    /// <summary>
    /// Ủy quyền duyệt phiếu nhập kho, lưu chữ ký số và cộng tồn kho cho trang Quản lý phiếu nhập.
    /// </summary>
    public Task<bool> ApprovePhieuNhapAsync(int phieuNhapId, int nguoiDuyetId, string? chuKySo = null)
        => _phieuNhap.ApprovePhieuNhapAsync(phieuNhapId, nguoiDuyetId, chuKySo);
    /// <summary>
    /// Ủy quyền hủy phiếu nhập kho đang chờ duyệt kèm lý do và chữ ký hủy cho trang Quản lý phiếu nhập.
    /// </summary>
    public Task<bool> CancelPhieuNhapAsync(int phieuNhapId, int nguoiHuyId, string? lyDoHuy = null, string? chuKyHuy = null)
        => _phieuNhap.CancelPhieuNhapAsync(phieuNhapId, nguoiHuyId, lyDoHuy, chuKyHuy);
    /// <summary>
    /// Ủy quyền sinh mã phiếu nhập kho tự động tăng dần cho màn hình Lập phiếu nhập.
    /// </summary>
    public Task<string> GenerateMaPhieuNhapAsync()
        => _phieuNhap.GenerateMaPhieuNhapAsync();
    /// <summary>
    /// Ủy quyền lưu mới hoặc cập nhật phiếu nhập kho cùng chi tiết cho trang Quản lý phiếu nhập.
    /// </summary>
    public Task<int> SavePhieuNhapAsync(PhieuNhap phieuNhap, List<CT_PhieuNhap> chiTiets)
        => _phieuNhap.SavePhieuNhapAsync(phieuNhap, chiTiets);
    /// <summary>
    /// Ủy quyền tính tổng giá trị tiền nhập hàng theo bộ lọc cho trang Quản lý phiếu nhập.
    /// </summary>
    public Task<decimal> GetTotalTongTienPhieuNhapAsync(int? nhanVienId = null, int? nhaCungCapId = null, DateTime? tuNgay = null, DateTime? denNgay = null)
        => _phieuNhap.GetTotalTongTienPhieuNhapAsync(nhanVienId, nhaCungCapId, tuNgay, denNgay);
    /// <summary>
    /// Ủy quyền lấy danh sách nguyên liệu kèm đơn giá nhập gần nhất cho màn hình Lập phiếu nhập.
    /// </summary>
    public Task<List<NguyenLieu>> GetAllNguyenLieusWithPriceAsync()
        => _phieuNhap.GetAllNguyenLieusWithPriceAsync();
    /// <summary>
    /// Ủy quyền lấy danh sách nguyên liệu cung cấp bởi một nhà cung cấp kèm giá nhập cho màn hình Lập phiếu nhập.
    /// </summary>
    public Task<List<NguyenLieu>> GetNguyenLieusByNhaCungCapAsync(int nhaCungCapId)
        => _phieuNhap.GetNguyenLieusByNhaCungCapAsync(nhaCungCapId);

    // PHIẾU XUẤT (extra methods) ═══════════════
    /// <summary>
    /// Ủy quyền truy vấn danh sách phiếu xuất kho theo bộ lọc cho trang Quản lý phiếu xuất.
    /// </summary>
    public Task<List<PhieuXuat>> GetPhieuXuatsAsync(string? searchText = null, int? nhanVienYeuCauId = null, DateTime? tuNgay = null, DateTime? denNgay = null, List<byte>? trangThaiFilter = null)
        => _phieuXuat.GetPhieuXuatsAsync(searchText, nhanVienYeuCauId, tuNgay, denNgay, trangThaiFilter);
    /// <summary>
    /// Ủy quyền lấy thông tin chi tiết một phiếu xuất kho theo ID cho trang Quản lý phiếu xuất.
    /// </summary>
    public Task<PhieuXuat?> GetPhieuXuatByIdAsync(int phieuXuatId)
        => _phieuXuat.GetPhieuXuatByIdAsync(phieuXuatId);
    /// <summary>
    /// Ủy quyền lấy danh sách chi tiết nguyên liệu của một phiếu xuất kho cho trang Quản lý phiếu xuất.
    /// </summary>
    public Task<List<CT_PhieuXuat>> GetChiTietPhieuXuatAsync(int phieuXuatId)
        => _phieuXuat.GetChiTietPhieuXuatAsync(phieuXuatId);
    /// <summary>
    /// Ủy quyền sinh mã phiếu xuất kho tự động tăng dần cho màn hình Lập phiếu xuất.
    /// </summary>
    public Task<string> GenerateMaPhieuXuatAsync()
        => _phieuXuat.GenerateMaPhieuXuatAsync();
    /// <summary>
    /// Ủy quyền lưu mới hoặc cập nhật phiếu xuất kho cùng chi tiết cho trang Quản lý phiếu xuất.
    /// </summary>
    public Task<int> SavePhieuXuatAsync(PhieuXuat phieuXuat, List<CT_PhieuXuat> chiTiets)
        => _phieuXuat.SavePhieuXuatAsync(phieuXuat, chiTiets);
    /// <summary>
    /// Ủy quyền duyệt phiếu xuất kho, lưu chữ ký số và trừ tồn kho theo FEFO cho trang Quản lý phiếu xuất.
    /// </summary>
    public Task<bool> ApprovePhieuXuatAsync(int phieuXuatId, int nhanVienDuyetId, string? chuKySo = null)
        => _phieuXuat.ApprovePhieuXuatAsync(phieuXuatId, nhanVienDuyetId, chuKySo);
    /// <summary>
    /// Ủy quyền hủy phiếu xuất kho đang chờ duyệt kèm lý do và chữ ký hủy cho trang Quản lý phiếu xuất.
    /// </summary>
    public Task<bool> CancelPhieuXuatAsync(int phieuXuatId, int nhanVienDuyetId, string? lyDoHuy = null, string? chuKyHuy = null)
        => _phieuXuat.CancelPhieuXuatAsync(phieuXuatId, nhanVienDuyetId, lyDoHuy, chuKyHuy);
    /// <summary>
    /// Ủy quyền xóa phiếu xuất kho chưa được duyệt cho trang Quản lý phiếu xuất.
    /// </summary>
    public Task<bool> DeletePhieuXuatAsync(int phieuXuatId)
        => _phieuXuat.DeletePhieuXuatAsync(phieuXuatId);
    /// <summary>
    /// Ủy quyền lấy danh sách nguyên liệu còn tồn kho dương để lựa chọn khi lập phiếu xuất trên trang Quản lý phiếu xuất.
    /// </summary>
    public Task<List<NguyenLieu>> GetNguyenLieusWithTonKhoAsync()
        => _phieuXuat.GetNguyenLieusWithTonKhoAsync();

    // NHÀ CUNG CẤP (extra CRUD) ═══════════════
    /// <summary>
    /// Ủy quyền truy vấn danh sách tất cả nhà cung cấp theo từ khóa và trạng thái cho trang Quản lý nhà cung cấp.
    /// </summary>
    public Task<List<NhaCungCap>> GetAllNhaCungCapsAsync(string? searchText = null, bool? trangThai = null)
        => _nhaCungCap.GetAllNhaCungCapsAsync(searchText, trangThai);
    /// <summary>
    /// Ủy quyền lấy thông tin chi tiết một nhà cung cấp theo ID cho trang Quản lý nhà cung cấp.
    /// </summary>
    public Task<NhaCungCap?> GetNhaCungCapByIdAsync(int nhaCungCapId)
        => _nhaCungCap.GetNhaCungCapByIdAsync(nhaCungCapId);
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật thông tin nhà cung cấp cho trang Quản lý nhà cung cấp.
    /// </summary>
    public Task<int> SaveNhaCungCapAsync(NhaCungCap nhaCungCap)
        => _nhaCungCap.SaveNhaCungCapAsync(nhaCungCap);
    /// <summary>
    /// Ủy quyền cập nhật trạng thái hợp tác của nhà cung cấp cho trang Quản lý nhà cung cấp.
    /// </summary>
    public Task<bool> UpdateNhaCungCapTrangThaiAsync(int nhaCungCapId, bool trangThai)
        => _nhaCungCap.UpdateNhaCungCapTrangThaiAsync(nhaCungCapId, trangThai);
    /// <summary>
    /// Ủy quyền xóa nhà cung cấp theo ID cho trang Quản lý nhà cung cấp.
    /// </summary>
    public Task<bool> DeleteNhaCungCapAsync(int nhaCungCapId)
        => _nhaCungCap.DeleteNhaCungCapAsync(nhaCungCapId);
    /// <summary>
    /// Ủy quyền gán nguyên liệu kèm giá nhập vào danh mục cung ứng của nhà cung cấp cho trang Quản lý nhà cung cấp.
    /// </summary>
    public Task<bool> AddNguyenLieuToNhaCungCapAsync(int nguyenLieuId, int nhaCungCapId, decimal giaNhap)
        => _nhaCungCap.AddNguyenLieuToNhaCungCapAsync(nguyenLieuId, nhaCungCapId, giaNhap);
    /// <summary>
    /// Ủy quyền gỡ bỏ liên kết nguyên liệu khỏi nhà cung cấp cho trang Quản lý nhà cung cấp.
    /// </summary>
    public Task<bool> DeleteNguyenLieuFromNhaCungCapAsync(int nguyenLieuId, int nhaCungCapId)
        => _nhaCungCap.DeleteNguyenLieuFromNhaCungCapAsync(nguyenLieuId, nhaCungCapId);
    /// <summary>
    /// Ủy quyền lấy danh sách nguyên liệu thuộc một nhà cung cấp cho trang Quản lý nhà cung cấp.
    /// </summary>
    public Task<List<NguyenLieu>> GetNguyenLieusByNhaCungCapIdAsync(int nhaCungCapId)
        => _nhaCungCap.GetNguyenLieusByNhaCungCapIdAsync(nhaCungCapId);

    // NHÂN VIÊN (extra CRUD) ═══════════════
    /// <summary>
    /// Ủy quyền lấy toàn bộ danh sách chức vụ cho trang Quản lý nhân viên.
    /// </summary>
    public Task<List<ChucVu>> GetAllChucVusAsync()
        => _nhanVien.GetAllChucVusAsync();
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật chức vụ cho trang Quản lý nhân viên.
    /// </summary>
    public Task<int> SaveChucVuAsync(ChucVu chucVu)
        => _nhanVien.SaveChucVuAsync(chucVu);
    /// <summary>
    /// Ủy quyền xóa chức vụ theo ID cho trang Quản lý nhân viên.
    /// </summary>
    public Task<bool> DeleteChucVuAsync(int chucVuId)
        => _nhanVien.DeleteChucVuAsync(chucVuId);
    /// <summary>
    /// Ủy quyền truy vấn danh sách nhân viên đầy đủ theo bộ lọc tìm kiếm, trạng thái và chức vụ cho trang Quản lý nhân viên.
    /// </summary>
    public Task<List<NhanVien>> GetAllNhanViensFullAsync(string? searchText = null, bool? trangThai = null, List<int>? chucVuIds = null)
        => _nhanVien.GetAllNhanViensFullAsync(searchText, trangThai, chucVuIds);
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật thông tin nhân viên cho trang Quản lý nhân viên và Hồ sơ cá nhân.
    /// </summary>
    public Task<int> SaveNhanVienAsync(NhanVien nhanVien)
        => _nhanVien.SaveNhanVienAsync(nhanVien);
    /// <summary>
    /// Ủy quyền cập nhật trạng thái hoạt động của nhân viên cho trang Quản lý nhân viên.
    /// </summary>
    public Task<bool> UpdateNhanVienTrangThaiAsync(int nhanVienId, bool trangThai)
        => _nhanVien.UpdateNhanVienTrangThaiAsync(nhanVienId, trangThai);
    /// <summary>
    /// Ủy quyền xóa nhân viên theo ID cho trang Quản lý nhân viên.
    /// </summary>
    public Task<bool> DeleteNhanVienAsync(int nhanVienId)
        => _nhanVien.DeleteNhanVienAsync(nhanVienId);
    /// <summary>
    /// Ủy quyền cập nhật đường dẫn ảnh đại diện của nhân viên cho trang Hồ sơ cá nhân và Quản lý nhân viên.
    /// </summary>
    public Task<bool> UpdateNhanVienAvatarAsync(int nhanVienId, string hinhAnh)
        => _nhanVien.UpdateNhanVienAvatarAsync(nhanVienId, hinhAnh);
    /// <summary>
    /// Ủy quyền lấy thông tin tài khoản đăng nhập theo mã nhân viên cho trang Quản lý nhân viên và Hồ sơ cá nhân.
    /// </summary>
    public Task<TaiKhoan?> GetTaiKhoanByNhanVienIDAsync(int nhanVienId)
        => _nhanVien.GetTaiKhoanByNhanVienIDAsync(nhanVienId);
    /// <summary>
    /// Ủy quyền tạo tài khoản đăng nhập mới cho nhân viên trên trang Quản lý nhân viên.
    /// </summary>
    public Task<bool> CreateTaiKhoanForNhanVienAsync(int nhanVienId, string username, string password)
        => _nhanVien.CreateTaiKhoanForNhanVienAsync(nhanVienId, username, password);

    // PIZZA / QUY ĐỊNH (extra) ═══════════════
    /// <summary>
    /// Ủy quyền lấy danh sách quy định trọng lượng bột theo kích thước và loại cốt bánh cho trang Quản lý quy định.
    /// </summary>
    public Task<List<QuyDinh_Bot>> GetQuyDinhBotsAsync()
        => _pizza.GetQuyDinhBotsAsync();
    /// <summary>
    /// Ủy quyền lấy danh sách quy định nguyên liệu viền bánh theo đế và kích thước cho trang Quản lý quy định.
    /// </summary>
    public Task<List<QuyDinh_Vien>> GetQuyDinhViensAsync()
        => _pizza.GetQuyDinhViensAsync();
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật quy định trọng lượng bột cho trang Quản lý quy định.
    /// </summary>
    public Task<bool> SaveQuyDinhBotAsync(QuyDinh_Bot item)
        => _pizza.SaveQuyDinhBotAsync(item);
    /// <summary>
    /// Ủy quyền thêm mới hoặc cập nhật quy định nguyên liệu viền bánh cho trang Quản lý quy định.
    /// </summary>
    public Task<bool> SaveQuyDinhVienAsync(QuyDinh_Vien item)
        => _pizza.SaveQuyDinhVienAsync(item);
    /// <summary>
    /// Ủy quyền xóa quy định trọng lượng bột theo kích thước và loại cốt bánh cho trang Quản lý quy định.
    /// </summary>
    public Task<bool> DeleteQuyDinhBotAsync(string sizeId, string loaiCotBanh)
        => _pizza.DeleteQuyDinhBotAsync(sizeId, loaiCotBanh);
    /// <summary>
    /// Ủy quyền xóa quy định nguyên liệu viền bánh theo đế, kích thước và nguyên liệu cho trang Quản lý quy định.
    /// </summary>
    public Task<bool> DeleteQuyDinhVienAsync(string maDeBanh, string sizeId, int nguyenLieuId)
        => _pizza.DeleteQuyDinhVienAsync(maDeBanh, sizeId, nguyenLieuId);

    // KIỂM KÊ KHO ═══════════════
    /// <summary>
    /// Ủy quyền truy vấn danh sách phiếu kiểm kê kho theo bộ lọc cho trang Quản lý kiểm kê.
    /// </summary>
    public Task<List<PhieuKiemKe>> GetPhieuKiemKesAsync(string? searchText = null, DateTime? tuNgay = null, DateTime? denNgay = null, string? trangThai = null)
        => _kiemKe.GetPhieuKiemKesAsync(searchText, tuNgay, denNgay, trangThai);
    /// <summary>
    /// Ủy quyền lấy danh sách chi tiết kiểm kê theo lô của một phiếu kiểm kê cho trang Quản lý kiểm kê.
    /// </summary>
    public Task<List<CT_PhieuKiemKe>> GetChiTietPhieuKiemKeAsync(int kiemKeId)
        => _kiemKe.GetChiTietPhieuKiemKeAsync(kiemKeId);
    /// <summary>
    /// Ủy quyền sinh mã phiếu kiểm kê tự động tăng dần cho trang Quản lý kiểm kê.
    /// </summary>
    public Task<string> GenerateMaPhieuKiemAsync()
        => _kiemKe.GenerateMaPhieuKiemAsync();
    /// <summary>
    /// Ủy quyền lưu mới hoặc cập nhật phiếu kiểm kê bản nháp cùng chi tiết cho trang Quản lý kiểm kê.
    /// </summary>
    public Task<int> SavePhieuKiemKeAsync(PhieuKiemKe phieuKiemKe, List<CT_PhieuKiemKe> chiTiets)
        => _kiemKe.SavePhieuKiemKeAsync(phieuKiemKe, chiTiets);
    /// <summary>
    /// Ủy quyền gửi duyệt phiếu kiểm kê từ bản nháp kèm chữ ký nhân viên kiểm cho trang Quản lý kiểm kê.
    /// </summary>
    public Task<bool> SubmitPhieuKiemKeAsync(int kiemKeId, string? chuKyKiem = null)
        => _kiemKe.SubmitPhieuKiemKeAsync(kiemKeId, chuKyKiem);
    /// <summary>
    /// Ủy quyền duyệt phiếu kiểm kê, tự động sinh phiếu nhập/xuất điều chỉnh và cân bằng tồn kho cho trang Quản lý kiểm kê.
    /// </summary>
    public Task<bool> ApprovePhieuKiemKeAsync(int kiemKeId, int nhanVienDuyetId, string? chuKyDuyet = null, string? ghiChuDuyet = null)
        => _kiemKe.ApprovePhieuKiemKeAsync(kiemKeId, nhanVienDuyetId, chuKyDuyet, ghiChuDuyet);
    /// <summary>
    /// Ủy quyền từ chối và hủy phiếu kiểm kê đang chờ duyệt cho trang Quản lý kiểm kê.
    /// </summary>
    public Task<bool> RejectPhieuKiemKeAsync(int kiemKeId, int nhanVienDuyetId, string? ghiChuDuyet = null)
        => _kiemKe.RejectPhieuKiemKeAsync(kiemKeId, nhanVienDuyetId, ghiChuDuyet);
    /// <summary>
    /// Ủy quyền yêu cầu đếm lại bằng cách trả phiếu kiểm kê về trạng thái bản nháp cho trang Quản lý kiểm kê.
    /// </summary>
    public Task<bool> RequestRecountPhieuKiemKeAsync(int kiemKeId, int nhanVienDuyetId, string? ghiChuDuyet = null)
        => _kiemKe.RequestRecountPhieuKiemKeAsync(kiemKeId, nhanVienDuyetId, ghiChuDuyet);
    /// <summary>
    /// Ủy quyền lấy danh sách nguyên liệu kèm tồn kho hiện tại để lập phiếu trên trang Quản lý kiểm kê.
    /// </summary>
    public Task<List<NguyenLieu>> GetNguyenLieusForKiemKeAsync()
        => _kiemKe.GetNguyenLieusForKiemKeAsync();
    /// <summary>
    /// Ủy quyền lấy danh sách lô hàng nhập còn tồn kho của một nguyên liệu để chọn kiểm đếm trên trang Quản lý kiểm kê.
    /// </summary>
    public Task<List<LoKiemKeOption>> GetLoHangsForKiemKeAsync(int nguyenLieuId)
        => _kiemKe.GetLoHangsForKiemKeAsync(nguyenLieuId);
    /// <summary>
    /// Ủy quyền xóa phiếu kiểm kê đang ở trạng thái bản nháp cho trang Quản lý kiểm kê.
    /// </summary>
    public Task<bool> DeletePhieuKiemKeAsync(int kiemKeId)
        => _kiemKe.DeletePhieuKiemKeAsync(kiemKeId);

    // TIÊU HAO VÀ DỰ BÁO (HOLT-WINTERS) ═══════════════
    /// <summary>
    /// Ủy quyền lấy danh sách tùy chọn lọc nguyên liệu cho trang Tiêu hao và Dự báo.
    /// </summary>
    public Task<List<NguyenLieuFilterOption>> GetNguyenLieuFilterOptionsAsync()
        => _tieuHaoDuBao.GetNguyenLieuFilterOptionsAsync();
    /// <summary>
    /// Ủy quyền lấy danh sách các kỳ tháng có dữ liệu tiêu hao cho bộ lọc trang Tiêu hao và Dự báo.
    /// </summary>
    public Task<List<KyThoiGianOption>> GetAvailablePeriodsAsync()
        => _tieuHaoDuBao.GetAvailablePeriodsAsync();
    /// <summary>
    /// Ủy quyền lấy báo cáo tiêu hao nguyên liệu theo kỳ tháng kèm dự báo kỳ tới cho trang Tiêu hao và Dự báo.
    /// </summary>
    public Task<List<TieuHaoNguyenLieuItem>> GetBaoCaoTieuHaoAsync(DateTime kyTieuHao, int? nguyenLieuId = null)
        => _tieuHaoDuBao.GetBaoCaoTieuHaoAsync(kyTieuHao, nguyenLieuId);
    /// <summary>
    /// Ủy quyền lấy danh sách các món ăn đã bán làm phát sinh tiêu hao một nguyên liệu trong kỳ cho trang Tiêu hao và Dự báo.
    /// </summary>
    public Task<List<MonAnTieuHaoItem>> GetMonAnDaBanTheoNguyenLieuAsync(int nguyenLieuId, string donViKho, DateTime kyTieuHao)
        => _tieuHaoDuBao.GetMonAnDaBanTheoNguyenLieuAsync(nguyenLieuId, donViKho, kyTieuHao);
    /// <summary>
    /// Ủy quyền lấy kết quả dự báo nhu cầu kỳ tới kèm phân tích tồn kho khả dụng theo hạn sử dụng cho trang Tiêu hao và Dự báo.
    /// </summary>
    public Task<List<KetQuaDuBaoItem>> RunHoltWintersForecastAsync(DateTime currentKy, int? filterNguyenLieuId = null)
        => _tieuHaoDuBao.RunHoltWintersForecastAsync(currentKy, filterNguyenLieuId);
    /// <summary>
    /// Ủy quyền lấy thống kê tiêu hao mùa vụ 12 tháng trong năm cho biểu đồ trang Tiêu hao và Dự báo.
    /// </summary>
    public Task<ThongKeMuaVu12ThangResult> GetThongKeMuaVu12ThangAsync(int nguyenLieuId, int nam)
        => _tieuHaoDuBao.GetThongKeMuaVu12ThangAsync(nguyenLieuId, nam);
    /// <summary>
    /// Ủy quyền lấy chuỗi dữ liệu phân tích tiêu hao nguyên liệu theo khoảng kỳ thời gian cho trang Tiêu hao và Dự báo.
    /// </summary>
    public Task<PhanTichTieuHaoRangeResult> GetPhanTichTieuHaoRangeAsync(int nguyenLieuId, DateTime fromKy, DateTime toKy)
        => _tieuHaoDuBao.GetPhanTichTieuHaoRangeAsync(nguyenLieuId, fromKy, toKy);
    /// <summary>
    /// Ủy quyền lấy chi tiết đánh giá và backtest 3 mô hình dự báo (WMA, SES, Holt) cho một nguyên liệu trên trang Tiêu hao và Dự báo.
    /// </summary>
    public Task<SingleIngredientForecastDetail> GetSingleIngredientForecastDetailAsync(
        int nguyenLieuId,
        DateTime? customTrainStart = null,
        DateTime? customTrainEnd = null,
        DateTime? customTestStart = null,
        DateTime? customTestEnd = null,
        bool persistCustomEval = false)
        => _tieuHaoDuBao.GetSingleIngredientForecastDetailAsync(
            nguyenLieuId, customTrainStart, customTrainEnd, customTestStart, customTestEnd, persistCustomEval);
    /// <summary>
    /// Ủy quyền chọn mô hình dự báo chính thức và lưu dự báo kỳ tiếp theo cho một nguyên liệu trên trang Tiêu hao và Dự báo.
    /// </summary>
    public Task<bool> SetActiveForecastModelAsync(
        int nguyenLieuId,
        int chosenDanhGiaId,
        int phuongPhapId,
        DateTime nextKyDuBao,
        decimal nextForecastValue)
        => _tieuHaoDuBao.SetActiveForecastModelAsync(
            nguyenLieuId, chosenDanhGiaId, phuongPhapId, nextKyDuBao, nextForecastValue);
    /// <summary>
    /// Ủy quyền lấy lịch sử các kỳ dự báo và sai số đối chiếu thực tế của một nguyên liệu cho trang Tiêu hao và Dự báo.
    /// </summary>
    public Task<List<LichSuDuBaoRow>> GetLichSuDuBaoAsync(int nguyenLieuId, string donViKho)
        => _tieuHaoDuBao.GetLichSuDuBaoAsync(nguyenLieuId, donViKho);
}
