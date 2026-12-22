using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using QuanLyKhoNguyenLieuPizza.Core.Commands;
using QuanLyKhoNguyenLieuPizza.Models;
using QuanLyKhoNguyenLieuPizza.Services;
using Microsoft.Extensions.DependencyInjection;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

public class CartItem : BaseViewModel
{
    private int _soLuong = 1;

    public HangHoa HangHoa { get; set; } = null!;
    public DoanhMuc_Size Size { get; set; } = null!;
    public DoanhMuc_De? DeBanh { get; set; }
    public decimal GiaBan { get; set; }
    public decimal GiaThem { get; set; }

    private decimal _donGia;
    public decimal DonGia
    {
        get => _donGia;
        set
        {
            if (SetProperty(ref _donGia, value))
                OnPropertyChanged(nameof(ThanhTien));
        }
    }

    public int SoLuong
    {
        get => _soLuong;
        set
        {
            if (SetProperty(ref _soLuong, value))
                OnPropertyChanged(nameof(ThanhTien));
        }
    }
    public decimal ThanhTien => DonGia * SoLuong;

    public string CartKey => $"{HangHoa.MaHangHoa}_{Size.SizeID}_{DeBanh?.MaDeBanh ?? "NONE"}";
}

public class BanHangViewModel : BaseViewModel
{
    private readonly DatabaseService _db;

    // Trạng thái hiển thị
    private bool _isMainView = true;
    private bool _isOrderHistoryView;
    private bool _isOrderDetailOpen;
    private bool _isLoading;
    private bool _isSizeDeDialogOpen;
    private bool _isDeletePhieuBanDialogOpen;
    private bool _isEditPhieuBanDialogOpen;

    // Danh sách sản phẩm & giỏ hàng
    private ObservableCollection<HangHoa> _hangHoas = new();
    private List<HangHoa> _cachedActiveHangHoas = new();
    private ObservableCollection<CartItem> _cartItems = new();
    private ObservableCollection<PhieuBanHang> _phieuBanHangs = new();

    // Lựa chọn Size & Đế
    private ObservableCollection<DoanhMuc_Size> _sizes = new();
    private ObservableCollection<DoanhMuc_De> _deBanhs = new();
    private ObservableCollection<GiaTheo_Size> _giaTheoSizes = new();
    private ObservableCollection<GiaTheo_De> _giaTheoDes = new();
    private DoanhMuc_Size? _selectedSize;
    private DoanhMuc_De? _selectedDe;
    private HangHoa? _selectedHangHoa;
    private List<DoanhMuc_Size> _allSizes = new();
    private List<HangHoa> _currentVariations = new();

    // Thống kê
    private decimal _doanhThuHomNay;
    private int _tongDonHomNay;

    // Chi tiết đơn hàng
    private PhieuBanHang? _selectedPhieuBan;
    private ObservableCollection<CT_PhieuBan> _selectedChiTiets = new();
    private PhieuBanHang? _deletingPhieuBan;
    private PhieuBanHang? _editingPhieuBan;

    // Lọc
    private DateTime _filterFromDate = DateTime.Today;
    private DateTime _filterToDate = DateTime.Today;
    private string _searchText = string.Empty;
    private string _ghiChu = string.Empty;
    private string _selectedPhuongThucTT = "Tiền mặt";
    private string _selectedFilterPhuongThucTT = "Tất cả";

    // Thanh toán chi tiết
    private decimal? _giamGia;
    private decimal? _tienKhachDua;

    #region Thuộc tính
    public bool IsMainView { get => _isMainView; set { SetProperty(ref _isMainView, value); } }
    public bool IsOrderHistoryView { get => _isOrderHistoryView; set { SetProperty(ref _isOrderHistoryView, value); } }
    public bool IsOrderDetailOpen { get => _isOrderDetailOpen; set { SetProperty(ref _isOrderDetailOpen, value); } }
    public bool IsLoading { get => _isLoading; set { SetProperty(ref _isLoading, value); } }
    public bool IsSizeDeDialogOpen { get => _isSizeDeDialogOpen; set { SetProperty(ref _isSizeDeDialogOpen, value); } }
    public bool IsDeletePhieuBanDialogOpen { get => _isDeletePhieuBanDialogOpen; set { SetProperty(ref _isDeletePhieuBanDialogOpen, value); } }
    public bool IsEditPhieuBanDialogOpen { get => _isEditPhieuBanDialogOpen; set { SetProperty(ref _isEditPhieuBanDialogOpen, value); } }
    public PhieuBanHang? EditingPhieuBan { get => _editingPhieuBan; set { SetProperty(ref _editingPhieuBan, value); } }

    public ObservableCollection<HangHoa> HangHoas { get => _hangHoas; set { SetProperty(ref _hangHoas, value); } }
    public ObservableCollection<CartItem> CartItems { get => _cartItems; set { SetProperty(ref _cartItems, value); } }
    public ObservableCollection<PhieuBanHang> PhieuBanHangs { get => _phieuBanHangs; set { SetProperty(ref _phieuBanHangs, value); } }

    public ObservableCollection<DoanhMuc_Size> Sizes { get => _sizes; set { SetProperty(ref _sizes, value); } }
    public ObservableCollection<DoanhMuc_De> DeBanhs { get => _deBanhs; set { SetProperty(ref _deBanhs, value); } }
    public ObservableCollection<GiaTheo_Size> GiaTheoSizes { get => _giaTheoSizes; set { SetProperty(ref _giaTheoSizes, value); } }
    public ObservableCollection<GiaTheo_De> GiaTheoDes { get => _giaTheoDes; set { SetProperty(ref _giaTheoDes, value); } }

    public DoanhMuc_Size? SelectedSize
    {
        get => _selectedSize;
        set
        {
            if (SetProperty(ref _selectedSize, value))
            {
                if (value != null)
                {
                    _ = LoadGiaTheoDeAsync(value.SizeID);
                    UpdateSelectedHangHoaForSize(value.SizeID);
                }
                OnPropertyChanged(nameof(PreviewGiaBanSize));
                OnPropertyChanged(nameof(PreviewGiaThem));
                OnPropertyChanged(nameof(PreviewGia));
            }
        }
    }
    public DoanhMuc_De? SelectedDe
    {
        get => _selectedDe;
        set
        {
            if (SetProperty(ref _selectedDe, value))
            {
                OnPropertyChanged(nameof(PreviewGiaThem));
                OnPropertyChanged(nameof(PreviewGia));
            }
        }
    }
    public HangHoa? SelectedHangHoa { get => _selectedHangHoa; set { SetProperty(ref _selectedHangHoa, value); } }

    public decimal PreviewGiaBanSize
    {
        get
        {
            if (SelectedSize == null) return 0;
            var giaSize = GiaTheoSizes.FirstOrDefault(g => g.SizeID == SelectedSize.SizeID);
            return giaSize?.GiaBan ?? 0;
        }
    }
    public decimal PreviewGiaThem
    {
        get
        {
            if (SelectedDe == null || SelectedSize == null) return 0;
            var giaDe = GiaTheoDes.FirstOrDefault(g => g.MaDeBanh == SelectedDe.MaDeBanh);
            return giaDe?.GiaThem ?? 0;
        }
    }
    public decimal PreviewGia => PreviewGiaBanSize + PreviewGiaThem;

    public decimal TongTienGioHang => CartItems.Sum(c => c.ThanhTien);
    public int TongSoMon => CartItems.Sum(c => c.SoLuong);

    public decimal? GiamGia
    {
        get => _giamGia;
        set
        {
            if (SetProperty(ref _giamGia, value))
                RefreshPaymentTotals();
        }
    }
    public decimal KhachCanTra => Math.Max(0, TongTienGioHang - (GiamGia ?? 0));
    public decimal? TienKhachDua
    {
        get => _tienKhachDua;
        set
        {
            if (SetProperty(ref _tienKhachDua, value))
            {
                OnPropertyChanged(nameof(TienThua));
                OnPropertyChanged(nameof(IsTienKhachThieu));
                OnPropertyChanged(nameof(ThongBaoTienKhachThieu));
            }
        }
    }
    public decimal TienThua => Math.Max(0, (TienKhachDua ?? 0) - KhachCanTra);

    public bool IsTienKhachThieu => !IsChuyenKhoan && TienKhachDua.HasValue && TienKhachDua < KhachCanTra;
    public string ThongBaoTienKhachThieu => IsTienKhachThieu ? $"Khách đưa thiếu {(KhachCanTra - (TienKhachDua ?? 0)):N0}" : "";

    public decimal DoanhThuHomNay { get => _doanhThuHomNay; set { SetProperty(ref _doanhThuHomNay, value); } }
    public int TongDonHomNay { get => _tongDonHomNay; set { SetProperty(ref _tongDonHomNay, value); } }

    public PhieuBanHang? SelectedPhieuBan { get => _selectedPhieuBan; set { SetProperty(ref _selectedPhieuBan, value); } }
    public ObservableCollection<CT_PhieuBan> SelectedChiTiets { get => _selectedChiTiets; set { SetProperty(ref _selectedChiTiets, value); } }
    public PhieuBanHang? DeletingPhieuBan { get => _deletingPhieuBan; set { SetProperty(ref _deletingPhieuBan, value); } }

    private bool _isCheckoutConfirmOpen;
    public bool IsCheckoutConfirmOpen { get => _isCheckoutConfirmOpen; set { SetProperty(ref _isCheckoutConfirmOpen, value); } }

    private bool _isCheckoutSuccessOpen;
    public bool IsCheckoutSuccessOpen { get => _isCheckoutSuccessOpen; set { SetProperty(ref _isCheckoutSuccessOpen, value); } }

    private string _savedMaPhieuBan = "";
    public string SavedMaPhieuBan { get => _savedMaPhieuBan; set { SetProperty(ref _savedMaPhieuBan, value); } }

    public DateTime FilterFromDate { get => _filterFromDate; set { if (SetProperty(ref _filterFromDate, value)) _ = LoadPhieuBanHangsAsync(); } }
    public DateTime FilterToDate { get => _filterToDate; set { if (SetProperty(ref _filterToDate, value)) _ = LoadPhieuBanHangsAsync(); } }
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
                FilterHangHoas();
        }
    }
    public string GhiChu { get => _ghiChu; set { SetProperty(ref _ghiChu, value); } }

    public List<string> DanhSachPhuongThucTT { get; } = new() { "Tiền mặt", "Chuyển khoản" };
    public List<string> FilterPhuongThucTTOptions { get; } = new() { "Tất cả", "Tiền mặt", "Chuyển khoản" };
    public string SelectedFilterPhuongThucTT
    {
        get => _selectedFilterPhuongThucTT;
        set
        {
            if (SetProperty(ref _selectedFilterPhuongThucTT, value))
                _ = LoadPhieuBanHangsAsync();
        }
    }
    public string SelectedPhuongThucTT
    {
        get => _selectedPhuongThucTT;
        set
        {
            if (SetProperty(ref _selectedPhuongThucTT, value))
            {
                OnPropertyChanged(nameof(IsChuyenKhoan));
                OnPropertyChanged(nameof(QrCodeUrl));
                OnPropertyChanged(nameof(IsTienKhachThieu));
                OnPropertyChanged(nameof(ThongBaoTienKhachThieu));
            }
        }
    }

    // Cấu hình VietQR đọc tập trung từ appsettings.json (đồng bộ với PrintService)
    private static string BankId
    {
        get
        {
            var val = ConfigurationService.Instance.GetAppSetting("BankId");
            return string.IsNullOrWhiteSpace(val) ? "MB" : val;
        }
    }

    private static string BankAccount
    {
        get
        {
            var val = ConfigurationService.Instance.GetAppSetting("BankAccountNo");
            return string.IsNullOrWhiteSpace(val) ? "0123456789" : val;
        }
    }

    public bool IsChuyenKhoan => SelectedPhuongThucTT == "Chuyển khoản";
    public string QrCodeUrl => $"https://img.vietqr.io/image/{BankId}-{BankAccount}-compact2.png?amount={KhachCanTra:0}&addInfo=Thanh+toan+Pizza";
    #endregion

    #region Lệnh
    // Điều hướng
    public ICommand ShowPOSCommand { get; }
    public ICommand ShowOrderHistoryCommand { get; }
    public ICommand BackToMainCommand { get; }

    // Bán hàng
    public ICommand SelectHangHoaCommand { get; }
    public ICommand ConfirmAddToCartCommand { get; }
    public ICommand CancelSizeDeDialogCommand { get; }
    public ICommand RemoveFromCartCommand { get; }
    public ICommand IncreaseQuantityCommand { get; }
    public ICommand DecreaseQuantityCommand { get; }
    public ICommand CheckoutCommand { get; }
    public ICommand CancelCheckoutCommand { get; }
    public ICommand ConfirmCheckoutCommand { get; }
    public ICommand CloseCheckoutSuccessCommand { get; }
    public ICommand ClearCartCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand PrintTamTinhCommand { get; }

    // Đơn hàng
    public ICommand ViewOrderDetailCommand { get; }
    public ICommand CloseOrderDetailCommand { get; }
    public ICommand DeletePhieuBanCommand { get; }
    public ICommand CloseDeletePhieuBanDialogCommand { get; }
    public ICommand ConfirmDeletePhieuBanCommand { get; }

    public ICommand EditPhieuBanCommand { get; }
    public ICommand CloseEditPhieuBanDialogCommand { get; }
    public ICommand SaveEditPhieuBanCommand { get; }
    #endregion

    public BanHangViewModel()
    {
        _db = App.Services.GetRequiredService<DatabaseService>();

        // Lệnh điều hướng
        ShowPOSCommand = new RelayCommand(_ => NavigateTo("POS"));
        ShowOrderHistoryCommand = new AsyncRelayCommand(async _ => { NavigateTo("History"); await LoadPhieuBanHangsAsync(); });
        BackToMainCommand = new RelayCommand(_ => NavigateTo("POS"));

        CartItems.CollectionChanged += (s, e) =>
        {
            if (e.NewItems != null)
            {
                foreach (CartItem item in e.NewItems)
                {
                    item.PropertyChanged += CartItem_PropertyChanged;
                }
            }
            if (e.OldItems != null)
            {
                foreach (CartItem item in e.OldItems)
                {
                    item.PropertyChanged -= CartItem_PropertyChanged;
                }
            }
        };

        // Lệnh bán hàng
        SelectHangHoaCommand = new AsyncRelayCommand(ExecuteSelectHangHoaAsync);
        ConfirmAddToCartCommand = new RelayCommand(ExecuteConfirmAddToCart);
        CancelSizeDeDialogCommand = new RelayCommand(_ => IsSizeDeDialogOpen = false);
        RemoveFromCartCommand = new RelayCommand(ExecuteRemoveFromCart);
        IncreaseQuantityCommand = new RelayCommand(ExecuteIncreaseQuantity);
        DecreaseQuantityCommand = new RelayCommand(ExecuteDecreaseQuantity);
        CheckoutCommand = new RelayCommand(ExecuteOpenCheckoutDialog);
        CancelCheckoutCommand = new RelayCommand(_ => IsCheckoutConfirmOpen = false);
        ConfirmCheckoutCommand = new AsyncRelayCommand(ExecuteConfirmCheckoutAsync);
        CloseCheckoutSuccessCommand = new AsyncRelayCommand(ExecuteCloseCheckoutSuccessAsync);
        ClearCartCommand = new RelayCommand(_ => { CartItems.Clear(); RefreshCartTotals(); });
        RefreshCommand = new AsyncRelayCommand(async _ => await InitializeAsync());
        PrintTamTinhCommand = new RelayCommand(_ => ExecutePrintTamTinh());

        // Đơn hàng
        ViewOrderDetailCommand = new AsyncRelayCommand(ExecuteViewOrderDetailAsync);
        CloseOrderDetailCommand = new RelayCommand(_ => IsOrderDetailOpen = false);
        DeletePhieuBanCommand = new RelayCommand(ExecuteDeletePhieuBan);
        CloseDeletePhieuBanDialogCommand = new RelayCommand(_ => { IsDeletePhieuBanDialogOpen = false; DeletingPhieuBan = null; });
        ConfirmDeletePhieuBanCommand = new AsyncRelayCommand(ExecuteConfirmDeletePhieuBanAsync);

        EditPhieuBanCommand = new RelayCommand(ExecuteEditPhieuBan);
        CloseEditPhieuBanDialogCommand = new RelayCommand(_ => { IsEditPhieuBanDialogOpen = false; EditingPhieuBan = null; });
        SaveEditPhieuBanCommand = new AsyncRelayCommand(ExecuteSaveEditPhieuBanAsync);

        _ = InitializeAsync();
    }

    /// <summary>
    /// Khởi tạo dữ liệu ban đầu gồm danh sách hàng hóa, thống kê trong ngày và danh mục cỡ bánh, đế bánh cho màn hình Bán hàng (POS).
    /// </summary>
    private async Task InitializeAsync()
    {
        IsLoading = true;
        try
        {
            await LoadHangHoasAsync();
            await LoadStatsAsync();
            await LoadSupportDataAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    #region Điều hướng
    /// <summary>
    /// Chuyển đổi chế độ hiển thị giữa giao diện bán hàng POS và giao diện lịch sử đơn hàng trên màn hình Bán hàng (POS).
    /// </summary>
    private void NavigateTo(string view)
    {
        IsMainView = view == "POS";
        IsOrderHistoryView = view == "History";
    }
    #endregion

    #region Tải dữ liệu
    /// <summary>
    /// Tải danh sách hàng hóa đang hoạt động từ cơ sở dữ liệu, kiểm tra tình trạng tồn kho nguyên liệu và lọc hiển thị trên màn hình Bán hàng (POS).
    /// </summary>
    private async Task LoadHangHoasAsync()
    {
        var hangHoas = await _db.GetHangHoasAsync();
        _cachedActiveHangHoas = hangHoas;

        await RefreshStockStatusAsync();
        FilterHangHoas();
    }

    /// <summary>
    /// Kiểm tra định lượng nguyên liệu tồn kho cho từng hàng hóa và gắn cờ hết hàng kèm ghi chú nguyên liệu thiếu trên màn hình Bán hàng (POS).
    /// </summary>
    private async Task RefreshStockStatusAsync()
    {
        if (_cachedActiveHangHoas.Count == 0)
            return;

        var missingMap = await _db.GetOutOfStockIngredientsByHangHoaAsync(
            _cachedActiveHangHoas.Select(h => h.MaHangHoa));

        foreach (var hangHoa in _cachedActiveHangHoas)
        {
            if (missingMap.TryGetValue(hangHoa.MaHangHoa, out var missing) && missing.Count > 0)
            {
                hangHoa.IsOutOfStock = true;
                hangHoa.OutOfStockNote = $"Thiếu: {string.Join(", ", missing)}";
            }
            else
            {
                hangHoa.IsOutOfStock = false;
                hangHoa.OutOfStockNote = string.Empty;
            }
        }
    }

    /// <summary>
    /// Tải tổng doanh thu và tổng số phiếu bán trong ngày hôm nay lên thanh thống kê của màn hình Bán hàng (POS).
    /// </summary>
    private async Task LoadStatsAsync()
    {
        var today = DateTime.Today;
        DoanhThuHomNay = await _db.GetDoanhThuBanHangAsync(today, today);
        TongDonHomNay = await _db.GetTotalPhieuBanCountAsync(today, today);
    }

    /// <summary>
    /// Tải danh sách phiếu bán hàng theo khoảng ngày, quyền xem của nhân viên và phương thức thanh toán trên tab Lịch sử đơn hàng của màn hình Bán hàng (POS).
    /// </summary>
    private async Task LoadPhieuBanHangsAsync()
    {
        var phieuBans = await _db.GetPhieuBanHangsAsync(FilterFromDate, FilterToDate);

        var currentNhanVienId = CurrentUserSession.Instance.CurrentUser?.NhanVienID;
        var chucVuTen = (CurrentUserSession.Instance.CurrentUser?.NhanVien?.ChucVu?.TenChucVu?.Trim() ?? "").ToLower();
        bool isQuanLy = chucVuTen.Contains("quản lý") || chucVuTen.Contains("quan ly");

        // Quản lý xem được tất cả, còn lại chỉ xem đơn hàng của mình
        if (!isQuanLy)
        {
            phieuBans = phieuBans.Where(p => p.NhanVienBanID == currentNhanVienId).ToList();
        }

        // Lọc theo phương thức thanh toán
        if (!string.IsNullOrEmpty(SelectedFilterPhuongThucTT) && SelectedFilterPhuongThucTT != "Tất cả")
        {
            phieuBans = phieuBans.Where(p => p.PhuongThucTT == SelectedFilterPhuongThucTT).ToList();
        }

        PhieuBanHangs = new ObservableCollection<PhieuBanHang>(phieuBans);
    }

    /// <summary>
    /// Tải danh mục kích cỡ bánh và danh mục đế bánh từ cơ sở dữ liệu làm dữ liệu hỗ trợ cho màn hình Bán hàng (POS).
    /// </summary>
    private async Task LoadSupportDataAsync()
    {
        var sizes = await _db.GetDoanhMucSizesAsync();
        _allSizes = sizes;
        Sizes = new ObservableCollection<DoanhMuc_Size>(sizes);
        var des = await _db.GetDoanhMucDesAsync();
        DeBanhs = new ObservableCollection<DoanhMuc_De>(des);
    }

    /// <summary>
    /// Tải bảng phụ thu theo loại đế bánh ứng với kích cỡ đã chọn và cập nhật giá xem trước trong hộp thoại chọn Size và Đế của màn hình Bán hàng (POS).
    /// </summary>
    private async Task LoadGiaTheoDeAsync(string sizeId)
    {
        var giaTheoDes = await _db.GetGiaTheoDeAsync(sizeId);
        GiaTheoDes = new ObservableCollection<GiaTheo_De>(giaTheoDes);
        OnPropertyChanged(nameof(PreviewGiaThem));
        OnPropertyChanged(nameof(PreviewGia));
    }

    /// <summary>
    /// Cập nhật biến thể hàng hóa đang chọn tương ứng với kích cỡ bánh người dùng chọn trong hộp thoại thêm món của màn hình Bán hàng (POS).
    /// </summary>
    private void UpdateSelectedHangHoaForSize(string sizeId)
    {
        if (_currentVariations == null || _currentVariations.Count == 0) return;

        var matchingVar = _currentVariations.FirstOrDefault(v => {
            var gia = GiaTheoSizes.FirstOrDefault(g => g.MaHangHoa == v.MaHangHoa && g.SizeID == sizeId);
            return gia != null;
        });

        if (matchingVar != null)
        {
            SelectedHangHoa = matchingVar;
        }
    }

    /// <summary>
    /// Lọc danh sách hàng hóa theo từ khóa tìm kiếm và gom nhóm các biến thể cùng tên để hiển thị danh mục món ăn trên màn hình Bán hàng (POS).
    /// </summary>
    private void FilterHangHoas()
    {
        List<HangHoa> filteredActive;
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            filteredActive = _cachedActiveHangHoas;
        }
        else
        {
            var search = SearchText.ToLower();
            filteredActive = _cachedActiveHangHoas.Where(h =>
                (h.TenHangHoa?.ToLower().Contains(search) ?? false) ||
                h.MaHangHoa.ToLower().Contains(search)).ToList();
        }

        var grouped = filteredActive
            .GroupBy(h => h.TenHangHoa ?? string.Empty)
            .Select(g =>
            {
                var rep = g.First();
                bool allOutOfStock = g.All(h => h.IsOutOfStock);

                return new HangHoa
                {
                    MaHangHoa = rep.MaHangHoa.Split('-')[0].Trim(),
                    TenHangHoa = rep.TenHangHoa,
                    HinhAnh = rep.HinhAnh,
                    DonViID = rep.DonViID,
                    LoaiHangHoaID = rep.LoaiHangHoaID,
                    TinhTrang = rep.TinhTrang,
                    DonViTinh = rep.DonViTinh,
                    LoaiHangHoa = rep.LoaiHangHoa,
                    IsOutOfStock = allOutOfStock,
                    OutOfStockNote = allOutOfStock ? "Tất cả các cỡ bánh đều hết hàng" : string.Empty
                };
            })
            .ToList();

        HangHoas = new ObservableCollection<HangHoa>(grouped);
    }
    #endregion

    #region Thao tác giỏ hàng
    /// <summary>
    /// Kiểm tra tình trạng còn hàng, tải bảng giá theo kích cỡ khả dụng của món được chọn và mở hộp thoại chọn Size và Đế trên màn hình Bán hàng (POS).
    /// </summary>
    private async Task ExecuteSelectHangHoaAsync(object? parameter)
    {
        if (parameter is not HangHoa displayHh) return;
        if (displayHh.IsOutOfStock)
        {
            var note = string.IsNullOrWhiteSpace(displayHh.OutOfStockNote) ? "Pizza này đang hết nguyên liệu." : displayHh.OutOfStockNote;
            MessageBox.Show(note, "Hết hàng", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // 1. Tìm tất cả các biến thể của pizza này
        _currentVariations = _cachedActiveHangHoas
            .Where(h => h.TenHangHoa == displayHh.TenHangHoa)
            .ToList();

        // 2. Tải giá cho tất cả các size của pizza này
        var allGiaTheoSizes = new List<GiaTheo_Size>();
        foreach (var v in _currentVariations)
        {
            var gia = await _db.GetGiaTheoSizeByHangHoaAsync(v.MaHangHoa);
            allGiaTheoSizes.AddRange(gia);
        }
        GiaTheoSizes = new ObservableCollection<GiaTheo_Size>(allGiaTheoSizes);

        // 3. Lọc danh sách sizes có sẵn cho pizza này để hiển thị trong combobox
        var availableSizeIds = GiaTheoSizes.Select(g => g.SizeID).Distinct().ToList();
        var dialogSizes = _allSizes.Where(s => availableSizeIds.Contains(s.SizeID)).ToList();
        Sizes = new ObservableCollection<DoanhMuc_Size>(dialogSizes);

        // 4. Đặt lại giá trị private về null để chắc chắn kích hoạt Setter PropertyChanged khi gán mới
        _selectedSize = null;
        _selectedDe = null;

        // Chọn size đầu tiên khả dụng (ưu tiên size còn hàng)
        var firstInStockVar = _currentVariations.FirstOrDefault(v => !v.IsOutOfStock);
        if (firstInStockVar != null)
        {
            var firstInStockSizeId = GiaTheoSizes.FirstOrDefault(g => g.MaHangHoa == firstInStockVar.MaHangHoa)?.SizeID;
            SelectedSize = Sizes.FirstOrDefault(s => s.SizeID == firstInStockSizeId) ?? Sizes.FirstOrDefault();
        }
        else
        {
            SelectedSize = Sizes.FirstOrDefault();
        }

        SelectedDe = DeBanhs.FirstOrDefault();

        IsSizeDeDialogOpen = true;
    }

    /// <summary>
    /// Xác nhận thêm món đã chọn cỡ bánh và đế bánh vào giỏ hàng (hoặc tăng số lượng nếu đã tồn tại) và tính lại tổng tiền trên màn hình Bán hàng (POS).
    /// </summary>
    private void ExecuteConfirmAddToCart(object? parameter)
    {
        if (SelectedHangHoa == null || SelectedSize == null) return;

        if (SelectedDe == null)
        {
            MessageBox.Show("Vui lòng chọn đế bánh!", "Cảnh báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Tìm giá cho size đã chọn
        var giaSize = GiaTheoSizes.FirstOrDefault(g => g.SizeID == SelectedSize.SizeID);
        decimal giaBan = giaSize?.GiaBan ?? 0;

        // Tìm giá bổ sung cho đế bánh đã chọn
        decimal giaThem = 0;
        if (SelectedDe != null)
        {
            var giaDe = GiaTheoDes.FirstOrDefault(g => g.MaDeBanh == SelectedDe.MaDeBanh);
            giaThem = giaDe?.GiaThem ?? 0;
        }

        var cartKey = $"{SelectedHangHoa.MaHangHoa}_{SelectedSize.SizeID}_{SelectedDe?.MaDeBanh ?? "NONE"}";
        var existing = CartItems.FirstOrDefault(c => c.CartKey == cartKey);
        if (existing != null)
        {
            existing.SoLuong++;
        }
        else
        {
            CartItems.Add(new CartItem
            {
                HangHoa = SelectedHangHoa,
                Size = SelectedSize,
                DeBanh = SelectedDe,
                GiaBan = giaBan,
                GiaThem = giaThem,
                DonGia = giaBan + giaThem,
                SoLuong = 1
            });
        }

        IsSizeDeDialogOpen = false;
        RefreshCartTotals();
    }

    /// <summary>
    /// Lắng nghe thay đổi thành tiền của từng dòng trong giỏ hàng để cập nhật tổng thanh toán trên màn hình Bán hàng (POS).
    /// </summary>
    private void CartItem_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CartItem.ThanhTien))
        {
            RefreshCartTotals();
        }
    }

    /// <summary>
    /// Xóa một món ăn khỏi giỏ hàng và cập nhật lại tổng tiền trên màn hình Bán hàng (POS).
    /// </summary>
    private void ExecuteRemoveFromCart(object? parameter)
    {
        if (parameter is not CartItem item) return;
        CartItems.Remove(item);
        RefreshCartTotals();
    }

    /// <summary>
    /// Tăng số lượng của một món trong giỏ hàng thêm 1 đơn vị và cập nhật lại tổng tiền trên màn hình Bán hàng (POS).
    /// </summary>
    private void ExecuteIncreaseQuantity(object? parameter)
    {
        if (parameter is not CartItem item) return;
        item.SoLuong++;
        RefreshCartTotals();
    }

    /// <summary>
    /// Giảm số lượng của một món trong giỏ hàng hoặc xóa khỏi giỏ nếu số lượng giảm về 0 trên màn hình Bán hàng (POS).
    /// </summary>
    private void ExecuteDecreaseQuantity(object? parameter)
    {
        if (parameter is not CartItem item) return;
        if (item.SoLuong > 1)
            item.SoLuong--;
        else
            CartItems.Remove(item);
        RefreshCartTotals();
    }

    /// <summary>
    /// Phát thông báo cập nhật tổng tiền giỏ hàng, tổng số món và các chỉ số thanh toán trên giao diện màn hình Bán hàng (POS).
    /// </summary>
    private void RefreshCartTotals()
    {
        OnPropertyChanged(nameof(TongTienGioHang));
        OnPropertyChanged(nameof(TongSoMon));
        RefreshPaymentTotals();
    }

    /// <summary>
    /// Phát thông báo cập nhật số tiền khách cần trả, tiền thừa, mã QR chuyển khoản và cảnh báo thiếu tiền trên màn hình Bán hàng (POS).
    /// </summary>
    private void RefreshPaymentTotals()
    {
        OnPropertyChanged(nameof(KhachCanTra));
        OnPropertyChanged(nameof(TienThua));
        OnPropertyChanged(nameof(QrCodeUrl));
        OnPropertyChanged(nameof(IsTienKhachThieu));
        OnPropertyChanged(nameof(ThongBaoTienKhachThieu));
    }

    /// <summary>
    /// Khởi tạo hóa đơn tạm tính từ giỏ hàng hiện tại (chưa lưu cơ sở dữ liệu) và gửi sang PrintService để in trên màn hình Bán hàng (POS).
    /// </summary>
    private void ExecutePrintTamTinh()
    {
        if (!CartItems.Any())
        {
            MessageBox.Show("Giỏ hàng trống!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        // Tạo phiếu tạm tính (chưa lưu DB) - convert sang DonHang/CT_DonHang để dùng chung print
        var tempDonHang = new DonHang
        {
            MaDonHang = "TẠM TÍNH",
            NgayTao = DateTime.Now,
            TongTien = TongTienGioHang,
            GiamGia = GiamGia ?? 0,
            ThanhToan = KhachCanTra,
            TienKhachDua = TienKhachDua,
            GhiChu = GhiChu,
            PhuongThucTT = SelectedPhuongThucTT,
            NhanVien = CurrentUserSession.Instance.CurrentUser?.NhanVien
        };
        var chiTiets = CartItems.Select(c => new CT_DonHang
        {
            SoLuong = c.SoLuong,
            DonGia = c.DonGia,
            ThanhTien = c.ThanhTien,
            Pizza = new Pizza
            {
                TenPizza = c.HangHoa.TenHangHoa ?? "",
                KichThuoc = c.Size.TenSize ?? ""
            }
        });
        PrintService.PrintHoaDonBanHang(tempDonHang, chiTiets);
    }

    /// <summary>
    /// Kiểm tra điều kiện hợp lệ trước khi thanh toán gồm giỏ hàng không rỗng, mức giảm giá hợp lệ và đủ tiền khách đưa trên màn hình Bán hàng (POS).
    /// </summary>
    private bool ValidateCheckoutInput()
    {
        if (!CartItems.Any())
        {
            MessageBox.Show("Giỏ hàng trống!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (GiamGia.HasValue && GiamGia.Value < 0)
        {
            MessageBox.Show("Số tiền giảm giá không được nhỏ hơn 0!", "Cảnh báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (GiamGia.HasValue && GiamGia.Value > TongTienGioHang)
        {
            MessageBox.Show(
                $"Số tiền giảm giá ({GiamGia.Value:N0}đ) không được vượt quá tổng tiền đơn hàng ({TongTienGioHang:N0}đ)!",
                "Cảnh báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (!IsChuyenKhoan && KhachCanTra > 0 && (!TienKhachDua.HasValue || TienKhachDua.Value < KhachCanTra))
        {
            MessageBox.Show(
                $"Tiền khách đưa chưa đủ để thanh toán (cần {KhachCanTra:N0}đ)!",
                "Thiếu tiền thanh toán", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Kiểm tra dữ liệu thanh toán và mở hộp thoại xác nhận thanh toán đơn hàng trên màn hình Bán hàng (POS).
    /// </summary>
    private void ExecuteOpenCheckoutDialog(object? parameter)
    {
        if (!ValidateCheckoutInput())
            return;
        IsCheckoutConfirmOpen = true;
    }

    /// <summary>
    /// Xử lý xác nhận thanh toán, lưu phiếu bán hàng kèm chi tiết xuống cơ sở dữ liệu và trừ tồn kho nguyên liệu tự động trên màn hình Bán hàng (POS).
    /// </summary>
    private async Task ExecuteConfirmCheckoutAsync(object? parameter)
    {
        if (!ValidateCheckoutInput())
        {
            IsCheckoutConfirmOpen = false;
            return;
        }

        IsCheckoutConfirmOpen = false;
        IsLoading = true;
        try
        {
            var nhanVienId = CurrentUserSession.Instance.CurrentUser?.NhanVien?.NhanVienID;
            var maPhieuBan = await _db.GenerateMaPhieuBanAsync();
            var giamGiaHopLe = Math.Clamp(GiamGia ?? 0, 0, TongTienGioHang);

            var phieuBan = new PhieuBanHang
            {
                MaPhieuBan = maPhieuBan,
                NhanVienBanID = nhanVienId,
                NgayBan = DateTime.Now,
                TongTien = TongTienGioHang,
                GiamGia = giamGiaHopLe,
                ThanhToan = Math.Max(0, TongTienGioHang - giamGiaHopLe),
                GhiChu = string.IsNullOrWhiteSpace(GhiChu) ? null : GhiChu.Trim(),
                PhuongThucTT = SelectedPhuongThucTT
            };

            var chiTiets = CartItems.Select(c => new CT_PhieuBan
            {
                MaHangHoa = c.HangHoa.MaHangHoa,
                SizeID = c.Size.SizeID,
                MaDeBanh = c.DeBanh?.MaDeBanh,
                SoLuong = c.SoLuong,
                ThanhTien = c.ThanhTien
            }).ToList();

            var savedMa = await _db.SavePhieuBanHangAsync(phieuBan, chiTiets);

            // Tắt hiệu ứng loading trước khi hiển thị popup
            IsLoading = false;
            await Task.Delay(150); // Đợi WPF cập nhật giao diện (ẩn overlay)

            if (!string.IsNullOrEmpty(savedMa))
            {
                SavedMaPhieuBan = savedMa;
                IsCheckoutSuccessOpen = true;
            }
            else
            {
                MessageBox.Show("Có lỗi xảy ra khi tạo phiếu bán!", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex) {
            App.LogToFile($"ExecuteConfirmCheckoutAsync error: {ex}");
            bool isStockError = ex.Message.Contains("Không đủ", StringComparison.OrdinalIgnoreCase)
                             || ex.Message.Contains("tồn kho", StringComparison.OrdinalIgnoreCase)
                             || ex.Message.Contains("SoLuongCon", StringComparison.OrdinalIgnoreCase);
            MessageBox.Show(
                isStockError
                    ? $"Không thể thanh toán do nguyên liệu trong kho không đủ.\n\nChi tiết: {ex.Message}"
                    : $"Không thể hoàn tất thanh toán.\n\nChi tiết: {ex.Message}",
                isStockError ? "Lỗi tồn kho" : "Lỗi thanh toán",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Đóng hộp thoại thông báo thanh toán thành công, làm mới giỏ hàng, đặt lại thông tin thanh toán và cập nhật thống kê cũng như trạng thái tồn kho trên màn hình Bán hàng (POS).
    /// </summary>
    private async Task ExecuteCloseCheckoutSuccessAsync(object? parameter)
    {
        IsCheckoutSuccessOpen = false;
        CartItems.Clear();
        GhiChu = string.Empty;
        SelectedPhuongThucTT = "Tiền mặt";
        GiamGia = null;
        TienKhachDua = null;
        RefreshCartTotals();
        await LoadStatsAsync();
        await RefreshStockStatusAsync();
        FilterHangHoas();
    }
    #endregion

    #region Đơn hàng
    /// <summary>
    /// Tải danh sách chi tiết món ăn của một phiếu bán hàng và mở hộp thoại xem chi tiết đơn hàng trên màn hình Bán hàng (POS).
    /// </summary>
    private async Task ExecuteViewOrderDetailAsync(object? parameter)
    {
        if (parameter is not PhieuBanHang pb) return;
        SelectedPhieuBan = pb;
        var chiTiets = await _db.GetChiTietPhieuBanAsync(pb.MaPhieuBan);
        SelectedChiTiets = new ObservableCollection<CT_PhieuBan>(chiTiets);
        IsOrderDetailOpen = true;
    }

    /// <summary>
    /// Kiểm tra quy tắc giới hạn 24 giờ kể từ lúc tạo và mở hộp thoại xác nhận xóa phiếu bán hàng trên màn hình Bán hàng (POS).
    /// </summary>
    private void ExecuteDeletePhieuBan(object? parameter)
    {
        if (parameter is not PhieuBanHang pb) return;

        // Kiểm tra quyền xóa trong vòng 24h
        if (pb.NgayBan.HasValue && (DateTime.Now - pb.NgayBan.Value).TotalHours > 24)
        {
            System.Windows.MessageBox.Show(
                "Không thể xóa hóa đơn đã quá 24 giờ kể từ thời điểm tạo!",
                "Không được phép",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            return;
        }

        DeletingPhieuBan = pb;
        IsDeletePhieuBanDialogOpen = true;
    }

    /// <summary>
    /// Xác nhận xóa phiếu bán hàng, tự động hoàn trả nguyên liệu vào kho nếu đơn trong vòng 24 giờ và cập nhật lại thống kê cũng như tồn kho trên màn hình Bán hàng (POS).
    /// </summary>
    private async Task ExecuteConfirmDeletePhieuBanAsync(object? parameter)
    {
        if (DeletingPhieuBan == null) return;

        IsLoading = true;
        try
        {
            bool success;
            bool isWithin24h = DeletingPhieuBan.NgayBan.HasValue
                && (DateTime.Now - DeletingPhieuBan.NgayBan.Value).TotalHours <= 24;

            if (isWithin24h)
            {
                // Đơn hàng trong vòng 24h -> hoàn trả nguyên liệu vào kho
                success = await _db.DeletePhieuBanHangWithRestoreAsync(DeletingPhieuBan.MaPhieuBan);
            }
            else
            {
                // Đơn hàng quá 24h -> chỉ xóa, không hoàn nguyên liệu
                success = await _db.DeletePhieuBanHangAsync(DeletingPhieuBan.MaPhieuBan);
            }

            if (success)
            {
                PhieuBanHangs.Remove(DeletingPhieuBan);

                // Cập nhật lại thống kê nếu hóa đơn bị xóa thuộc ngày hôm nay
                if (DeletingPhieuBan.NgayBan?.Date == DateTime.Today)
                {
                    await LoadStatsAsync();
                }

                if (isWithin24h)
                {
                    // Cập nhật lại trạng thái tồn kho và danh sách sản phẩm
                    await RefreshStockStatusAsync();
                    FilterHangHoas();
                }
            }
            else
            {
                System.Windows.MessageBox.Show("Có lỗi xảy ra khi xóa đơn hàng!", "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }
        catch (Exception ex) {
            System.Windows.MessageBox.Show("Lỗi: " + ex.Message, "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
        finally
        {
            IsLoading = false;
            IsDeletePhieuBanDialogOpen = false;
            DeletingPhieuBan = null;
        }
    }

    /// <summary>
    /// Kiểm tra giới hạn 24 giờ và mở hộp thoại chỉnh sửa phương thức thanh toán, ghi chú của phiếu bán hàng trên màn hình Bán hàng (POS).
    /// </summary>
    private void ExecuteEditPhieuBan(object? parameter)
    {
        if (parameter is not PhieuBanHang pb) return;

        // Kiểm tra quyền sửa trong vòng 24h
        if (pb.NgayBan.HasValue && (DateTime.Now - pb.NgayBan.Value).TotalHours > 24)
        {
            System.Windows.MessageBox.Show(
                "Không thể sửa hóa đơn đã quá 24 giờ kể từ thời điểm tạo!",
                "Không được phép",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            return;
        }

        EditingPhieuBan = new PhieuBanHang
        {
            MaPhieuBan = pb.MaPhieuBan,
            PhuongThucTT = pb.PhuongThucTT,
            GhiChu = pb.GhiChu
        };
        IsEditPhieuBanDialogOpen = true;
    }

    /// <summary>
    /// Lưu thông tin phương thức thanh toán và ghi chú đã chỉnh sửa của phiếu bán hàng xuống cơ sở dữ liệu và cập nhật danh sách trên màn hình Bán hàng (POS).
    /// </summary>
    private async Task ExecuteSaveEditPhieuBanAsync(object? parameter)
    {
        if (EditingPhieuBan == null) return;
        IsLoading = true;
        try
        {
            var success = await _db.UpdatePhieuBanHangAsync(EditingPhieuBan);
            if (success)
            {
                var existingIndex = PhieuBanHangs.ToList().FindIndex(p => p.MaPhieuBan == EditingPhieuBan.MaPhieuBan);
                if (existingIndex >= 0)
                {
                    PhieuBanHangs[existingIndex].PhuongThucTT = EditingPhieuBan.PhuongThucTT;
                    PhieuBanHangs[existingIndex].GhiChu = EditingPhieuBan.GhiChu;

                    // Trigger INotifyPropertyChanged logic if needed or just re-assign
                    var temp = PhieuBanHangs[existingIndex];
                    PhieuBanHangs[existingIndex] = temp;
                }
                IsEditPhieuBanDialogOpen = false;
                EditingPhieuBan = null;
            }
            else
            {
                System.Windows.MessageBox.Show("Có lỗi xảy ra khi lưu!", "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }
        catch (Exception ex) {
             System.Windows.MessageBox.Show("Lỗi: " + ex.Message, "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
        finally
        {
            IsLoading = false;
        }
    }
    #endregion
}
