using System.Collections.ObjectModel;
using System.Windows.Input;
using QuanLyKhoNguyenLieuPizza.Models;
using QuanLyKhoNguyenLieuPizza.Services;
using Microsoft.Extensions.DependencyInjection;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

public class NguyenLieuItemViewModel : BaseViewModel
{
    public int NguyenLieuID { get; set; }
    public string? MaNguyenLieu { get; set; }
    public string TenNguyenLieu { get; set; } = string.Empty;
    public string? HinhAnh { get; set; }
    public string? LoaiNguyenLieu { get; set; }
    public string? DonViTinh { get; set; }
    public string? NhaCungCap { get; set; }
    public decimal GiaNhap { get; set; }
    public bool TrangThai { get; set; }
    public int HanCanhBao { get; set; } = 7;

    public string TrangThaiText => TrangThai ? "Đang sử dụng" : "Ngừng sử dụng";
    public bool IsTrangThaiActive => TrangThai;

    public ICommand? EditCommand { get; set; }
    public ICommand? DeleteCommand { get; set; }
}

public class NguyenLieuViewModel : BaseViewModel
{
    private readonly DatabaseService _databaseService;

    private ObservableCollection<NguyenLieuItemViewModel> _nguyenLieus = new();
    private ObservableCollection<NguyenLieuItemViewModel> _filteredNguyenLieus = new();
    private ObservableCollection<LoaiNguyenLieu> _loaiNguyenLieus = new();
    private ObservableCollection<NhaCungCap> _nhaCungCaps = new();
    private ObservableCollection<DonViTinh> _donViTinhs = new();

    private string _searchText = string.Empty;
    private bool _filterDangSuDung = false;
    private bool _filterNgungSuDung = false;
    private LoaiNguyenLieu? _selectedLoaiFilter;
    private NhaCungCap? _selectedNhaCungCapFilter;
    private int _totalNguyenLieu;
    private int _countDangSuDung;
    private int _countNgungSuDung;
    private bool _isLoading;

    // Popup thêm/sửa
    private bool _isAddEditPopupOpen;
    private bool _isEditing;
    private NguyenLieuItemViewModel? _selectedNguyenLieu;

    // Trường form thêm/sửa
    private string _formMaNguyenLieu = string.Empty;
    private string _formTenNguyenLieu = string.Empty;
    private string _formHinhAnh = string.Empty;
    private LoaiNguyenLieu? _formLoaiNguyenLieu;
    private DonViTinh? _formDonViTinh;
    private NhaCungCap? _formNhaCungCap;
    private string _formGiaNhap = string.Empty;
    private bool _formTrangThai = true;
    private string _formHanCanhBao = "7";

    // Quản lý loại nguyên liệu
    private bool _isLoaiNguyenLieuViewVisible;

    // Hộp thoại trạng thái
    private bool _isStatusDialogOpen;
    private NguyenLieuItemViewModel? _statusNguyenLieu;

    // Quản lý hệ số quy đổi
    public QuyDoiDonViViewModel QuyDoiVM { get; }

    public ObservableCollection<NguyenLieuItemViewModel> FilteredNguyenLieus
    {
        get => _filteredNguyenLieus;
        set => SetProperty(ref _filteredNguyenLieus, value);
    }

    public ObservableCollection<LoaiNguyenLieu> LoaiNguyenLieus
    {
        get => _loaiNguyenLieus;
        set => SetProperty(ref _loaiNguyenLieus, value);
    }

    public ObservableCollection<NhaCungCap> NhaCungCaps
    {
        get => _nhaCungCaps;
        set => SetProperty(ref _nhaCungCaps, value);
    }

    public ObservableCollection<DonViTinh> DonViTinhs
    {
        get => _donViTinhs;
        set => SetProperty(ref _donViTinhs, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ApplyFilters();
            }
        }
    }

    public bool FilterDangSuDung
    {
        get => _filterDangSuDung;
        set
        {
            if (SetProperty(ref _filterDangSuDung, value))
            {
                ApplyFilters();
            }
        }
    }

    public bool FilterNgungSuDung
    {
        get => _filterNgungSuDung;
        set
        {
            if (SetProperty(ref _filterNgungSuDung, value))
            {
                ApplyFilters();
            }
        }
    }

    public LoaiNguyenLieu? SelectedLoaiFilter
    {
        get => _selectedLoaiFilter;
        set
        {
            if (SetProperty(ref _selectedLoaiFilter, value))
            {
                ApplyFilters();
            }
        }
    }

    public NhaCungCap? SelectedNhaCungCapFilter
    {
        get => _selectedNhaCungCapFilter;
        set
        {
            if (SetProperty(ref _selectedNhaCungCapFilter, value))
            {
                ApplyFilters();
            }
        }
    }

    public int TotalNguyenLieu
    {
        get => _totalNguyenLieu;
        set => SetProperty(ref _totalNguyenLieu, value);
    }

    public int CountDangSuDung
    {
        get => _countDangSuDung;
        set => SetProperty(ref _countDangSuDung, value);
    }

    public int CountNgungSuDung
    {
        get => _countNgungSuDung;
        set => SetProperty(ref _countNgungSuDung, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public bool IsAddEditPopupOpen
    {
        get => _isAddEditPopupOpen;
        set => SetProperty(ref _isAddEditPopupOpen, value);
    }

    public bool IsEditing
    {
        get => _isEditing;
        set => SetProperty(ref _isEditing, value);
    }

    public NguyenLieuItemViewModel? SelectedNguyenLieu
    {
        get => _selectedNguyenLieu;
        set => SetProperty(ref _selectedNguyenLieu, value);
    }

    // Thuộc tính form
    public string FormMaNguyenLieu
    {
        get => _formMaNguyenLieu;
        set => SetProperty(ref _formMaNguyenLieu, value);
    }

    public string FormTenNguyenLieu
    {
        get => _formTenNguyenLieu;
        set => SetProperty(ref _formTenNguyenLieu, value);
    }

    public string FormHinhAnh
    {
        get => _formHinhAnh;
        set => SetProperty(ref _formHinhAnh, value);
    }

    public LoaiNguyenLieu? FormLoaiNguyenLieu
    {
        get => _formLoaiNguyenLieu;
        set => SetProperty(ref _formLoaiNguyenLieu, value);
    }

    public DonViTinh? FormDonViTinh
    {
        get => _formDonViTinh;
        set => SetProperty(ref _formDonViTinh, value);
    }

    public NhaCungCap? FormNhaCungCap
    {
        get => _formNhaCungCap;
        set => SetProperty(ref _formNhaCungCap, value);
    }

    public string FormGiaNhap
    {
        get => _formGiaNhap;
        set => SetProperty(ref _formGiaNhap, value);
    }

    public bool FormTrangThai
    {
        get => _formTrangThai;
        set => SetProperty(ref _formTrangThai, value);
    }

    public string FormHanCanhBao
    {
        get => _formHanCanhBao;
        set => SetProperty(ref _formHanCanhBao, value);
    }

    public bool IsLoaiNguyenLieuViewVisible
    {
        get => _isLoaiNguyenLieuViewVisible;
        set => SetProperty(ref _isLoaiNguyenLieuViewVisible, value);
    }

    // Thuộc tính hộp thoại trạng thái
    public bool IsStatusDialogOpen
    {
        get => _isStatusDialogOpen;
        set => SetProperty(ref _isStatusDialogOpen, value);
    }

    public NguyenLieuItemViewModel? StatusNguyenLieu
    {
        get => _statusNguyenLieu;
        set => SetProperty(ref _statusNguyenLieu, value);
    }

    // Thuộc tính nguồn hàng popup
    private bool _isNguonHangPopupOpen;
    public bool IsNguonHangPopupOpen
    {
        get => _isNguonHangPopupOpen;
        set => SetProperty(ref _isNguonHangPopupOpen, value);
    }
    public ObservableCollection<NguyenLieuNhaCungCap> NguonHangList { get; } = new();

    public ICommand OpenNguonHangCommand { get; }
    public ICommand CloseNguonHangCommand { get; }

    // Lệnh
    public ICommand LoadDataCommand { get; }
    public ICommand OpenAddPopupCommand { get; }
    public ICommand ClosePopupCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand OpenLoaiNguyenLieuCommand { get; }
    public ICommand BackFromLoaiNguyenLieuCommand { get; }
    public ICommand ClearFiltersCommand { get; }
    public ICommand BrowseImageCommand { get; }
    public ICommand CloseStatusDialogCommand { get; }
    public ICommand ConfirmToggleStatusCommand { get; }
    public ICommand OpenQuyDoiCommand { get; }

    // LoaiNguyenLieu ViewModel
    public LoaiNguyenLieuViewModel LoaiNguyenLieuVM { get; }

    public NguyenLieuViewModel()
    {
        _databaseService = App.Services.GetRequiredService<DatabaseService>();

        LoaiNguyenLieuVM = new LoaiNguyenLieuViewModel();
        LoaiNguyenLieuVM.OnBack += () =>
        {
            IsLoaiNguyenLieuViewVisible = false;
            SafeInitializeAsync(ReloadLoaiNguyenLieusAsync);
        };
        LoaiNguyenLieuVM.OnDataChanged += () => SafeInitializeAsync(ReloadLoaiNguyenLieusAsync);

        QuyDoiVM = new QuyDoiDonViViewModel();

        // AsyncRelayCommand thay vì async void trong RelayCommand
        LoadDataCommand = new AsyncRelayCommand(async _ => await LoadDataAsync());
        OpenAddPopupCommand = new RelayCommand(_ => OpenAddPopup());
        ClosePopupCommand = new RelayCommand(_ => ClosePopup());
        SaveCommand = new AsyncRelayCommand(async _ => await SaveAsync());
        OpenLoaiNguyenLieuCommand = new RelayCommand(_ => OpenLoaiNguyenLieu());
        BackFromLoaiNguyenLieuCommand = new RelayCommand(_ => IsLoaiNguyenLieuViewVisible = false);
        ClearFiltersCommand = new RelayCommand(_ => ClearFilters());
        BrowseImageCommand = new RelayCommand(_ => BrowseImage());
        CloseStatusDialogCommand = new RelayCommand(_ => IsStatusDialogOpen = false);
        ConfirmToggleStatusCommand = new AsyncRelayCommand(async _ => await ConfirmToggleStatusAsync());
        OpenQuyDoiCommand = new AsyncRelayCommand(async _ => await QuyDoiVM.OpenAsync());
        OpenNguonHangCommand = new AsyncRelayCommand(async param => await OpenNguonHangAsync(param as NguyenLieuItemViewModel));
        CloseNguonHangCommand = new RelayCommand(_ => IsNguonHangPopupOpen = false);

        // SafeInitializeAsync thay vì fire-and-forget
        SafeInitializeAsync(LoadDataAsync);
    }

    /// <summary>
    /// Tải danh mục loại nguyên liệu, nhà cung cấp, đơn vị tính và toàn bộ danh sách nguyên liệu cho màn hình Quản lý nguyên liệu.
    /// </summary>
    private async Task LoadDataAsync()
    {
        IsLoading = true;

        try
        {
            var loaiList = await _databaseService.GetLoaiNguyenLieusAsync();
            LoaiNguyenLieus.Clear();
            foreach(var l in loaiList) LoaiNguyenLieus.Add(l);

            var nccList = await _databaseService.GetNhaCungCapsAsync();
            NhaCungCaps.Clear();
            foreach(var n in nccList) NhaCungCaps.Add(n);

            var dvList = await _databaseService.GetDonViTinhsAsync();
            DonViTinhs.Clear();
            foreach(var d in dvList) DonViTinhs.Add(d);

            var nguyenLieuList = await _databaseService.GetAllNguyenLieusWithDetailsAsync();
            _nguyenLieus.Clear();

            foreach (var nl in nguyenLieuList)
            {
                var item = new NguyenLieuItemViewModel
                {
                    NguyenLieuID = nl.NguyenLieuID,
                    MaNguyenLieu = nl.MaNguyenLieu,
                    TenNguyenLieu = nl.TenNguyenLieu,
                    HinhAnh = nl.HinhAnh,
                    LoaiNguyenLieu = nl.LoaiNguyenLieu?.TenLoai,
                    DonViTinh = nl.DonViTinh?.TenDonVi,
                    TrangThai = nl.TrangThai,
                    HanCanhBao = nl.HanCanhBao ?? 7,
                    NhaCungCap = nl.NguyenLieuNhaCungCaps?.FirstOrDefault()?.NhaCungCap?.TenNCC,
                    GiaNhap = nl.NguyenLieuNhaCungCaps?.FirstOrDefault()?.GiaNhap ?? 0
                };
                item.EditCommand = new RelayCommand(p => EditNguyenLieu(item));
                item.DeleteCommand = new RelayCommand(p => OpenStatusDialog(item));
                _nguyenLieus.Add(item);
            }

            ApplyFilters();
        }
        catch { }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Lọc danh sách nguyên liệu theo từ khóa tìm kiếm, trạng thái sử dụng, loại nguyên liệu, nhà cung cấp và cập nhật số liệu thống kê.
    /// </summary>
    private void ApplyFilters()
    {
        var filtered = _nguyenLieus.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var searchLower = SearchText.ToLower();
            filtered = filtered.Where(n =>
                n.TenNguyenLieu.ToLower().Contains(searchLower) ||
                (n.MaNguyenLieu?.ToLower().Contains(searchLower) ?? false));
        }

        if (FilterDangSuDung && !FilterNgungSuDung)
        {
            filtered = filtered.Where(n => n.TrangThai);
        }
        else if (FilterNgungSuDung && !FilterDangSuDung)
        {
            filtered = filtered.Where(n => !n.TrangThai);
        }

        if (SelectedLoaiFilter != null)
        {
            filtered = filtered.Where(n => n.LoaiNguyenLieu == SelectedLoaiFilter.TenLoai);
        }

        if (SelectedNhaCungCapFilter != null)
        {
            filtered = filtered.Where(n => n.NhaCungCap == SelectedNhaCungCapFilter.TenNCC);
        }

        FilteredNguyenLieus = new ObservableCollection<NguyenLieuItemViewModel>(filtered);
        TotalNguyenLieu = _nguyenLieus.Count;
        CountDangSuDung = _nguyenLieus.Count(n => n.TrangThai);
        CountNgungSuDung = _nguyenLieus.Count(n => !n.TrangThai);
    }

    /// <summary>
    /// Đặt lại toàn bộ bộ lọc tìm kiếm, trạng thái, loại và nhà cung cấp trên màn hình Quản lý nguyên liệu.
    /// </summary>
    private void ClearFilters()
    {
        SearchText = string.Empty;
        FilterDangSuDung = false;
        FilterNgungSuDung = false;
        SelectedLoaiFilter = null;
        SelectedNhaCungCapFilter = null;
    }

    /// <summary>
    /// Xóa trắng biểu mẫu và mở popup thêm mới nguyên liệu trên màn hình Quản lý nguyên liệu.
    /// </summary>
    private void OpenAddPopup()
    {
        IsEditing = false;
        SelectedNguyenLieu = null;
        ClearForm();
        IsAddEditPopupOpen = true;
    }

    /// <summary>
    /// Nạp thông tin của nguyên liệu được chọn lên biểu mẫu và mở popup chỉnh sửa nguyên liệu.
    /// </summary>
    private void EditNguyenLieu(NguyenLieuItemViewModel item)
    {
        IsEditing = true;
        SelectedNguyenLieu = item;

        FormMaNguyenLieu = item.MaNguyenLieu ?? string.Empty;
        FormTenNguyenLieu = item.TenNguyenLieu;
        FormHinhAnh = item.HinhAnh ?? string.Empty;
        FormLoaiNguyenLieu = LoaiNguyenLieus.FirstOrDefault(l => l.TenLoai == item.LoaiNguyenLieu);
        FormDonViTinh = DonViTinhs.FirstOrDefault(d => d.TenDonVi == item.DonViTinh);
        FormNhaCungCap = NhaCungCaps.FirstOrDefault(n => n.TenNCC == item.NhaCungCap);
        FormGiaNhap = item.GiaNhap.ToString("N0");
        FormTrangThai = item.TrangThai;
        FormHanCanhBao = item.HanCanhBao.ToString();

        IsAddEditPopupOpen = true;
    }

    /// <summary>
    /// Đóng popup thêm hoặc sửa nguyên liệu và đặt lại các trường dữ liệu trên biểu mẫu.
    /// </summary>
    private void ClosePopup()
    {
        IsAddEditPopupOpen = false;
        ClearForm();
    }

    /// <summary>
    /// Đặt lại toàn bộ giá trị trường nhập liệu trong form thêm hoặc sửa nguyên liệu về trạng thái mặc định.
    /// </summary>
    private void ClearForm()
    {
        FormMaNguyenLieu = string.Empty;
        FormTenNguyenLieu = string.Empty;
        FormHinhAnh = string.Empty;
        FormLoaiNguyenLieu = null;
        FormDonViTinh = null;
        FormNhaCungCap = null;
        FormGiaNhap = string.Empty;
        FormTrangThai = true;
        FormHanCanhBao = "7";
    }

    /// <summary>
    /// Kiểm tra dữ liệu bắt buộc, kiểm tra trùng mã nguyên liệu và lưu thông tin nguyên liệu vào cơ sở dữ liệu.
    /// </summary>
    private async Task SaveAsync()
    {
        // Validate tất cả trường bắt buộc
        var errors = new System.Collections.Generic.List<string>();

        if (string.IsNullOrWhiteSpace(FormMaNguyenLieu))
            errors.Add("Mã nguyên liệu");
        if (string.IsNullOrWhiteSpace(FormTenNguyenLieu))
            errors.Add("Tên nguyên liệu");
        if (string.IsNullOrWhiteSpace(FormHinhAnh))
            errors.Add("Hình ảnh");
        if (FormLoaiNguyenLieu == null)
            errors.Add("Loại nguyên liệu");
        if (FormDonViTinh == null)
            errors.Add("Đơn vị tính");

        if (errors.Count > 0)
        {
            System.Windows.MessageBox.Show(
                $"Vui lòng điền đầy đủ các trường bắt buộc:\n• {string.Join("\n• ", errors)}",
                "Thiếu thông tin",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            return;
        }

        var nguyenLieu = new NguyenLieu
        {
            NguyenLieuID = IsEditing ? SelectedNguyenLieu?.NguyenLieuID ?? 0 : 0,
            MaNguyenLieu = FormMaNguyenLieu,
            TenNguyenLieu = FormTenNguyenLieu,
            HinhAnh = FormHinhAnh,
            LoaiNLID = FormLoaiNguyenLieu?.LoaiNLID,
            DonViID = FormDonViTinh?.DonViID,
            TrangThai = FormTrangThai,
            HanCanhBao = int.TryParse(FormHanCanhBao, out var hcb) ? hcb : 7
        };

        var isDuplicate = await _databaseService.CheckMaNguyenLieuExistAsync(FormMaNguyenLieu, nguyenLieu.NguyenLieuID);
        if (isDuplicate)
        {
            System.Windows.MessageBox.Show(
                "Mã nguyên liệu này đã tồn tại, vui lòng nhập mã khác!",
                "Lỗi",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Warning);
            return;
        }

        var success = await _databaseService.SaveNguyenLieuAsync(nguyenLieu);

        if (success)
        {
            System.Windows.MessageBox.Show(
                "Cập nhật nguyên liệu thành công!",
                "Thành công",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);

            ClosePopup();
            await LoadDataAsync();
        }
    }

    /// <summary>
    /// Xóa nguyên liệu được chọn khỏi cơ sở dữ liệu và tải lại danh sách nguyên liệu.
    /// </summary>
    private async Task DeleteNguyenLieuAsync(NguyenLieuItemViewModel item)
    {
        var success = await _databaseService.DeleteNguyenLieuAsync(item.NguyenLieuID);

        if (success)
        {
            await LoadDataAsync();
        }
    }

    /// <summary>
    /// Mở hộp thoại xác nhận chuyển đổi trạng thái đang sử dụng hoặc ngừng sử dụng cho nguyên liệu được chọn.
    /// </summary>
    private void OpenStatusDialog(NguyenLieuItemViewModel item)
    {
        StatusNguyenLieu = item;
        IsStatusDialogOpen = true;
    }

    /// <summary>
    /// Lưu trạng thái hoạt động mới của nguyên liệu xuống cơ sở dữ liệu và tải lại danh sách nguyên liệu.
    /// </summary>
    private async Task ConfirmToggleStatusAsync()
    {
        if (StatusNguyenLieu == null) return;

        try
        {
            var newStatus = !StatusNguyenLieu.TrangThai;
            var nl = new NguyenLieu
            {
                NguyenLieuID = StatusNguyenLieu.NguyenLieuID,
                MaNguyenLieu = StatusNguyenLieu.MaNguyenLieu,
                TenNguyenLieu = StatusNguyenLieu.TenNguyenLieu,
                TrangThai = newStatus
            };
            await _databaseService.SaveNguyenLieuAsync(nl);
            IsStatusDialogOpen = false;
            await LoadDataAsync();
        }
        catch { }
    }

    /// <summary>
    /// Tải danh sách nhà cung cấp và giá nhập của nguyên liệu được chọn để hiển thị trong popup Nguồn hàng.
    /// </summary>
    private async Task OpenNguonHangAsync(NguyenLieuItemViewModel? item)
    {
        if (item == null) return;
        try
        {
            var list = await _databaseService.GetNguyenLieuNhaCungCapsAsync(item.NguyenLieuID);
            NguonHangList.Clear();
            foreach(var n in list)
            {
                NguonHangList.Add(n);
            }
            IsNguonHangPopupOpen = true;
        }
        catch { }
    }

    /// <summary>
    /// Tải lại danh mục loại nguyên liệu sau khi có thay đổi từ màn hình Quản lý loại nguyên liệu và giữ nguyên mục đang chọn.
    /// </summary>
    private async Task ReloadLoaiNguyenLieusAsync()
    {
        try
        {
            var loaiList = await _databaseService.GetLoaiNguyenLieusAsync();

            // Backup selection
            var oldSelectedId = FormLoaiNguyenLieu?.LoaiNLID;

            LoaiNguyenLieus.Clear();
            foreach (var loai in loaiList)
            {
                LoaiNguyenLieus.Add(loai);
            }

            // Restore selection
            if (oldSelectedId.HasValue)
            {
                FormLoaiNguyenLieu = LoaiNguyenLieus.FirstOrDefault(l => l.LoaiNLID == oldSelectedId.Value);
            }
        }
        catch { }
    }

    /// <summary>
    /// Chuyển hiển thị sang giao diện quản lý loại nguyên liệu và kích hoạt tải dữ liệu danh mục loại.
    /// </summary>
    private void OpenLoaiNguyenLieu()
    {
        IsLoaiNguyenLieuViewVisible = true;
        LoaiNguyenLieuVM.LoadDataCommand.Execute(null);
    }

    /// <summary>
    /// Tải số ngày hạn cảnh báo sắp hết hạn của một nguyên liệu cụ thể lên trường nhập liệu.
    /// </summary>
    private async Task LoadHanCanhBaoAsync(int nguyenLieuId)
    {
        try
        {
            var allNguyenLieus = await _databaseService.GetAllNguyenLieusWithDetailsAsync();
            var nl = allNguyenLieus.FirstOrDefault(x => x.NguyenLieuID == nguyenLieuId);
            FormHanCanhBao = (nl?.HanCanhBao ?? 7).ToString();
        }
        catch {
            FormHanCanhBao = "7";
        }
    }

    /// <summary>
    /// Mở hộp thoại chọn tệp ảnh từ máy tính, sao chép ảnh vào thư mục lưu trữ và gán đường dẫn cho nguyên liệu.
    /// </summary>
    private void BrowseImage()
    {
        try
        {
            var openFileDialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Chọn hình ảnh nguyên liệu",
                Filter = "Tệp hình ảnh (*.jpg, *.jpeg, *.png, *.gif, *.bmp)|*.jpg;*.jpeg;*.png;*.gif;*.bmp|Tất cả tệp (*.*)|*.*",
                FilterIndex = 1,
                RestoreDirectory = true
            };

            if (openFileDialog.ShowDialog() == true)
            {
                // Lấy đường dẫn file nguồn
                // Sử dụng helper để lưu ảnh vào AppData và lấy đường dẫn tương đối
                FormHinhAnh = Helpers.ImageStorageHelper.CopyImageToStorage(openFileDialog.FileName);

            }
        }
        catch {
            // Có thể hiển thị thông báo lỗi cho người dùng tại đây
        }
    }
}
