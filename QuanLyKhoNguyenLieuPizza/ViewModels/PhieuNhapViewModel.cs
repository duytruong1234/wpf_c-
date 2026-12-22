using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using QuanLyKhoNguyenLieuPizza.Models;
using QuanLyKhoNguyenLieuPizza.Services;
using QuanLyKhoNguyenLieuPizza.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

public class PhieuNhapViewModel : BaseViewModel
{
    private readonly DatabaseService _databaseService;

    #region Thuộc tính
    // Thuộc tính theo vai trò
    private bool _isNhanVienKho;
    public bool IsNhanVienKho
    {
        get => _isNhanVienKho;
        set => SetProperty(ref _isNhanVienKho, value);
    }

    public bool IsQuanLy => !IsNhanVienKho;

    private string _currentUserName = string.Empty;
    public string CurrentUserName
    {
        get => _currentUserName;
        set => SetProperty(ref _currentUserName, value);
    }

    private ObservableCollection<PhieuNhap> _phieuNhaps = new();
    public ObservableCollection<PhieuNhap> PhieuNhaps
    {
        get => _phieuNhaps;
        set
        {
            if (SetProperty(ref _phieuNhaps, value))
            {
                OnPropertyChanged(nameof(CountChoDuyet));
                OnPropertyChanged(nameof(CountDaDuyet));
            }
        }
    }

    public int CountChoDuyet => PhieuNhaps?.Count(p => p.TrangThai == 1) ?? 0;
    public int CountDaDuyet => PhieuNhaps?.Count(p => p.TrangThai == 2) ?? 0;

    private PhieuNhap? _selectedPhieuNhap;
    public PhieuNhap? SelectedPhieuNhap
    {
        get => _selectedPhieuNhap;
        set
        {
            if (SetProperty(ref _selectedPhieuNhap, value))
            {
                OnPropertyChanged(nameof(CanEditDelete));
                OnPropertyChanged(nameof(CanApprove));
                OnPropertyChanged(nameof(CanCancel));
                OnPropertyChanged(nameof(IsCancelVisible));
                OnPropertyChanged(nameof(IsEditDeleteVisible));
                OnPropertyChanged(nameof(CanDelete));
                OnPropertyChanged(nameof(IsDeleteVisible));
                OnPropertyChanged(nameof(IsLoaiPhieuEnabled));
            }
        }
    }

    private ObservableCollection<CT_PhieuNhap> _chiTietPhieuNhaps = new();
    public ObservableCollection<CT_PhieuNhap> ChiTietPhieuNhaps
    {
        get => _chiTietPhieuNhaps;
        set => SetProperty(ref _chiTietPhieuNhaps, value);
    }

    private ObservableCollection<NhaCungCap> _nhaCungCaps = new();
    public ObservableCollection<NhaCungCap> NhaCungCaps
    {
        get => _nhaCungCaps;
        set => SetProperty(ref _nhaCungCaps, value);
    }

    private ObservableCollection<NhaCungCap> _nhaCungCapsForm = new();
    public ObservableCollection<NhaCungCap> NhaCungCapsForm
    {
        get => _nhaCungCapsForm;
        set => SetProperty(ref _nhaCungCapsForm, value);
    }

    private ObservableCollection<NhanVien> _nhanViens = new();
    public ObservableCollection<NhanVien> NhanViens
    {
        get => _nhanViens;
        set => SetProperty(ref _nhanViens, value);
    }

    private ObservableCollection<NguyenLieu> _nguyenLieus = new();
    public ObservableCollection<NguyenLieu> NguyenLieus
    {
        get => _nguyenLieus;
        set => SetProperty(ref _nguyenLieus, value);
    }

    private ObservableCollection<DonViTinh> _donViTinhs = new();
    public ObservableCollection<DonViTinh> DonViTinhs
    {
        get => _donViTinhs;
        set => SetProperty(ref _donViTinhs, value);
    }

    // Thuộc tính lọc
    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value) && !IsBatchUpdating)
            {
                // Debounce: chờ 300ms sau lần gõ cuối mới gọi DB
                // "pizza" = 1 DB call thay vì 5 ("p","pi","piz","pizz","pizza")
                _ = DebounceAsync(LoadPhieuNhapsAsync);
            }
        }
    }

    private NhanVien? _selectedNhanVienFilter;
    public NhanVien? SelectedNhanVienFilter
    {
        get => _selectedNhanVienFilter;
        set
        {
            if (SetProperty(ref _selectedNhanVienFilter, value) && !IsBatchUpdating)
            {
                _ = LoadPhieuNhapsAsync();
            }
        }
    }

    private NhaCungCap? _selectedNhaCungCapFilter;
    public NhaCungCap? SelectedNhaCungCapFilter
    {
        get => _selectedNhaCungCapFilter;
        set
        {
            if (SetProperty(ref _selectedNhaCungCapFilter, value) && !IsBatchUpdating)
            {
                _ = LoadPhieuNhapsAsync();
            }
        }
    }

    private DateTime? _tuNgay;
    public DateTime? TuNgay
    {
        get => _tuNgay;
        set
        {
            if (SetProperty(ref _tuNgay, value) && !IsBatchUpdating)
            {
                _ = LoadPhieuNhapsAsync();
            }
        }
    }

    private DateTime? _denNgay;
    public DateTime? DenNgay
    {
        get => _denNgay;
        set
        {
            if (SetProperty(ref _denNgay, value) && !IsBatchUpdating)
            {
                _ = LoadPhieuNhapsAsync();
            }
        }
    }

    private string _selectedThoiGian = string.Empty;
    public string SelectedThoiGian
    {
        get => _selectedThoiGian;
        set
        {
            if (SetProperty(ref _selectedThoiGian, value))
            {
                ApplyTimeFilter(value);
            }
        }
    }

    // Lọc trạng thái
    public ObservableCollection<string> TrangThaiOptions { get; } = new ObservableCollection<string>
    {
        "Tất cả", "Chờ duyệt", "Đã duyệt", "Đã hủy"
    };

    private string _selectedTrangThaiFilter = "Tất cả";
    public string SelectedTrangThaiFilter
    {
        get => _selectedTrangThaiFilter;
        set
        {
            if (SetProperty(ref _selectedTrangThaiFilter, value) && !IsBatchUpdating)
            {
                IsBatchUpdating = true;
                if (value == "Tất cả")
                {
                    FilterChoDuyet = true;
                    FilterDaDuyet = true;
                    FilterDaHuy = true;
                }
                else if (value == "Chờ duyệt")
                {
                    FilterChoDuyet = true;
                    FilterDaDuyet = false;
                    FilterDaHuy = false;
                }
                else if (value == "Đã duyệt")
                {
                    FilterChoDuyet = false;
                    FilterDaDuyet = true;
                    FilterDaHuy = false;
                }
                else if (value == "Đã hủy")
                {
                    FilterChoDuyet = false;
                    FilterDaDuyet = false;
                    FilterDaHuy = true;
                }
                IsBatchUpdating = false;
                _ = LoadPhieuNhapsAsync();
            }
        }
    }

    private bool _filterChoDuyet = true;
    public bool FilterChoDuyet
    {
        get => _filterChoDuyet;
        set
        {
            if (SetProperty(ref _filterChoDuyet, value) && !IsBatchUpdating)
            {
                _ = LoadPhieuNhapsAsync();
            }
        }
    }

    private bool _filterDaDuyet = true;
    public bool FilterDaDuyet
    {
        get => _filterDaDuyet;
        set
        {
            if (SetProperty(ref _filterDaDuyet, value) && !IsBatchUpdating)
            {
                _ = LoadPhieuNhapsAsync();
            }
        }
    }

    private bool _filterDaHuy = true;
    public bool FilterDaHuy
    {
        get => _filterDaHuy;
        set
        {
            if (SetProperty(ref _filterDaHuy, value) && !IsBatchUpdating)
            {
                _ = LoadPhieuNhapsAsync();
            }
        }
    }

    // Lọc loại phiếu
    public ObservableCollection<string> FilterLoaiPhieuOptions { get; } = new ObservableCollection<string>
    {
        "Tất cả", "Nhập mua hàng", "Nhập hoàn trả từ bếp", "Nhập điều chỉnh kiểm kê"
    };

    private string _selectedFilterLoaiPhieu = "Tất cả";
    public string SelectedFilterLoaiPhieu
    {
        get => _selectedFilterLoaiPhieu;
        set
        {
            if (SetProperty(ref _selectedFilterLoaiPhieu, value) && !IsBatchUpdating)
            {
                _ = LoadPhieuNhapsAsync();
            }
        }
    }

    private decimal _tongTien;
    public decimal TongTien
    {
        get => _tongTien;
        set => SetProperty(ref _tongTien, value);
    }

    private int _soPhieuChoDuyet;
    public int SoPhieuChoDuyet
    {
        get => _soPhieuChoDuyet;
        set => SetProperty(ref _soPhieuChoDuyet, value);
    }

    private int _soPhieuDaDuyet;
    public int SoPhieuDaDuyet
    {
        get => _soPhieuDaDuyet;
        set => SetProperty(ref _soPhieuDaDuyet, value);
    }

    private int _soPhieuDaHuy;
    public int SoPhieuDaHuy
    {
        get => _soPhieuDaHuy;
        set => SetProperty(ref _soPhieuDaHuy, value);
    }

    // Thuộc tính hộp thoại
    private bool _isDialogOpen;
    public bool IsDialogOpen
    {
        get => _isDialogOpen;
        set
        {
            if (SetProperty(ref _isDialogOpen, value))
            {
                OnPropertyChanged(nameof(AnyDialogOpen));
            }
        }
    }

    private bool _isDetailDialogOpen;
    public bool IsDetailDialogOpen
    {
        get => _isDetailDialogOpen;
        set
        {
            if (SetProperty(ref _isDetailDialogOpen, value))
            {
                OnPropertyChanged(nameof(AnyDialogOpen));
            }
        }
    }

    public override bool AnyDialogOpen => IsDialogOpen || IsDetailDialogOpen;

    private bool _isCreateMode;
    public bool IsCreateMode
    {
        get => _isCreateMode;
        set
        {
            if (SetProperty(ref _isCreateMode, value))
            {
                OnPropertyChanged(nameof(IsLoaiPhieuEnabled));
            }
        }
    }

    private string _formLoaiPhieu = "Nhập mua hàng";
    public string FormLoaiPhieu
    {
        get => _formLoaiPhieu;
        set => SetProperty(ref _formLoaiPhieu, value);
    }

    public ObservableCollection<string> LoaiPhieuOptions { get; } = new()
    {
        "Nhập mua hàng", "Nhập hoàn trả từ bếp", "Nhập điều chỉnh kiểm kê"
    };

    public bool IsLoaiPhieuEnabled => IsCreateMode || (SelectedPhieuNhap != null && SelectedPhieuNhap.KiemKeID == null);

    // Thuộc tính form tạo/sửa
    private NhaCungCap? _selectedNhaCungCapForm;
    public NhaCungCap? SelectedNhaCungCapForm
    {
        get => _selectedNhaCungCapForm;
        set
        {
            if (SetProperty(ref _selectedNhaCungCapForm, value))
            {
                _ = LoadNguyenLieusByNhaCungCapAsync();
            }
        }
    }

    private ObservableCollection<CT_PhieuNhap> _chiTietForm = new();
    public ObservableCollection<CT_PhieuNhap> ChiTietForm
    {
        get => _chiTietForm;
        set => SetProperty(ref _chiTietForm, value);
    }

    private decimal _tongTienForm;
    public decimal TongTienForm
    {
        get => _tongTienForm;
        set => SetProperty(ref _tongTienForm, value);
    }

    private ObservableCollection<NguyenLieu> _nguyenLieusOfNCC = new();
    public ObservableCollection<NguyenLieu> NguyenLieusOfNCC
    {
        get => _nguyenLieusOfNCC;
        set => SetProperty(ref _nguyenLieusOfNCC, value);
    }

    private bool _isLoading;
    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    // Chỉ sửa phiếu Chờ duyệt và trong vòng 48h (yêu cầu nhân viên kho)
    public bool CanEditDelete => SelectedPhieuNhap != null &&
                                  SelectedPhieuNhap.TrangThai == 1 &&
                                  (DateTime.Now - SelectedPhieuNhap.NgayNhap).TotalHours <= 48;

    // Quản lý mới được duyệt phiếu Chờ duyệt
    public bool CanApprove => SelectedPhieuNhap != null && SelectedPhieuNhap.TrangThai == 1 && IsQuanLy;

    // Quyền Hủy phiếu: Quản lý hoặc (Người tạo trong vòng 24h)
    public bool CanCancel => CanApprove || CanEditDelete;

    // Hiển thị nút Hủy
    public bool IsCancelVisible => CanCancel;

    // Hiển thị Sửa (chỉ phiếu Chờ duyệt trong 24h)
    public bool IsEditDeleteVisible => CanEditDelete;

    // Xóa phiếu: chỉ cho phép xóa phiếu đã hủy
    public bool CanDelete => SelectedPhieuNhap != null && SelectedPhieuNhap.TrangThai == 3;

    // Hiển thị nút Xóa
    public bool IsDeleteVisible => CanDelete;

    public List<string> ThoiGianOptions { get; } = new()
    {
        "Hom nay",
        "Hom qua",
        "Tuan nay",
        "Thang nay",
        "Tat ca"
    };
    #endregion

    #region Lệnh
    public ICommand LoadDataCommand { get; }
    public ICommand CreatePhieuNhapCommand { get; }
    public ICommand ViewDetailCommand { get; }
    public ICommand EditPhieuNhapCommand { get; }
    public ICommand DeletePhieuNhapCommand { get; }
    public ICommand ApprovePhieuNhapCommand { get; }
    public ICommand CancelPhieuNhapCommand { get; }
    public ICommand SavePhieuNhapCommand { get; }
    public ICommand CancelDialogCommand { get; }
    public ICommand CloseDetailDialogCommand { get; }
    public ICommand AddNguyenLieuCommand { get; }
    public ICommand RemoveChiTietCommand { get; }
    public ICommand ClearFilterCommand { get; }
    public ICommand PrintPhieuNhapCommand { get; }
    public ICommand IncreaseQuantityCommand { get; }
    public ICommand DecreaseQuantityCommand { get; }
    #endregion

    public PhieuNhapViewModel()
    {
        _databaseService = App.Services.GetRequiredService<DatabaseService>();

        // Phát hiện người dùng hiện tại là nhân viên kho (theo tên chức vụ, không dùng ID vì tự động tăng)
        var currentUser = CurrentUserSession.Instance.CurrentUser;
        var chucVuTen = (currentUser?.NhanVien?.ChucVu?.TenChucVu?.Trim() ?? "").ToLower();
        bool isQuanLy = chucVuTen.Contains("quản lý") || chucVuTen.Contains("quan ly");
        IsNhanVienKho = !isQuanLy && chucVuTen.Contains("kho");
        CurrentUserName = currentUser?.NhanVien?.HoTen ?? "Nhân viên";

        // Dùng AsyncRelayCommand cho các lệnh async — an toàn hơn async void
        LoadDataCommand = new AsyncRelayCommand(async _ => await LoadDataAsync());
        CreatePhieuNhapCommand = new RelayCommand(_ => OpenCreateDialog());
        ViewDetailCommand = new AsyncRelayCommand(async p => await ViewDetailAsync(p));
        EditPhieuNhapCommand = new AsyncRelayCommand(async p => await EditPhieuNhapAsync(p));
        DeletePhieuNhapCommand = new AsyncRelayCommand(async p => await DeletePhieuNhapAsync(p));
        ApprovePhieuNhapCommand = new AsyncRelayCommand(async _ => await ApprovePhieuNhapAsync());
        CancelPhieuNhapCommand = new AsyncRelayCommand(async _ => await CancelPhieuNhapAsync());
        SavePhieuNhapCommand = new AsyncRelayCommand(async _ => await SavePhieuNhapAsync());
        CancelDialogCommand = new RelayCommand(_ => CloseDialog());
        CloseDetailDialogCommand = new RelayCommand(_ => IsDetailDialogOpen = false);
        AddNguyenLieuCommand = new AsyncRelayCommand(async p => await AddNguyenLieuToFormAsync(p));
        RemoveChiTietCommand = new RelayCommand(p => RemoveChiTietFromForm(p));
        ClearFilterCommand = new RelayCommand(_ => ClearFilter());
        PrintPhieuNhapCommand = new AsyncRelayCommand(async p => await PrintPhieuNhapAsync(p));
        IncreaseQuantityCommand = new RelayCommand(p => IncreaseQuantity(p));
        DecreaseQuantityCommand = new RelayCommand(p => DecreaseQuantity(p));

        // SafeInitializeAsync thay vì fire-and-forget
        SafeInitializeAsync(LoadDataAsync);
    }

    /// <summary>
    /// Tăng số lượng nhập lên 1 đơn vị cho dòng chi tiết trong form lập phiếu nhập và tính lại tổng tiền.
    /// </summary>
    private void IncreaseQuantity(object? parameter)
    {
        if (parameter is CT_PhieuNhap chiTiet)
        {
            chiTiet.SoLuong++;
            CalculateTongTienForm();
        }
    }

    /// <summary>
    /// Giảm số lượng nhập đi 1 đơn vị (tối thiểu 1) cho dòng chi tiết trong form lập phiếu nhập và tính lại tổng tiền.
    /// </summary>
    private void DecreaseQuantity(object? parameter)
    {
        if (parameter is CT_PhieuNhap chiTiet && chiTiet.SoLuong > 1)
        {
            chiTiet.SoLuong--;
            CalculateTongTienForm();
        }
    }

    /// <summary>
    /// Tra cứu đối tượng đơn vị tính theo mã đơn vị từ danh mục đã tải hoặc trả về giá trị dự phòng nếu có.
    /// </summary>
    private DonViTinh? ResolveDonViTinh(int? donViId, DonViTinh? fallback = null)
    {
        if (fallback != null)
            return fallback;

        if (!donViId.HasValue)
            return null;

        return DonViTinhs.FirstOrDefault(d => d.DonViID == donViId.Value);
    }

    /// <summary>
    /// Chuẩn hóa HeSo để dùng nhất quán: 1 đơn vị = HeSo × đơn vị chuẩn (kg/l).
    /// DB lưu g=1000 (1000g=1kg), nhưng cần chuyển thành 0.001 (1g=0.001kg).
    /// Các đơn vị đóng gói (Bao=25 → 1 Bao=25kg) giữ nguyên.
    /// </summary>
    private static decimal NormalizeHeSoForPricing(decimal dbHeSo, string? tenDonVi)
    {
        if (string.IsNullOrWhiteSpace(tenDonVi))
            return dbHeSo <= 0 ? 1m : dbHeSo;

        var normalized = tenDonVi.Trim().ToLowerInvariant();
        return normalized switch
        {
            "g" => 0.001m,
            "kg" => 1m,
            "ml" => 0.001m,
            "l" or "lit" => 1m,
            _ => dbHeSo <= 0 ? 1m : dbHeSo
        };
    }

    /// <summary>
    /// Xây dựng danh sách tùy chọn đơn vị nhập đã chuẩn hóa hệ số quy đổi cho một nguyên liệu trong form Phiếu nhập.
    /// </summary>
    private ObservableCollection<QuyDoiDonVi> BuildDonViNhapOptions(
        NguyenLieu nguyenLieu,
        IEnumerable<QuyDoiDonVi> quyDois,
        int? selectedDonViId = null,
        decimal? selectedHeSo = null,
        DonViTinh? selectedDonViTinh = null)
    {
        var options = new List<QuyDoiDonVi>();

        void AddOption(int? donViId, decimal heSo, DonViTinh? donViTinh, bool laDonViChuan)
        {
            if (!donViId.HasValue || options.Any(o => o.DonViID == donViId.Value))
                return;

            var resolvedDonVi = ResolveDonViTinh(donViId, donViTinh);
            var normalizedHeSo = NormalizeHeSoForPricing(heSo, resolvedDonVi?.TenDonVi);

            options.Add(new QuyDoiDonVi
            {
                NguyenLieuID = nguyenLieu.NguyenLieuID,
                DonViID = donViId,
                HeSo = normalizedHeSo,
                LaDonViChuan = laDonViChuan,
                DonViTinh = resolvedDonVi
            });
        }

        // Them tu QuyDoiDonVi TRUOC (co HeSo thuc tu DB)
        foreach (var quyDoi in quyDois)
        {
            AddOption(quyDoi.DonViID, quyDoi.HeSo, quyDoi.DonViTinh, quyDoi.LaDonViChuan);
        }

        // Fallback: neu don vi ton kho chua co trong danh sach, them vao voi HeSo=1
        var stockDonViId = nguyenLieu.DonViID ?? selectedDonViId;
        if (stockDonViId.HasValue && !options.Any(o => o.DonViID == stockDonViId.Value))
        {
            AddOption(
                stockDonViId,
                1m,
                nguyenLieu.DonViTinh ?? selectedDonViTinh,
                true);
        }

        if (selectedDonViId.HasValue && !options.Any(o => o.DonViID == selectedDonViId.Value))
        {
            AddOption(selectedDonViId, selectedHeSo ?? 1m, selectedDonViTinh, false);
        }

        return new ObservableCollection<QuyDoiDonVi>(
            options
                .OrderByDescending(o => o.LaDonViChuan)
                .ThenBy(o => o.DonViTinh?.TenDonVi ?? string.Empty));
    }

    /// <summary>
    /// Đăng ký lắng nghe sự kiện thay đổi thuộc tính của một dòng chi tiết để tự động cập nhật tổng tiền phiếu nhập.
    /// </summary>
    private void RegisterChiTietFormItem(CT_PhieuNhap chiTiet)
    {
        chiTiet.PropertyChanged -= OnChiTietFormItemPropertyChanged;
        chiTiet.PropertyChanged += OnChiTietFormItemPropertyChanged;
    }

    /// <summary>
    /// Hủy đăng ký lắng nghe sự kiện thay đổi thuộc tính của một dòng chi tiết phiếu nhập nhằm tránh rò rỉ bộ nhớ.
    /// </summary>
    private void UnregisterChiTietFormItem(CT_PhieuNhap chiTiet)
    {
        chiTiet.PropertyChanged -= OnChiTietFormItemPropertyChanged;
    }

    /// <summary>
    /// Tính lại tổng tiền form phiếu nhập mỗi khi số lượng, đơn giá, hệ số, thành tiền hoặc đơn vị nhập của dòng chi tiết thay đổi.
    /// </summary>
    private void OnChiTietFormItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CT_PhieuNhap.ThanhTien) ||
            e.PropertyName == nameof(CT_PhieuNhap.SoLuong) ||
            e.PropertyName == nameof(CT_PhieuNhap.DonGia) ||
            e.PropertyName == nameof(CT_PhieuNhap.HeSo) ||
            e.PropertyName == nameof(CT_PhieuNhap.SelectedDonViNhap))
        {
            CalculateTongTienForm();
        }
    }

    /// <summary>
    /// Khởi tạo danh sách đơn vị nhập, chọn đơn vị mặc định và đăng ký theo dõi sự kiện cho một dòng chi tiết phiếu nhập.
    /// </summary>
    private async Task InitializeChiTietFormItemAsync(CT_PhieuNhap chiTiet, NguyenLieu? sourceNguyenLieu = null)
    {
        if (!chiTiet.NguyenLieuID.HasValue)
            return;

        sourceNguyenLieu ??= chiTiet.NguyenLieu ?? new NguyenLieu { NguyenLieuID = chiTiet.NguyenLieuID.Value };
        sourceNguyenLieu.DonViID ??= chiTiet.DonViID;
        sourceNguyenLieu.DonViTinh ??= chiTiet.DonViTinh ?? ResolveDonViTinh(chiTiet.DonViID);

        var quyDois = await _databaseService.GetQuyDoiDonVisAsync(chiTiet.NguyenLieuID.Value);
        chiTiet.DonViNhapOptions = BuildDonViNhapOptions(
            sourceNguyenLieu,
            quyDois,
            chiTiet.DonViID,
            chiTiet.HeSo,
            chiTiet.DonViTinh);

        chiTiet.SelectedDonViNhap =
            chiTiet.DonViNhapOptions.FirstOrDefault(o => o.DonViID == chiTiet.DonViID && o.HeSo == chiTiet.HeSo) ??
            chiTiet.DonViNhapOptions.FirstOrDefault(o => o.DonViID == chiTiet.DonViID) ??
            chiTiet.DonViNhapOptions.FirstOrDefault(o => o.LaDonViChuan) ??
            chiTiet.DonViNhapOptions.FirstOrDefault();

        RegisterChiTietFormItem(chiTiet);
    }

    /// <summary>
    /// Khởi tạo đồng loạt tùy chọn đơn vị và sự kiện theo dõi cho toàn bộ danh sách chi tiết khi sửa phiếu nhập.
    /// </summary>
    private async Task PrepareChiTietFormAsync(IEnumerable<CT_PhieuNhap> chiTiets)
    {
        foreach (var chiTiet in chiTiets)
        {
            await InitializeChiTietFormItemAsync(chiTiet);
        }
    }

    #region Phương thức
    /// <summary>
    /// Tải dữ liệu danh mục nhà cung cấp, nhân viên, đơn vị tính và danh sách phiếu nhập cho màn hình Quản lý phiếu nhập.
    /// </summary>
    private async Task LoadDataAsync()
    {
        IsLoading = true;
        try
        {
            var nhaCungCaps = await _databaseService.GetNhaCungCapsAsync();
            NhaCungCapsForm = new ObservableCollection<NhaCungCap>(nhaCungCaps);

            var allNhaCungCaps = new List<NhaCungCap>
            {
                new NhaCungCap { NhaCungCapID = 0, TenNCC = "Tất cả" }
            };
            allNhaCungCaps.AddRange(nhaCungCaps);
            NhaCungCaps = new ObservableCollection<NhaCungCap>(allNhaCungCaps);

            var nhanViens = await _databaseService.GetNhanViensAsync();
            NhanViens = new ObservableCollection<NhanVien>(nhanViens);

            var donViTinhs = await _databaseService.GetDonViTinhsAsync();
            DonViTinhs = new ObservableCollection<DonViTinh>(donViTinhs);

            await LoadPhieuNhapsAsync();
        }
        catch { }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Tải và lọc danh sách phiếu nhập theo từ khóa, nhân viên, nhà cung cấp, khoảng thời gian, trạng thái, loại phiếu và quyền người dùng.
    /// </summary>
    private async Task LoadPhieuNhapsAsync()
    {
        try
        {
            var trangThaiFilter = new List<byte>();
            if (FilterChoDuyet) trangThaiFilter.Add(1);
            if (FilterDaDuyet) trangThaiFilter.Add(2);
            if (FilterDaHuy) trangThaiFilter.Add(3);

            var phieuNhaps = await _databaseService.GetPhieuNhapsAsync(
                string.IsNullOrWhiteSpace(SearchText) ? null : SearchText,
                SelectedNhanVienFilter?.NhanVienID,
                SelectedNhaCungCapFilter?.NhaCungCapID,
                TuNgay,
                DenNgay,
                trangThaiFilter.Any() ? trangThaiFilter : null);

            // Nhân viên chỉ thấy phiếu của mình, quản lý thấy tất cả
            if (IsNhanVienKho)
            {
                var currentUser = CurrentUserSession.Instance.CurrentUser;
                if (currentUser != null && currentUser.NhanVienID.HasValue)
                {
                    phieuNhaps = phieuNhaps.Where(p => p.NhanVienNhapID == currentUser.NhanVienID.Value).ToList();
                }
            }

            PhieuNhaps = new ObservableCollection<PhieuNhap>(phieuNhaps);

            // Filter theo loại phiếu (client-side)
            if (!string.IsNullOrEmpty(SelectedFilterLoaiPhieu) && SelectedFilterLoaiPhieu != "Tất cả")
            {
                phieuNhaps = phieuNhaps.Where(p => p.LoaiPhieu == SelectedFilterLoaiPhieu).ToList();
                PhieuNhaps = new ObservableCollection<PhieuNhap>(phieuNhaps);
            }

            // Đếm số phiếu theo trạng thái
            SoPhieuChoDuyet = phieuNhaps.Count(p => p.TrangThai == 1);
            SoPhieuDaDuyet = phieuNhaps.Count(p => p.TrangThai == 2);
            SoPhieuDaHuy = phieuNhaps.Count(p => p.TrangThai == 3);

            // 3.1.5: Chỉ tính tổng tiền của phiếu đã duyệt
            TongTien = phieuNhaps.Where(p => p.TrangThai == 2).Sum(p => p.TongTien);
        }
        catch { }
    }

    /// <summary>
    /// Thiết lập khoảng ngày lọc Từ ngày và Đến ngày tương ứng với mốc thời gian nhanh được chọn trên màn hình Phiếu nhập.
    /// </summary>
    private void ApplyTimeFilter(string thoiGian)
    {
        var today = DateTime.Today;
        switch (thoiGian)
        {
            case "Hom nay":
                TuNgay = today;
                DenNgay = today;
                break;
            case "Hom qua":
                TuNgay = today.AddDays(-1);
                DenNgay = today.AddDays(-1);
                break;
            case "Tuan nay":
                var startOfWeek = today.AddDays(-(int)today.DayOfWeek + 1);
                TuNgay = startOfWeek;
                DenNgay = today;
                break;
            case "Thang nay":
                TuNgay = new DateTime(today.Year, today.Month, 1);
                DenNgay = today;
                break;
            case "Tat ca":
                TuNgay = null;
                DenNgay = null;
                break;
        }
    }

    /// <summary>
    /// Xóa toàn bộ tiêu chí lọc trên màn hình Quản lý phiếu nhập và tải lại danh sách phiếu nhập một lần duy nhất.
    /// </summary>
    private void ClearFilter()
    {
        // Batch guard: thay đổi 7 property mà chỉ reload DB 1 lần cuối
        // Trước đây: 8 DB calls (mỗi setter gọi LoadPhieuNhapsAsync)
        // Bây giờ: 1 DB call duy nhất
        IsBatchUpdating = true;
        try
        {
            SearchText = string.Empty;
            SelectedNhanVienFilter = null;
            SelectedNhaCungCapFilter = null;
            SelectedThoiGian = string.Empty;
            TuNgay = null;
            DenNgay = null;
            SelectedTrangThaiFilter = "Tất cả";
            SelectedFilterLoaiPhieu = "Tất cả";
            FilterChoDuyet = true;
            FilterDaDuyet = true;
            FilterDaHuy = true;
        }
        finally
        {
            IsBatchUpdating = false;
        }

        // Gọi reload 1 lần duy nhất
        _ = LoadPhieuNhapsAsync();
    }

    /// <summary>
    /// Khởi tạo trạng thái mặc định và mở hộp thoại tạo mới phiếu nhập kho.
    /// </summary>
    private void OpenCreateDialog()
    {
        IsCreateMode = true;
        FormLoaiPhieu = "Nhập mua hàng";
        foreach (var chiTiet in ChiTietForm)
        {
            UnregisterChiTietFormItem(chiTiet);
        }
        ChiTietForm = new ObservableCollection<CT_PhieuNhap>();
        TongTienForm = 0;
        NguyenLieusOfNCC = new ObservableCollection<NguyenLieu>();
        // Auto-select first real supplier so the screen isn't empty
        SelectedNhaCungCapForm = NhaCungCapsForm.FirstOrDefault();
        IsDialogOpen = true;
    }

    /// <summary>
    /// Tải danh sách nguyên liệu kèm giá nhập tương ứng với nhà cung cấp đang chọn trên form tạo hoặc sửa phiếu nhập.
    /// </summary>
    private async Task LoadNguyenLieusByNhaCungCapAsync()
    {
        if (SelectedNhaCungCapForm == null)
        {
            NguyenLieusOfNCC = new ObservableCollection<NguyenLieu>();
            return;
        }

        try
        {
            List<NguyenLieu> nguyenLieus;
            if (SelectedNhaCungCapForm.NhaCungCapID == 0)
            {
                // "Tất cả" selected - load all NguyenLieu with prices
                nguyenLieus = await _databaseService.GetAllNguyenLieusWithPriceAsync();
            }
            else
            {
                nguyenLieus = await _databaseService.GetNguyenLieusByNhaCungCapAsync(SelectedNhaCungCapForm.NhaCungCapID);
            }
            NguyenLieusOfNCC = new ObservableCollection<NguyenLieu>(nguyenLieus);
        }
        catch { }
    }

    /// <summary>
    /// Thêm một nguyên liệu chưa có vào bảng chi tiết form phiếu nhập kèm giá nhập mặc định và hạn sử dụng gợi ý.
    /// </summary>
    private async Task AddNguyenLieuToFormAsync(object? parameter)
    {
        if (parameter is not NguyenLieu nguyenLieu)
            return;

        if (ChiTietForm.Any(ct => ct.NguyenLieuID == nguyenLieu.NguyenLieuID))
            return;

        var supplierLink = nguyenLieu.NguyenLieuNhaCungCaps?.FirstOrDefault();
        var giaNhap = supplierLink?.GiaNhap ?? 0;

        var chiTiet = new CT_PhieuNhap
        {
            NguyenLieuID = nguyenLieu.NguyenLieuID,
            NguyenLieu = nguyenLieu,
            SoLuong = 1,
            DonViID = nguyenLieu.DonViID,
            DonViTinh = nguyenLieu.DonViTinh ?? ResolveDonViTinh(nguyenLieu.DonViID),
            HeSo = 1m,
            DonGia = giaNhap,
            ThanhTien = giaNhap,
            HSD = DateTime.Today.AddMonths(6)
        };

        await InitializeChiTietFormItemAsync(chiTiet, nguyenLieu);
        ChiTietForm.Add(chiTiet);
        CalculateTongTienForm();
    }

    /// <summary>
    /// Xóa một dòng chi tiết khỏi form phiếu nhập và cập nhật lại tổng thành tiền.
    /// </summary>
    private void RemoveChiTietFromForm(object? parameter)
    {
        if (parameter is CT_PhieuNhap chiTiet)
        {
            UnregisterChiTietFormItem(chiTiet);
            ChiTietForm.Remove(chiTiet);
            CalculateTongTienForm();
        }
    }

    /// <summary>
    /// Tính lại thành tiền của một dòng chi tiết phiếu nhập và cập nhật tổng tiền toàn phiếu.
    /// </summary>
    public void UpdateChiTietThanhTien(CT_PhieuNhap chiTiet)
    {
        chiTiet.ThanhTien = chiTiet.SoLuong * chiTiet.DonGia;
        CalculateTongTienForm();
    }

    /// <summary>
    /// Tính tổng thành tiền của tất cả các dòng nguyên liệu hiện có trong form phiếu nhập.
    /// </summary>
    private void CalculateTongTienForm()
    {
        TongTienForm = ChiTietForm.Sum(ct => ct.ThanhTien ?? 0);
    }

    /// <summary>
    /// Tải thông tin chi tiết của phiếu nhập được chọn và mở hộp thoại xem chi tiết phiếu nhập.
    /// </summary>
    private async Task ViewDetailAsync(object? parameter)
    {
        int phieuNhapId = 0;

        if (parameter is PhieuNhap phieuNhap)
        {
            phieuNhapId = phieuNhap.PhieuNhapID;
        }
        else if (parameter is int id)
        {
            phieuNhapId = id;
        }

        if (phieuNhapId == 0) return;

        try
        {
            SelectedPhieuNhap = await _databaseService.GetPhieuNhapByIdAsync(phieuNhapId);
            var chiTiets = await _databaseService.GetChiTietPhieuNhapAsync(phieuNhapId);
            ChiTietPhieuNhaps = new ObservableCollection<CT_PhieuNhap>(chiTiets);
            OnPropertyChanged(nameof(CanApprove));
            OnPropertyChanged(nameof(CanEditDelete));
            IsDetailDialogOpen = true;
        }
        catch { }
    }

    /// <summary>
    /// Nạp lại thông tin và chi tiết của phiếu nhập đang chọn vào form để người dùng chỉnh sửa.
    /// </summary>
    private async Task EditPhieuNhapAsync(object? parameter)
    {
        if (SelectedPhieuNhap == null || !CanEditDelete) return;

        IsCreateMode = false;
        FormLoaiPhieu = SelectedPhieuNhap.LoaiPhieu ?? "Nhập mua hàng";

        // Tải dữ liệu để chỉnh sửa
        SelectedNhaCungCapForm = NhaCungCaps.FirstOrDefault(n => n.NhaCungCapID == SelectedPhieuNhap.NhaCungCapID);

        await LoadNguyenLieusByNhaCungCapAsync();

        foreach (var chiTiet in ChiTietForm)
        {
            UnregisterChiTietFormItem(chiTiet);
        }

        var chiTiets = await _databaseService.GetChiTietPhieuNhapAsync(SelectedPhieuNhap.PhieuNhapID);
        await PrepareChiTietFormAsync(chiTiets);
        ChiTietForm = new ObservableCollection<CT_PhieuNhap>(chiTiets);

        CalculateTongTienForm();
        IsDetailDialogOpen = false;
        IsDialogOpen = true;
    }

    /// <summary>
    /// Xác nhận và xóa vĩnh viễn phiếu nhập đã hủy khỏi cơ sở dữ liệu.
    /// </summary>
    private async Task DeletePhieuNhapAsync(object? parameter)
    {
        if (SelectedPhieuNhap == null || !CanDelete) return;

        var confirmed = await ShowDeleteConfirmation(
            SelectedPhieuNhap.MaPhieuNhap ?? "",
            "Xóa phiếu nhập",
            $"Bạn có chắc chắn muốn xóa phiếu nhập \"{SelectedPhieuNhap.MaPhieuNhap}\"?\nHành động này không thể hoàn tác.");
        if (!confirmed) return;

        try
        {
            var result = await _databaseService.DeletePhieuNhapAsync(SelectedPhieuNhap.PhieuNhapID);
            if (result)
            {
                await LoadPhieuNhapsAsync();
                IsDetailDialogOpen = false;
                SelectedPhieuNhap = null;
            }
            else
            {
                System.Windows.MessageBox.Show("Không thể xóa phiếu nhập.", "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Lỗi khi xóa phiếu nhập: {ex.Message}", "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Yêu cầu chữ ký số của quản lý và duyệt phiếu nhập đang chờ duyệt để cộng tồn kho.
    /// </summary>
    private async Task ApprovePhieuNhapAsync()
    {
        if (SelectedPhieuNhap == null || !CanApprove) return;

        try
        {
            var currentUser = CurrentUserSession.Instance.CurrentUser;
            if (currentUser?.NhanVienID == null)
            {
                return;
            }

            // Mở popup chữ ký số để quản lý ký duyệt
            var nguoiDuyet = currentUser.NhanVien?.HoTen ?? "Quản lý";
            var maPhieu = SelectedPhieuNhap.MaPhieuNhap ?? $"PN-{SelectedPhieuNhap.PhieuNhapID}";

            string? signatureBase64 = null;

            // Chạy popup trên UI thread
            var signaturePopup = new Views.SignaturePopup(maPhieu, nguoiDuyet);
            signaturePopup.Owner = System.Windows.Application.Current.MainWindow;

            if (signaturePopup.ShowDialog() == true)
            {
                signatureBase64 = signaturePopup.SignatureBase64;
            }
            else
            {
                return;
            }

            if (string.IsNullOrEmpty(signatureBase64))
            {
                return;
            }

            var result = await _databaseService.ApprovePhieuNhapAsync(
                SelectedPhieuNhap.PhieuNhapID,
                currentUser.NhanVienID.Value,
                signatureBase64);

            if (result)
            {
                await LoadPhieuNhapsAsync();
                IsDetailDialogOpen = false;
                SelectedPhieuNhap = null;
            }
            else
            {
                // Phiếu có thể đã được duyệt từ lần thử trước — reload lại danh sách
                var debugId = SelectedPhieuNhap?.PhieuNhapID;
                var debugTrangThai = SelectedPhieuNhap?.TrangThai;
                var debugMa = SelectedPhieuNhap?.MaPhieuNhap;

                await LoadPhieuNhapsAsync();
                IsDetailDialogOpen = false;
                SelectedPhieuNhap = null;
                System.Windows.MessageBox.Show(
                    $"Không thể duyệt phiếu.\n\nDebug info:\n- MaPhieu: {debugMa}\n- PhieuNhapID: {debugId}\n- TrangThai trong ViewModel: {debugTrangThai}\n\nVui lòng kiểm tra trong DB: SELECT TrangThai FROM PhieuNhap WHERE PhieuNhapID = {debugId}",
                    "Lỗi duyệt phiếu", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            }
        }
        catch (Exception ex) {
            System.Windows.MessageBox.Show($"Lỗi khi duyệt phiếu: {ex.Message}", "Lỗi duyệt phiếu",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Yêu cầu nhập lý do hủy cùng chữ ký xác nhận và cập nhật trạng thái phiếu nhập sang Đã hủy.
    /// </summary>
    private async Task CancelPhieuNhapAsync()
    {
        if (SelectedPhieuNhap == null || SelectedPhieuNhap.TrangThai != 1) return;

        try
        {
            var currentUser = CurrentUserSession.Instance.CurrentUser;
            if (currentUser?.NhanVienID == null) return;

            // 3.1.4: Yêu cầu nhập lý do hủy
            var inputDialog = new System.Windows.Window
            {
                Title = "Lý do hủy phiếu",
                Width = 420, Height = 200,
                WindowStartupLocation = System.Windows.WindowStartupLocation.CenterScreen,
                ResizeMode = System.Windows.ResizeMode.NoResize
            };
            var sp = new System.Windows.Controls.StackPanel { Margin = new System.Windows.Thickness(20) };
            sp.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "Vui lòng nhập lý do hủy phiếu:",
                FontSize = 14, Margin = new System.Windows.Thickness(0, 0, 0, 10)
            });
            var tbInput = new System.Windows.Controls.TextBox
            {
                FontSize = 13, Padding = new System.Windows.Thickness(8, 6, 8, 6),
                AcceptsReturn = false
            };
            sp.Children.Add(tbInput);
            var btnPanel = new System.Windows.Controls.StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                Margin = new System.Windows.Thickness(0, 16, 0, 0)
            };
            var btnOk = new System.Windows.Controls.Button
            {
                Content = "Xác nhận hủy", Width = 120, Height = 32,
                Margin = new System.Windows.Thickness(0, 0, 8, 0), IsDefault = true
            };
            btnOk.Click += (s, e) => { inputDialog.DialogResult = true; };
            var btnCancel = new System.Windows.Controls.Button
            {
                Content = "Quay lại", Width = 80, Height = 32, IsCancel = true
            };
            btnPanel.Children.Add(btnOk);
            btnPanel.Children.Add(btnCancel);
            sp.Children.Add(btnPanel);
            inputDialog.Content = sp;

            if (inputDialog.ShowDialog() != true || string.IsNullOrWhiteSpace(tbInput.Text)) return;
            var lyDoHuy = tbInput.Text.Trim();

            // Yêu cầu chữ ký xác nhận hủy
            var nguoiHuy = currentUser.NhanVien?.HoTen ?? "Nhân viên";
            var maPhieu = SelectedPhieuNhap.MaPhieuNhap ?? $"PN-{SelectedPhieuNhap.PhieuNhapID}";
            var signaturePopup = new Views.SignaturePopup(maPhieu, nguoiHuy);
            signaturePopup.Owner = System.Windows.Application.Current.MainWindow;

            if (signaturePopup.ShowDialog() != true || string.IsNullOrEmpty(signaturePopup.SignatureBase64))
                return;

            var result = await _databaseService.CancelPhieuNhapAsync(
                SelectedPhieuNhap.PhieuNhapID,
                currentUser.NhanVienID.Value,
                lyDoHuy,
                signaturePopup.SignatureBase64);

            if (result)
            {
                await LoadPhieuNhapsAsync();
                IsDetailDialogOpen = false;
                SelectedPhieuNhap = null;
            }
        }
        catch { }
    }

    /// <summary>
    /// Kiểm tra tính hợp lệ, lấy chữ ký xác nhận của người lập và lưu mới hoặc cập nhật phiếu nhập vào cơ sở dữ liệu.
    /// </summary>
    private async Task SavePhieuNhapAsync()
    {
        if (!ChiTietForm.Any())
        {
            System.Windows.MessageBox.Show("Vui lòng thêm ít nhất một nguyên liệu vào phiếu nhập!", "Cảnh báo", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            return;
        }

        if (ChiTietForm.Any(ct => ct.SoLuong <= 0))
        {
            System.Windows.MessageBox.Show("Số lượng nguyên liệu nhập phải lớn hơn 0!", "Cảnh báo", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            return;
        }

        if (SelectedNhaCungCapForm == null || SelectedNhaCungCapForm.NhaCungCapID == 0)
        {
            // Auto detect supplier if all items come from the same supplier
            var distinctSuppliers = ChiTietForm
                .Select(ct => ct.NguyenLieu?.NhaCungCapMacDinhID)
                .Where(id => id.HasValue && id.Value > 0)
                .Distinct()
                .ToList();

            if (distinctSuppliers.Count == 1)
            {
                var matchedSupplier = NhaCungCaps.FirstOrDefault(n => n.NhaCungCapID == distinctSuppliers.First());
                if (matchedSupplier != null)
                {
                    SelectedNhaCungCapForm = matchedSupplier;
                }
            }
            else
            {
                System.Windows.MessageBox.Show("Vui lòng chọn một Nhà cung cấp cụ thể (không chọn 'Tất cả')!", "Cảnh báo", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return;
            }
        }

        if (ChiTietForm.Any(ct => !ct.DonViID.HasValue || ct.HeSo <= 0))
        {
            System.Windows.MessageBox.Show("Vui lòng chọn đơn vị nhập hợp lệ cho tất cả nguyên liệu.", "Cảnh báo", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            return;
        }

        // Đã gỡ bỏ: Kiểm tra ràng buộc bắt buộc phải là Đơn vị chuẩn
        // Hệ thống hiện tại đã hỗ trợ tự động quy đổi khi duyệt phiếu nhập thông qua hàm ConvertAmountToStockUnitAsync

        if (SelectedNhaCungCapForm == null)
        {
            System.Windows.MessageBox.Show("Dữ liệu nhà cung cấp không hợp lệ.", "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            return;
        }

        var invalidSuppliers = ChiTietForm
            .Where(ct => ct.NguyenLieu?.NhaCungCapMacDinhID.HasValue == true &&
                         ct.NguyenLieu.NhaCungCapMacDinhID != SelectedNhaCungCapForm.NhaCungCapID)
            .Select(ct => ct.NguyenLieu?.TenNguyenLieu)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct()
            .ToList();

        if (invalidSuppliers.Count > 0)
        {
            System.Windows.MessageBox.Show(
                $"Các nguyên liệu sau không thuộc nhà cung cấp đang chọn: {string.Join(", ", invalidSuppliers)}",
                "Cảnh báo",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            return;
        }

        try
        {
            var currentUser = CurrentUserSession.Instance.CurrentUser;

            var phieuNhap = new PhieuNhap
            {
                NhanVienNhapID = currentUser?.NhanVienID,
                NhaCungCapID = SelectedNhaCungCapForm.NhaCungCapID,
                NgayNhap = DateTime.Now,
                TongTien = TongTienForm,
                TrangThai = 1, // Chờ duyệt
                LoaiPhieu = FormLoaiPhieu,
                KiemKeID = IsCreateMode ? null : SelectedPhieuNhap?.KiemKeID
            };

            // Mở popup ký tên xác nhận (ChuKyNhap) cho nhân viên gửi phiếu
            var maPhieuForSign = IsCreateMode
                ? await _databaseService.GenerateMaPhieuNhapAsync()
                : SelectedPhieuNhap?.MaPhieuNhap ?? "PN";
            var nguoiNhap = currentUser?.NhanVien?.HoTen ?? "Nhân viên";

            var signaturePopup = new Views.SignaturePopup(maPhieuForSign, nguoiNhap);
            signaturePopup.Owner = System.Windows.Application.Current.MainWindow;
            if (signaturePopup.ShowDialog() == true)
            {
                phieuNhap.ChuKyNhap = signaturePopup.SignatureBase64;
            }
            else
            {
                return; // Hủy nếu không ký
            }

            if (IsCreateMode)
            {
                phieuNhap.MaPhieuNhap = maPhieuForSign;
            }
            else
            {
                phieuNhap.PhieuNhapID = SelectedPhieuNhap!.PhieuNhapID;
                phieuNhap.MaPhieuNhap = SelectedPhieuNhap.MaPhieuNhap;
            }

            await _databaseService.SavePhieuNhapAsync(phieuNhap, ChiTietForm.ToList());

            CloseDialog();
            await LoadPhieuNhapsAsync();
        }
        catch (Exception ex) {
            System.Windows.MessageBox.Show($"Lỗi khi lưu phiếu nhập: {ex.Message}", "Lỗi", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Đóng hộp thoại tạo hoặc sửa phiếu nhập và giải phóng dữ liệu tạm trên form.
    /// </summary>
    private void CloseDialog()
    {
        IsDialogOpen = false;
        SelectedNhaCungCapForm = null;
        foreach (var chiTiet in ChiTietForm)
        {
            UnregisterChiTietFormItem(chiTiet);
        }
        ChiTietForm = new ObservableCollection<CT_PhieuNhap>();
        TongTienForm = 0;
    }

    /// <summary>
    /// Chuyển mã trạng thái số của phiếu nhập sang chuỗi mô tả tiếng Việt để hiển thị trên giao diện.
    /// </summary>
    public string GetTrangThaiText(byte trangThai)
    {
        return trangThai switch
        {
            1 => "Chờ duyệt",
            2 => "Đã duyệt",
            3 => "Đã hủy",
            _ => "Không xác định"
        };
    }

    /// <summary>
    /// Trả về mã màu nền tương ứng với từng trạng thái của phiếu nhập.
    /// </summary>
    public string GetTrangThaiColor(byte trangThai)
    {
        return trangThai switch
        {
            1 => "#FEF3CD", // Cảnh báo - Chờ duyệt
            2 => "#D1FAE5", // Thành công - Đã duyệt
            3 => "#FEE2E2", // Nguy hiểm - Đã hủy
            _ => "#F1F5F9"
        };
    }

    /// <summary>
    /// Trả về mã màu chữ tương ứng với từng trạng thái của phiếu nhập.
    /// </summary>
    public string GetTrangThaiForeground(byte trangThai)
    {
        return trangThai switch
        {
            1 => "#92400E",
            2 => "#059669",
            3 => "#DC2626",
            _ => "#64748B"
        };
    }

    /// <summary>
    /// Tải chi tiết phiếu nhập và gọi PrintService để thực hiện in phiếu nhập kho.
    /// </summary>
    private async Task PrintPhieuNhapAsync(object? parameter)
    {
        PhieuNhap? phieuNhap = null;

        if (parameter is PhieuNhap pn)
        {
            phieuNhap = pn;
        }
        else if (SelectedPhieuNhap != null)
        {
            phieuNhap = SelectedPhieuNhap;
        }

        if (phieuNhap == null) return;

        try
        {
            // Tải chi tiết nếu chưa có
            var chiTiets = await _databaseService.GetChiTietPhieuNhapAsync(phieuNhap.PhieuNhapID);

            // Gọi PrintService
            PrintService.PrintPhieuNhap(phieuNhap, chiTiets);
        }
        catch { }
    }
    #endregion
}
