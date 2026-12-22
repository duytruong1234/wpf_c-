using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using QuanLyKhoNguyenLieuPizza.Models;
using QuanLyKhoNguyenLieuPizza.Services;
using Microsoft.Extensions.DependencyInjection;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

public class QuyDinhViewModel : BaseViewModel
{
    private readonly DatabaseService _databaseService;

    public ObservableCollection<QuyDinh_Bot> QuyDinhBots { get; } = new();
    public ObservableCollection<QuyDinh_Vien> QuyDinhViens { get; } = new();

    public ObservableCollection<DoanhMuc_Size> Sizes { get; } = new();
    public ObservableCollection<DoanhMuc_De> DeBanhs { get; } = new();
    public ObservableCollection<string> LoaiCotBanhs { get; } = new();
    public ObservableCollection<DonViTinh> DonVis { get; } = new();
    public ObservableCollection<DonViTinh> BotDonViOptions { get; } = new();
    public ObservableCollection<DonViTinh> VienDonViOptions { get; } = new();
    public ObservableCollection<NguyenLieu> NguyenLieus { get; } = new();

    private QuyDinh_Bot? _editingBot;
    private QuyDinh_Vien? _editingVien;

    // Form Quy Ð?nh B?t
    private DoanhMuc_Size? _botSelectedSize;
    public DoanhMuc_Size? BotSelectedSize { get => _botSelectedSize; set => SetProperty(ref _botSelectedSize, value); }

    private string _botSelectedLoaiCotBanh = string.Empty;
    public string BotSelectedLoaiCotBanh { get => _botSelectedLoaiCotBanh; set => SetProperty(ref _botSelectedLoaiCotBanh, value); }

    private string _botTrongLuong = string.Empty;
    public string BotTrongLuong { get => _botTrongLuong; set => SetProperty(ref _botTrongLuong, value); }

    private DonViTinh? _botSelectedDonVi;
    public DonViTinh? BotSelectedDonVi { get => _botSelectedDonVi; set => SetProperty(ref _botSelectedDonVi, value); }

    // Form Quy Ð?nh Vi?n
    private DoanhMuc_De? _vienSelectedDe;
    public DoanhMuc_De? VienSelectedDe { get => _vienSelectedDe; set => SetProperty(ref _vienSelectedDe, value); }

    private DoanhMuc_Size? _vienSelectedSize;
    public DoanhMuc_Size? VienSelectedSize { get => _vienSelectedSize; set => SetProperty(ref _vienSelectedSize, value); }

    private NguyenLieu? _vienSelectedNguyenLieu;
    public NguyenLieu? VienSelectedNguyenLieu
    {
        get => _vienSelectedNguyenLieu;
        set
        {
            if (SetProperty(ref _vienSelectedNguyenLieu, value))
            {
                _ = LoadVienDonViOptionsAsync(value);
            }
        }
    }

    private string _vienSoLuong = string.Empty;
    public string VienSoLuong { get => _vienSoLuong; set => SetProperty(ref _vienSoLuong, value); }

    private DonViTinh? _vienSelectedDonVi;
    public DonViTinh? VienSelectedDonVi { get => _vienSelectedDonVi; set => SetProperty(ref _vienSelectedDonVi, value); }

    private bool _isLoading;
    public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }

    public ICommand LoadDataCommand { get; }
    public ICommand SaveBotCommand { get; }
    public ICommand DeleteBotCommand { get; }
    public ICommand EditBotCommand { get; }
    public ICommand ClearBotCommand { get; }

    public ICommand SaveVienCommand { get; }
    public ICommand DeleteVienCommand { get; }
    public ICommand EditVienCommand { get; }
    public ICommand ClearVienCommand { get; }

    public QuyDinhViewModel()
    {
        _databaseService = App.Services.GetRequiredService<DatabaseService>();
        LoadDataCommand = new AsyncRelayCommand(async _ => await LoadDataAsync());

        SaveBotCommand = new AsyncRelayCommand(async _ => await SaveBotAsync());
        DeleteBotCommand = new AsyncRelayCommand(async param => { if (param is QuyDinh_Bot b) await DeleteBotAsync(b); });
        EditBotCommand = new RelayCommand<QuyDinh_Bot>(item => { if (item != null) EditBot(item); });
        ClearBotCommand = new RelayCommand(_ => ClearBotForm());

        SaveVienCommand = new AsyncRelayCommand(async _ => await SaveVienAsync());
        DeleteVienCommand = new AsyncRelayCommand(async param => { if (param is QuyDinh_Vien v) await DeleteVienAsync(v); });
        EditVienCommand = new RelayCommand<QuyDinh_Vien>(item => { if (item != null) EditVien(item); });
        ClearVienCommand = new RelayCommand(_ => ClearVienForm());

        _ = LoadDataAsync();
    }

    /// <summary>
    /// Tải toàn bộ danh mục kích thước, đế bánh, loại cốt bánh, đơn vị tính, nguyên liệu và bảng quy định bột, viền bánh.
    /// </summary>
    private async Task LoadDataAsync()
    {
        IsLoading = true;

        var sizes = await _databaseService.GetDoanhMucSizesAsync();
        Sizes.Clear();
        foreach (var s in sizes) Sizes.Add(s);

        var des = await _databaseService.GetDoanhMucDesAsync();
        DeBanhs.Clear();
        LoaiCotBanhs.Clear();
        foreach (var d in des)
        {
            DeBanhs.Add(d);
            if (!string.IsNullOrWhiteSpace(d.LoaiCotBanh) && !LoaiCotBanhs.Contains(d.LoaiCotBanh))
            {
                LoaiCotBanhs.Add(d.LoaiCotBanh);
            }
        }

        var donvis = await _databaseService.GetDonViTinhsAsync();
        DonVis.Clear();
        foreach (var dv in donvis) DonVis.Add(dv);

        var nls = await _databaseService.GetNguyenLieusAsync();
        NguyenLieus.Clear();
        foreach (var nl in nls) NguyenLieus.Add(nl);

        // Load đơn vị quy đổi cho Bột mì (cần NguyenLieus đã được load)
        await LoadBotDonViOptionsAsync();

        await RefreshBotGridAsync();
        await RefreshVienGridAsync();

        IsLoading = false;
    }

    /// <summary>
    /// Tải lại danh sách cấu hình trọng lượng bột bánh theo kích thước và loại cốt bánh lên bảng hiển thị.
    /// </summary>
    private async Task RefreshBotGridAsync()
    {
        var bots = await _databaseService.GetQuyDinhBotsAsync();
        QuyDinhBots.Clear();
        foreach (var b in bots) QuyDinhBots.Add(b);
    }

    /// <summary>
    /// Tải lại danh sách cấu hình nguyên liệu làm viền bánh theo loại đế và kích thước lên bảng hiển thị.
    /// </summary>
    private async Task RefreshVienGridAsync()
    {
        var viens = await _databaseService.GetQuyDinhViensAsync();
        QuyDinhViens.Clear();
        foreach (var v in viens) QuyDinhViens.Add(v);
    }

    /// <summary>
    /// Đặt lại toàn bộ trường nhập liệu trên biểu mẫu cấu hình quy định bột bánh về trạng thái trống.
    /// </summary>
    private void ClearBotForm()
    {
        BotSelectedSize = null;
        BotSelectedLoaiCotBanh = string.Empty;
        BotTrongLuong = string.Empty;
        BotSelectedDonVi = null;
        _editingBot = null;
    }

    /// <summary>
    /// Nạp thông tin một cấu hình quy định bột bánh được chọn lên biểu mẫu để chỉnh sửa.
    /// </summary>
    private void EditBot(QuyDinh_Bot item)
    {
        _editingBot = item;
        BotSelectedSize = Sizes.FirstOrDefault(s => s.SizeID == item.SizeID);
        BotSelectedLoaiCotBanh = item.LoaiCotBanh;
        BotTrongLuong = item.TrongLuongBot?.ToString("G") ?? "";
        BotSelectedDonVi = BotDonViOptions.FirstOrDefault(d => d.DonViID == item.DonViID)
                           ?? BotDonViOptions.FirstOrDefault();
    }

    /// <summary>
    /// Kiểm tra trùng lặp cấu hình, lưu mới hoặc cập nhật quy định trọng lượng bột bánh vào cơ sở dữ liệu.
    /// </summary>
    private async Task SaveBotAsync()
    {
        if (BotSelectedSize == null || string.IsNullOrWhiteSpace(BotSelectedLoaiCotBanh)) return;

        // Ngăn thêm mới bị trùng (ghi đè vô ý)
        if (_editingBot == null)
        {
            if (QuyDinhBots.Any(b => b.SizeID == BotSelectedSize.SizeID && b.LoaiCotBanh == BotSelectedLoaiCotBanh))
            {
                System.Windows.MessageBox.Show(
                    $"Cấu hình trọng lượng bột cho Size {BotSelectedSize.SizeID} và Cốt {BotSelectedLoaiCotBanh} đã tồn tại.\n\nBạn không thể thêm 2 cấu hình trùng lặp. Vui lòng bấm vào biểu tượng bút chì (sửa) ở danh sách bên dưới nếu muốn cập nhật thông số.",
                    "Cấu hình đã tồn tại",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }
        }

        double.TryParse(BotTrongLuong.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double tl);

        var bot = new QuyDinh_Bot
        {
            SizeID = BotSelectedSize.SizeID,
            LoaiCotBanh = BotSelectedLoaiCotBanh,
            TrongLuongBot = tl,
            DonViID = BotSelectedDonVi?.DonViID
        };

        if (_editingBot != null && (_editingBot.SizeID != bot.SizeID || _editingBot.LoaiCotBanh != bot.LoaiCotBanh))
        {
            await _databaseService.DeleteQuyDinhBotAsync(_editingBot.SizeID, _editingBot.LoaiCotBanh);
        }

        if (await _databaseService.SaveQuyDinhBotAsync(bot))
        {
            await RefreshBotGridAsync();
            ClearBotForm();
        }
    }

    /// <summary>
    /// Xác nhận và xóa một cấu hình quy định bột bánh khỏi cơ sở dữ liệu và bảng hiển thị.
    /// </summary>
    private async Task DeleteBotAsync(QuyDinh_Bot item)
    {
        var confirmed = await ShowDeleteConfirmation(
            $"{item.SizeID} - {item.LoaiCotBanh}",
            "Xóa cấu hình bột",
            $"Bạn có chắc chắn muốn xóa cấu hình bột \"{item.SizeID} - {item.LoaiCotBanh}\"?\nHành động này không thể hoàn tác.");
        if (!confirmed) return;

        if (await _databaseService.DeleteQuyDinhBotAsync(item.SizeID, item.LoaiCotBanh))
        {
            await RefreshBotGridAsync();
        }
    }

    /// <summary>
    /// Đặt lại toàn bộ trường nhập liệu trên biểu mẫu cấu hình quy định viền bánh về trạng thái trống.
    /// </summary>
    private void ClearVienForm()
    {
        VienSelectedDe = null;
        VienSelectedSize = null;
        VienSelectedNguyenLieu = null;
        VienSoLuong = string.Empty;
        VienSelectedDonVi = null;
        _editingVien = null;
    }

    /// <summary>
    /// Nạp thông tin cấu hình viền bánh cùng danh sách đơn vị quy đổi của nguyên liệu tương ứng lên biểu mẫu chỉnh sửa.
    /// </summary>
    private async void EditVien(QuyDinh_Vien item)
    {
        try
        {
            _editingVien = item;
            VienSelectedDe = DeBanhs.FirstOrDefault(d => d.MaDeBanh == item.MaDeBanh);
            VienSelectedSize = Sizes.FirstOrDefault(s => s.SizeID == item.SizeID);
            // Set trực tiếp để tránh trigger LoadVienDonViOptionsAsync 2 lần
            _vienSelectedNguyenLieu = NguyenLieus.FirstOrDefault(n => n.NguyenLieuID == item.NguyenLieuID);
            OnPropertyChanged(nameof(VienSelectedNguyenLieu));
            await LoadVienDonViOptionsAsync(_vienSelectedNguyenLieu);
            VienSoLuong = item.SoLuongVien?.ToString("G") ?? "";
            VienSelectedDonVi = VienDonViOptions.FirstOrDefault(d => d.DonViID == item.DonViID)
                                ?? VienDonViOptions.FirstOrDefault();
        }
        catch (Exception ex)
        {
            App.LogToFile($"QuyDinhViewModel.EditVien error: {ex}");
        }
    }

    /// <summary>
    /// Kiểm tra trùng lặp cấu hình và lưu mới hoặc cập nhật quy định định lượng nguyên liệu viền bánh xuống cơ sở dữ liệu.
    /// </summary>
    private async Task SaveVienAsync()
    {
        if (VienSelectedDe == null || VienSelectedSize == null || VienSelectedNguyenLieu == null) return;

        // Ngăn thêm mới bị trùng (ghi đè vô ý)
        if (_editingVien == null)
        {
            if (QuyDinhViens.Any(v => v.MaDeBanh == VienSelectedDe.MaDeBanh && v.SizeID == VienSelectedSize.SizeID && v.NguyenLieuID == VienSelectedNguyenLieu.NguyenLieuID))
            {
                System.Windows.MessageBox.Show(
                    $"Cấu hình nguyên liệu {VienSelectedNguyenLieu.TenNguyenLieu} cho Đế {VienSelectedDe.TenDeBanh} (Size {VienSelectedSize.SizeID}) đã tồn tại.\n\nBạn không thể thêm 2 cấu hình trùng lặp. Vui lòng bấm vào biểu tượng bút chì (sửa) ở danh sách dưới nếu muốn cập nhật số lượng.",
                    "Cấu hình đã tồn tại",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }
        }

        double.TryParse(VienSoLuong.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double sl);

        var vien = new QuyDinh_Vien
        {
            MaDeBanh = VienSelectedDe.MaDeBanh,
            SizeID = VienSelectedSize.SizeID,
            NguyenLieuID = VienSelectedNguyenLieu.NguyenLieuID,
            SoLuongVien = sl,
            DonViID = VienSelectedDonVi?.DonViID
        };

        if (_editingVien != null && (_editingVien.MaDeBanh != vien.MaDeBanh || _editingVien.SizeID != vien.SizeID || _editingVien.NguyenLieuID != vien.NguyenLieuID))
        {
            await _databaseService.DeleteQuyDinhVienAsync(_editingVien.MaDeBanh, _editingVien.SizeID, _editingVien.NguyenLieuID);
        }

        if (await _databaseService.SaveQuyDinhVienAsync(vien))
        {
            await RefreshVienGridAsync();
            ClearVienForm();
        }
    }

    /// <summary>
    /// Xác nhận và xóa một cấu hình quy định nguyên liệu viền bánh khỏi cơ sở dữ liệu.
    /// </summary>
    private async Task DeleteVienAsync(QuyDinh_Vien item)
    {
        var confirmed = await ShowDeleteConfirmation(
            $"{item.MaDeBanh} - {item.SizeID}",
            "Xóa cấu hình viên",
            $"Bạn có chắc chắn muốn xóa cấu hình viên \"{item.MaDeBanh} - {item.SizeID}\"?\nHành động này không thể hoàn tác.");
        if (!confirmed) return;

        if (await _databaseService.DeleteQuyDinhVienAsync(item.MaDeBanh, item.SizeID, item.NguyenLieuID))
        {
            await RefreshVienGridAsync();
        }
    }

    /// <summary>
    /// Tải danh sách đơn vị tính quy đổi của nguyên liệu Bột mì để hiển thị trên biểu mẫu quy định bột bánh.
    /// </summary>
    private async Task LoadBotDonViOptionsAsync()
    {
        BotDonViOptions.Clear();
        try
        {
            // Tìm nguyên liệu Bột mì
            var botMi = NguyenLieus.FirstOrDefault(n => n.TenNguyenLieu != null &&
                (n.TenNguyenLieu.Contains("Bột mì", StringComparison.OrdinalIgnoreCase) ||
                 n.TenNguyenLieu.Contains("Bot mi", StringComparison.OrdinalIgnoreCase)));
            if (botMi != null)
            {
                var quyDois = await _databaseService.GetQuyDoiDonVisAsync(botMi.NguyenLieuID);
                if (quyDois.Count > 0)
                {
                    foreach (var qd in quyDois)
                    {
                        if (qd.DonViTinh != null)
                            BotDonViOptions.Add(qd.DonViTinh);
                    }
                }
            }
            // Fallback: nếu không tìm thấy quy đổi, dùng danh sách gốc
            if (BotDonViOptions.Count == 0)
            {
                foreach (var dv in DonVis) BotDonViOptions.Add(dv);
            }
        }
        catch
        {
            if (BotDonViOptions.Count == 0)
                foreach (var dv in DonVis) BotDonViOptions.Add(dv);
        }
    }

    /// <summary>
    /// Tải danh sách đơn vị tính đã cấu hình quy đổi cho nguyên liệu viền bánh được chọn và tự chọn đơn vị chuẩn.
    /// </summary>
    private async Task LoadVienDonViOptionsAsync(NguyenLieu? nguyenLieu)
    {
        VienDonViOptions.Clear();
        VienSelectedDonVi = null;
        if (nguyenLieu == null) return;

        try
        {
            var quyDois = await _databaseService.GetQuyDoiDonVisAsync(nguyenLieu.NguyenLieuID);
            if (quyDois.Count > 0)
            {
                foreach (var qd in quyDois)
                {
                    if (qd.DonViTinh != null)
                        VienDonViOptions.Add(qd.DonViTinh);
                }
                var donViChuan = quyDois.FirstOrDefault(q => q.LaDonViChuan);
                if (donViChuan?.DonViTinh != null)
                    VienSelectedDonVi = VienDonViOptions.FirstOrDefault(d => d.DonViID == donViChuan.DonViID);
            }
            else if (nguyenLieu.DonViTinh != null)
            {
                VienDonViOptions.Add(nguyenLieu.DonViTinh);
                VienSelectedDonVi = nguyenLieu.DonViTinh;
            }
        }
        catch
        {
            if (nguyenLieu.DonViTinh != null)
            {
                VienDonViOptions.Add(nguyenLieu.DonViTinh);
                VienSelectedDonVi = nguyenLieu.DonViTinh;
            }
        }
    }
}
