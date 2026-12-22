using System.Collections.ObjectModel;
using System.Windows.Input;
using QuanLyKhoNguyenLieuPizza.Models;
using QuanLyKhoNguyenLieuPizza.Services;
using Microsoft.Extensions.DependencyInjection;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

public class LoaiNguyenLieuItemViewModel : BaseViewModel
{
    public int LoaiNLID { get; set; }
    public string TenLoai { get; set; } = string.Empty;

    public ICommand? EditCommand { get; set; }
    public ICommand? DeleteCommand { get; set; }
}

public class LoaiNguyenLieuViewModel : BaseViewModel
{
    private readonly DatabaseService _databaseService;

    private ObservableCollection<LoaiNguyenLieuItemViewModel> _loaiNguyenLieus = new();
    private bool _isLoading;

    // Popup th�m/s?a
    private bool _isAddEditPopupOpen;
    private bool _isEditing;
    private LoaiNguyenLieuItemViewModel? _selectedLoaiNguyenLieu;

    // Tru?ng form
    private string _formTenLoai = string.Empty;

    public event Action? OnBack;
    public event Action? OnDataChanged;

    public ObservableCollection<LoaiNguyenLieuItemViewModel> LoaiNguyenLieus
    {
        get => _loaiNguyenLieus;
        set => SetProperty(ref _loaiNguyenLieus, value);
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

    public LoaiNguyenLieuItemViewModel? SelectedLoaiNguyenLieu
    {
        get => _selectedLoaiNguyenLieu;
        set => SetProperty(ref _selectedLoaiNguyenLieu, value);
    }

    public string FormTenLoai
    {
        get => _formTenLoai;
        set => SetProperty(ref _formTenLoai, value);
    }

    // L?nh
    public ICommand LoadDataCommand { get; }
    public ICommand OpenAddPopupCommand { get; }
    public ICommand ClosePopupCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand BackCommand { get; }

    public LoaiNguyenLieuViewModel()
    {
        _databaseService = App.Services.GetRequiredService<DatabaseService>();

        LoadDataCommand = new AsyncRelayCommand(async _ => await LoadDataAsync());
        OpenAddPopupCommand = new RelayCommand(_ => OpenAddPopup());
        ClosePopupCommand = new RelayCommand(_ => ClosePopup());
        SaveCommand = new AsyncRelayCommand(async _ => await SaveAsync());
        BackCommand = new RelayCommand(_ => OnBack?.Invoke());

        _ = LoadDataAsync();
    }

    /// <summary>
    /// Tải danh sách tất cả loại nguyên liệu từ cơ sở dữ liệu cho màn hình Quản lý loại nguyên liệu.
    /// </summary>
    private async Task LoadDataAsync()
    {
        IsLoading = true;

        try
        {
            var list = await _databaseService.GetLoaiNguyenLieusAsync();
            LoaiNguyenLieus.Clear();

            foreach (var item in list)
            {
                var vm = new LoaiNguyenLieuItemViewModel
                {
                    LoaiNLID = item.LoaiNLID,
                    TenLoai = item.TenLoai
                };
                vm.EditCommand = new RelayCommand(p => EditLoaiNguyenLieu(vm));
                vm.DeleteCommand = new AsyncRelayCommand(async p => await DeleteLoaiNguyenLieuAsync(vm));
                LoaiNguyenLieus.Add(vm);
            }
        }
        catch { }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Khởi tạo biểu mẫu rỗng và mở popup thêm mới loại nguyên liệu.
    /// </summary>
    private void OpenAddPopup()
    {
        IsEditing = false;
        SelectedLoaiNguyenLieu = null;
        FormTenLoai = string.Empty;
        IsAddEditPopupOpen = true;
    }

    /// <summary>
    /// Nạp tên loại nguyên liệu đang chọn lên biểu mẫu và mở popup chỉnh sửa loại nguyên liệu.
    /// </summary>
    private void EditLoaiNguyenLieu(LoaiNguyenLieuItemViewModel item)
    {
        IsEditing = true;
        SelectedLoaiNguyenLieu = item;
        FormTenLoai = item.TenLoai;
        IsAddEditPopupOpen = true;
    }

    /// <summary>
    /// Đóng popup thêm hoặc sửa loại nguyên liệu và xóa trắng tên loại đang nhập.
    /// </summary>
    private void ClosePopup()
    {
        IsAddEditPopupOpen = false;
        FormTenLoai = string.Empty;
    }

    /// <summary>
    /// Lưu mới hoặc cập nhật thông tin loại nguyên liệu vào cơ sở dữ liệu và thông báo cập nhật dữ liệu.
    /// </summary>
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(FormTenLoai))
        {
            return;
        }

        var loaiNguyenLieu = new LoaiNguyenLieu
        {
            LoaiNLID = IsEditing ? SelectedLoaiNguyenLieu?.LoaiNLID ?? 0 : 0,
            TenLoai = FormTenLoai
        };

        var success = await _databaseService.SaveLoaiNguyenLieuAsync(loaiNguyenLieu);

        if (success)
        {
            ClosePopup();
            await LoadDataAsync();
            OnDataChanged?.Invoke();
        }
    }

    /// <summary>
    /// Xóa loại nguyên liệu được chọn khỏi cơ sở dữ liệu, tải lại danh sách và thông báo đồng bộ cho màn hình cha.
    /// </summary>
    private async Task DeleteLoaiNguyenLieuAsync(LoaiNguyenLieuItemViewModel item)
    {
        var success = await _databaseService.DeleteLoaiNguyenLieuAsync(item.LoaiNLID);

        if (success)
        {
            await LoadDataAsync();
            OnDataChanged?.Invoke();
        }
    }
}
