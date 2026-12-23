using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using QuanLyKhoNguyenLieuPizza.Models;
using QuanLyKhoNguyenLieuPizza.Services;

namespace QuanLyKhoNguyenLieuPizza.ViewModels;

public class TieuHaoDuBaoViewModel : BaseViewModel
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");
    private readonly DatabaseService _databaseService;
    private Task? _initializeTask;
    private bool _openForecastAfterInit;
    private bool _isInitializing;
    private bool _isSyncingAnalysisRange;
    private bool _isSyncingBacktestCombos;

    // Navigation state: Overview Table vs Analysis & Forecast
    private bool _isOverviewMode = true;
    private bool _isForecastTab;

    // Overview filters
    private NguyenLieuFilterOption? _selectedOverviewNguyenLieuOption;
    private KyThoiGianOption? _selectedKyOption;

    // Analysis filters (Header: Nguyên liệu + Từ tháng/năm + Đến tháng/năm)
    private NguyenLieuFilterOption? _selectedAnalysisNguyenLieu;
    private KyThoiGianOption? _selectedAnalysisFromKy;
    private KyThoiGianOption? _selectedAnalysisToKy;
    private NamKhaoSatOption? _selectedNamOption;
    private bool _isLoading;

    // Tab 1: Phân tích nhu cầu nguyên liệu (4 KPI + Biểu đồ đường + Bảng tháng + Biểu đồ TB năm + Nhận xét)
    private string _analysisTotalTitleText = "Tổng tiêu hao";
    private string _analysisTotalValueText = "0.0 kg";
    private string _analysisMonthlyAvgValueText = "0.00 kg";
    private string _analysisMaxValueText = "0.0 kg";
    private string _analysisMaxMonthText = "--";
    private string _analysisMinValueText = "0.0 kg";
    private string _analysisMinMonthText = "--";
    private string _analysisYAxisLabelText = "Lượng tiêu hao (kg)";
    private string _analysisMonthlyTableTitleText = "Bảng số liệu tiêu hao theo tháng (kg)";

    // Tab 2: Forecast & Import Recommendation properties (3 models: 1=WMA, 2=SES, 3=Holt)
    private SingleIngredientForecastDetail? _currentForecastDetail;
    private int _activePhuongPhapId = ForecastMethodHelper.SesId;
    private int _optimalPhuongPhapId = ForecastMethodHelper.SesId;

    private string _nextPlanHeaderTitle = "KẾ HOẠCH DỰ BÁO THÁNG TIẾP THEO";
    private string _activeModelNameText = "SES";
    private string _nextForecastQtyText = "0.00 kg";
    private string _currentStockQtyText = "0.00 kg";
    private string _currentStockSubText = string.Empty;
    private string _suggestedImportQtyText = "0.00 kg";
    private string _suggestedImportSubText = string.Empty;
    private bool _hasHsdWarning;
    private string _hsdWarningTitle = string.Empty;
    private string _hsdWarningMessage = string.Empty;

    private string _lastResultHeaderTitle = "KẾT QUẢ DỰ BÁO THÁNG VỪA RỒI";
    private string _lastModelNameText = "--";
    private string _lastForecastQtyText = "--";
    private string _lastActualQtyText = "--";
    private string _lastAbsErrorText = "--";
    private string _lastApeText = "--";
    private string _lastConfidenceText = "Độ tin cậy: --";

    private KyThoiGianOption? _selectedTrainStartKy;
    private KyThoiGianOption? _selectedTrainEndKy;
    private KyThoiGianOption? _selectedTestStartKy;
    private KyThoiGianOption? _selectedTestEndKy;
    private string _comparisonChartTitle = "Đối chiếu thực nghiệm giữa các mô hình với thực tế";
    private string _forecastUnitLabelText = "Đơn vị tính: kg";

    private string _sesParamHeaderText = "SES";
    private string _holtParamHeaderText = "Holt";

    private string _wmaMaeText = "--", _wmaRmseText = "--", _wmaMapeText = "--";
    private string _sesMaeText = "--", _sesRmseText = "--", _sesMapeText = "--";
    private string _holtMaeText = "--", _holtRmseText = "--", _holtMapeText = "--";

    // Popup 1: Danh sách món ăn bán ra theo nguyên liệu
    private bool _isDishPopupOpen;
    private string _dishPopupTitle = string.Empty;
    private string _totalSoldPortionsText = "0 phần/bánh";
    private string _totalConsumedPopupText = "0.00 kg";

    // Popup 2: Lịch sử dự báo tiêu hao nguyên liệu
    private bool _isHistoryPopupOpen;
    private string _historyPopupTitle = string.Empty;

    // Collections
    public ObservableCollection<NguyenLieuFilterOption> NguyenLieuOptions { get; } = new();
    public ObservableCollection<NguyenLieuFilterOption> AnalysisNguyenLieuOptions { get; } = new();
    public ObservableCollection<KyThoiGianOption> KyOptions { get; } = new();
    public ObservableCollection<KyThoiGianOption> BacktestKyOptions { get; } = new();
    public ObservableCollection<NamKhaoSatOption> NamOptions { get; } = new();

    public ObservableCollection<TieuHaoNguyenLieuItem> TieuHaoItems { get; } = new();
    public ObservableCollection<MonAnTieuHaoItem> DishPopupItems { get; } = new();
    public ObservableCollection<LichSuDuBaoRow> HistoryItems { get; } = new();

    // Tab 1 Collections
    public ObservableCollection<NamTieuHaoSeries> YearSeries { get; } = new();
    public ObservableCollection<MonthlyTableHeaderCell> AnalysisMonthHeaders { get; } = new();
    public ObservableCollection<YearMonthlyRowItem> AnalysisMonthlyRows { get; } = new();
    public ObservableCollection<string> AnalysisBarYAxisTicks { get; } = new();
    public ObservableCollection<YearAvgBarItem> AnalysisYearAvgBars { get; } = new();
    public ObservableCollection<string> LevelInsights { get; } = new();
    public ObservableCollection<string> TrendInsights { get; } = new();
    public ObservableCollection<string> VolatilityInsights { get; } = new();

    // Tab 2 Chart & Table Collections
    public ObservableCollection<ForecastChartSeries> ForecastChartSeriesList { get; } = new();
    public ObservableCollection<BacktestMonthRow> BacktestRows { get; } = new();

    // =========================================================================
    // MODE & TAB PROPERTIES
    // =========================================================================

    public bool IsOverviewMode
    {
        get => _isOverviewMode;
        set
        {
            if (SetProperty(ref _isOverviewMode, value))
            {
                OnPropertyChanged(nameof(IsAnalysisMode));
            }
        }
    }

    public bool IsAnalysisMode => !_isOverviewMode;

    public bool IsForecastTab
    {
        get => _isForecastTab;
        set
        {
            if (SetProperty(ref _isForecastTab, value))
            {
                OnPropertyChanged(nameof(IsConsumptionTab));
            }
        }
    }

    public bool IsConsumptionTab => !_isForecastTab;

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    // =========================================================================
    // OVERVIEW PROPERTIES
    // =========================================================================

    public NguyenLieuFilterOption? SelectedOverviewNguyenLieuOption
    {
        get => _selectedOverviewNguyenLieuOption;
        set
        {
            if (SetProperty(ref _selectedOverviewNguyenLieuOption, value) && !_isInitializing)
            {
                _ = LoadBaoCaoTieuHaoAsync();
            }
        }
    }

    public KyThoiGianOption? SelectedKyOption
    {
        get => _selectedKyOption;
        set
        {
            if (SetProperty(ref _selectedKyOption, value))
            {
                OnPropertyChanged(nameof(ReportMonthHighlightText));
                OnPropertyChanged(nameof(PrevMonthHeaderText));
                OnPropertyChanged(nameof(PrevYearHeaderText));
                OnPropertyChanged(nameof(NextForecastHeaderText));
                if (!_isInitializing)
                {
                    _ = LoadBaoCaoTieuHaoAsync();
                }
            }
        }
    }

    private DateTime DefaultKy => SelectedKyOption?.KyThoiGian
                                  ?? KyOptions.FirstOrDefault()?.KyThoiGian
                                  ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

    public string ReportMonthHighlightText => $"Tháng {DefaultKy:MM/yyyy}";
    public string TotalIngredientsCountText => $"{TieuHaoItems.Count:D2} Nguyên liệu";
    public string PrevMonthHeaderText => $"SO VỚI THÁNG {DefaultKy.AddMonths(-1):MM/yyyy}";
    public string PrevYearHeaderText => $"SO VỚI THÁNG {DefaultKy.AddYears(-1):MM/yyyy}";
    public string NextForecastHeaderText => $"DỰ BÁO (THÁNG {DefaultKy.AddMonths(1):MM/yyyy})";

    // =========================================================================
    // ANALYSIS & FORECAST SCREEN PROPERTIES
    // =========================================================================

    public NguyenLieuFilterOption? SelectedAnalysisNguyenLieu
    {
        get => _selectedAnalysisNguyenLieu;
        set
        {
            if (SetProperty(ref _selectedAnalysisNguyenLieu, value) && !_isInitializing && value?.NguyenLieuID != null)
            {
                _ = ReloadAllAnalysisDataAsync();
            }
        }
    }

    public KyThoiGianOption? SelectedAnalysisFromKy
    {
        get => _selectedAnalysisFromKy;
        set
        {
            if (SetProperty(ref _selectedAnalysisFromKy, value) && !_isInitializing && !_isSyncingAnalysisRange && value != null)
            {
                if (_selectedAnalysisToKy != null && value.KyDate > _selectedAnalysisToKy.KyDate)
                {
                    _isSyncingAnalysisRange = true;
                    SelectedAnalysisToKy = value;
                    _isSyncingAnalysisRange = false;
                }
                if (IsAnalysisMode)
                    _ = LoadPhanTichTieuHaoAsync();
            }
        }
    }

    public KyThoiGianOption? SelectedAnalysisToKy
    {
        get => _selectedAnalysisToKy;
        set
        {
            if (SetProperty(ref _selectedAnalysisToKy, value) && !_isInitializing && !_isSyncingAnalysisRange && value != null)
            {
                if (_selectedAnalysisFromKy != null && value.KyDate < _selectedAnalysisFromKy.KyDate)
                {
                    _isSyncingAnalysisRange = true;
                    SelectedAnalysisFromKy = value;
                    _isSyncingAnalysisRange = false;
                }
                if (IsAnalysisMode)
                    _ = LoadPhanTichTieuHaoAsync();
            }
        }
    }

    public NamKhaoSatOption? SelectedNamOption
    {
        get => _selectedNamOption;
        set => SetProperty(ref _selectedNamOption, value);
    }

    // Tab 1 Dynamic Bindings
    public string AnalysisTotalTitleText { get => _analysisTotalTitleText; set => SetProperty(ref _analysisTotalTitleText, value); }
    public string AnalysisTotalValueText { get => _analysisTotalValueText; set => SetProperty(ref _analysisTotalValueText, value); }
    public string AnalysisMonthlyAvgValueText { get => _analysisMonthlyAvgValueText; set => SetProperty(ref _analysisMonthlyAvgValueText, value); }
    public string AnalysisMaxValueText { get => _analysisMaxValueText; set => SetProperty(ref _analysisMaxValueText, value); }
    public string AnalysisMaxMonthText { get => _analysisMaxMonthText; set => SetProperty(ref _analysisMaxMonthText, value); }
    public string AnalysisMinValueText { get => _analysisMinValueText; set => SetProperty(ref _analysisMinValueText, value); }
    public string AnalysisMinMonthText { get => _analysisMinMonthText; set => SetProperty(ref _analysisMinMonthText, value); }
    public string AnalysisYAxisLabelText { get => _analysisYAxisLabelText; set => SetProperty(ref _analysisYAxisLabelText, value); }
    public string AnalysisMonthlyTableTitleText { get => _analysisMonthlyTableTitleText; set => SetProperty(ref _analysisMonthlyTableTitleText, value); }

    // Tab 2 Top Cards Bindings
    public string NextPlanHeaderTitle { get => _nextPlanHeaderTitle; set => SetProperty(ref _nextPlanHeaderTitle, value); }
    public string ActiveModelNameText { get => _activeModelNameText; set => SetProperty(ref _activeModelNameText, value); }
    public string NextForecastQtyText { get => _nextForecastQtyText; set => SetProperty(ref _nextForecastQtyText, value); }
    public string CurrentStockQtyText { get => _currentStockQtyText; set => SetProperty(ref _currentStockQtyText, value); }
    public string CurrentStockSubText { get => _currentStockSubText; set => SetProperty(ref _currentStockSubText, value); }
    public string SuggestedImportQtyText { get => _suggestedImportQtyText; set => SetProperty(ref _suggestedImportQtyText, value); }
    public string SuggestedImportSubText { get => _suggestedImportSubText; set => SetProperty(ref _suggestedImportSubText, value); }
    public bool HasHsdWarning { get => _hasHsdWarning; set => SetProperty(ref _hasHsdWarning, value); }
    public string HsdWarningTitle { get => _hsdWarningTitle; set => SetProperty(ref _hsdWarningTitle, value); }
    public string HsdWarningMessage { get => _hsdWarningMessage; set => SetProperty(ref _hsdWarningMessage, value); }

    public string LastResultHeaderTitle { get => _lastResultHeaderTitle; set => SetProperty(ref _lastResultHeaderTitle, value); }
    public string LastModelNameText { get => _lastModelNameText; set => SetProperty(ref _lastModelNameText, value); }
    public string LastForecastQtyText { get => _lastForecastQtyText; set => SetProperty(ref _lastForecastQtyText, value); }
    public string LastActualQtyText { get => _lastActualQtyText; set => SetProperty(ref _lastActualQtyText, value); }
    public string LastAbsErrorText { get => _lastAbsErrorText; set => SetProperty(ref _lastAbsErrorText, value); }
    public string LastApeText { get => _lastApeText; set => SetProperty(ref _lastApeText, value); }
    public string LastConfidenceText { get => _lastConfidenceText; set => SetProperty(ref _lastConfidenceText, value); }

    // Tab 2 Backtest Range Bindings
    public KyThoiGianOption? SelectedTrainStartKy
    {
        get => _selectedTrainStartKy;
        set { if (SetProperty(ref _selectedTrainStartKy, value)) OnPropertyChanged(nameof(TrainCountLabelText)); }
    }

    public KyThoiGianOption? SelectedTrainEndKy
    {
        get => _selectedTrainEndKy;
        set { if (SetProperty(ref _selectedTrainEndKy, value)) OnPropertyChanged(nameof(TrainCountLabelText)); }
    }

    public KyThoiGianOption? SelectedTestStartKy
    {
        get => _selectedTestStartKy;
        set { if (SetProperty(ref _selectedTestStartKy, value)) OnPropertyChanged(nameof(TestCountLabelText)); }
    }

    public KyThoiGianOption? SelectedTestEndKy
    {
        get => _selectedTestEndKy;
        set { if (SetProperty(ref _selectedTestEndKy, value)) OnPropertyChanged(nameof(TestCountLabelText)); }
    }

    public string TrainCountLabelText => CountMonthsLabel(SelectedTrainStartKy?.KyDate, SelectedTrainEndKy?.KyDate);
    public string TestCountLabelText => CountMonthsLabel(SelectedTestStartKy?.KyDate, SelectedTestEndKy?.KyDate);

    /// <summary>
    /// Tính số tháng giữa hai kỳ thời gian và trả về chuỗi nhãn dạng số tháng cho khu vực kiểm thử dự báo.
    /// </summary>
    private static string CountMonthsLabel(DateTime? from, DateTime? to)
    {
        if (from == null || to == null) return "(0 tháng)";
        int diff = (to.Value.Year - from.Value.Year) * 12 + (to.Value.Month - from.Value.Month) + 1;
        return $"({Math.Max(0, diff)} tháng)";
    }

    public string ComparisonChartTitle { get => _comparisonChartTitle; set => SetProperty(ref _comparisonChartTitle, value); }
    public string ForecastUnitLabelText { get => _forecastUnitLabelText; set => SetProperty(ref _forecastUnitLabelText, value); }

    // Header tham số tối ưu cho cột SES & Holt
    public string SesParamHeaderText { get => _sesParamHeaderText; set => SetProperty(ref _sesParamHeaderText, value); }
    public string HoltParamHeaderText { get => _holtParamHeaderText; set => SetProperty(ref _holtParamHeaderText, value); }

    // 3 Model Metrics & Active Flags (1=WMA, 2=SES, 3=Holt)
    public string WmaMaeText { get => _wmaMaeText; set => SetProperty(ref _wmaMaeText, value); }
    public string WmaRmseText { get => _wmaRmseText; set => SetProperty(ref _wmaRmseText, value); }
    public string WmaMapeText { get => _wmaMapeText; set => SetProperty(ref _wmaMapeText, value); }

    public string SesMaeText { get => _sesMaeText; set => SetProperty(ref _sesMaeText, value); }
    public string SesRmseText { get => _sesRmseText; set => SetProperty(ref _sesRmseText, value); }
    public string SesMapeText { get => _sesMapeText; set => SetProperty(ref _sesMapeText, value); }

    public string HoltMaeText { get => _holtMaeText; set => SetProperty(ref _holtMaeText, value); }
    public string HoltRmseText { get => _holtRmseText; set => SetProperty(ref _holtRmseText, value); }
    public string HoltMapeText { get => _holtMapeText; set => SetProperty(ref _holtMapeText, value); }

    public bool IsWmaActive => _activePhuongPhapId == ForecastMethodHelper.WmaId;
    public bool IsSesActive => _activePhuongPhapId == ForecastMethodHelper.SesId;
    public bool IsHoltActive => _activePhuongPhapId == ForecastMethodHelper.HoltId;

    public bool IsWmaLowestMape => _optimalPhuongPhapId == ForecastMethodHelper.WmaId;
    public bool IsSesLowestMape => _optimalPhuongPhapId == ForecastMethodHelper.SesId;
    public bool IsHoltLowestMape => _optimalPhuongPhapId == ForecastMethodHelper.HoltId;

    // Popup 1 Properties
    public bool IsDishPopupOpen { get => _isDishPopupOpen; set => SetProperty(ref _isDishPopupOpen, value); }
    public string DishPopupTitle { get => _dishPopupTitle; set => SetProperty(ref _dishPopupTitle, value); }
    public string TotalSoldPortionsText { get => _totalSoldPortionsText; set => SetProperty(ref _totalSoldPortionsText, value); }
    public string TotalConsumedPopupText { get => _totalConsumedPopupText; set => SetProperty(ref _totalConsumedPopupText, value); }

    // Popup 2 Properties (History)
    public bool IsHistoryPopupOpen { get => _isHistoryPopupOpen; set => SetProperty(ref _isHistoryPopupOpen, value); }
    public string HistoryPopupTitle { get => _historyPopupTitle; set => SetProperty(ref _historyPopupTitle, value); }

    // Commands
    public ICommand OpenAnalysisViewCommand { get; }
    public ICommand BackToOverviewCommand { get; }
    public ICommand SelectSingleIngredientCommand { get; }
    public ICommand OpenIngredientForecastCommand { get; }
    public ICommand SwitchToConsumptionTabCommand { get; }
    public ICommand SwitchToForecastTabCommand { get; }
    public ICommand RefreshAnalysisCommand { get; }
    public ICommand RunBacktestCommand { get; }
    public ICommand SelectMainModelCommand { get; }
    public ICommand ToggleSeriesVisibilityCommand { get; }
    public ICommand ToggleYearSeriesVisibilityCommand { get; }
    public ICommand OpenDishPopupCommand { get; }
    public ICommand CloseDishPopupCommand { get; }
    public ICommand OpenHistoryPopupCommand { get; }
    public ICommand CloseHistoryPopupCommand { get; }

    public TieuHaoDuBaoViewModel()
    {
        _databaseService = App.Services.GetRequiredService<DatabaseService>();

        OpenAnalysisViewCommand = new RelayCommand(async _ =>
        {
            var targetId = SelectedOverviewNguyenLieuOption?.NguyenLieuID
                           ?? AnalysisNguyenLieuOptions.FirstOrDefault()?.NguyenLieuID;
            await EnterAnalysisModeAsync(targetId, openForecastTab: false);
        });

        BackToOverviewCommand = new RelayCommand(async _ =>
        {
            IsOverviewMode = true;
            await LoadBaoCaoTieuHaoAsync();
        });

        SelectSingleIngredientCommand = new RelayCommand(async param =>
        {
            if (param is TieuHaoNguyenLieuItem item)
            {
                await EnterAnalysisModeAsync(item.NguyenLieuID, openForecastTab: false);
            }
        });

        OpenIngredientForecastCommand = new RelayCommand(async param =>
        {
            if (param is TieuHaoNguyenLieuItem item)
            {
                await EnterAnalysisModeAsync(item.NguyenLieuID, openForecastTab: true);
            }
        });

        SwitchToConsumptionTabCommand = new RelayCommand(_ => IsForecastTab = false);
        SwitchToForecastTabCommand = new RelayCommand(_ => IsForecastTab = true);

        RefreshAnalysisCommand = new RelayCommand(async _ => await RefreshPeriodsAndCurrentViewAsync());

        RunBacktestCommand = new RelayCommand(async _ => await RunCustomBacktestAsync());

        SelectMainModelCommand = new RelayCommand(async param =>
        {
            if (param != null && int.TryParse(param.ToString(), out int ppId))
            {
                await SelectMainModelAsync(ppId);
            }
        });

        ToggleSeriesVisibilityCommand = new RelayCommand(param =>
        {
            if (param is ForecastChartSeries s)
            {
                s.IsVisible = !s.IsVisible;
            }
        });

        ToggleYearSeriesVisibilityCommand = new RelayCommand(param =>
        {
            if (param is NamTieuHaoSeries s)
            {
                s.IsVisible = !s.IsVisible;
            }
        });

        OpenDishPopupCommand = new RelayCommand(async param =>
        {
            if (param is TieuHaoNguyenLieuItem item)
                await OpenDishPopupAsync(item);
        });
        CloseDishPopupCommand = new RelayCommand(_ => IsDishPopupOpen = false);

        OpenHistoryPopupCommand = new RelayCommand(async _ => await OpenHistoryPopupAsync());
        CloseHistoryPopupCommand = new RelayCommand(_ => IsHistoryPopupOpen = false);

        _initializeTask = InitializeAsync();
    }

    /// <summary>
    /// Khởi tạo bộ lọc nguyên liệu, kỳ thời gian, danh sách năm và tải báo cáo tổng quan tiêu hao khi mở màn hình Tiêu hao và Dự báo.
    /// </summary>
    public async Task InitializeAsync()
    {
        await SafeExecuteAsync(async () =>
        {
            _isInitializing = true;
            IsLoading = true;

            var nlOptions = await _databaseService.GetNguyenLieuFilterOptionsAsync();
            var kyOptions = await _databaseService.GetAvailablePeriodsAsync();

            NguyenLieuOptions.Clear();
            AnalysisNguyenLieuOptions.Clear();
            foreach (var opt in nlOptions)
            {
                NguyenLieuOptions.Add(opt);
                if (opt.NguyenLieuID != null)
                    AnalysisNguyenLieuOptions.Add(opt);
            }

            KyOptions.Clear();
            foreach (var ky in kyOptions)
                KyOptions.Add(ky);

            BacktestKyOptions.Clear();
            foreach (var ky in kyOptions.OrderBy(k => k.KyDate))
                BacktestKyOptions.Add(ky);

            NamOptions.Clear();
            var years = kyOptions.Select(k => k.KyDate.Year).Distinct().OrderBy(y => y).ToList();
            foreach (var y in years)
                NamOptions.Add(new NamKhaoSatOption { Nam = y });

            try
            {
                _selectedOverviewNguyenLieuOption = NguyenLieuOptions.FirstOrDefault(x => x.NguyenLieuID == null)
                                                    ?? NguyenLieuOptions.FirstOrDefault();
                _selectedAnalysisNguyenLieu = AnalysisNguyenLieuOptions.FirstOrDefault();
                _selectedKyOption = KyOptions.FirstOrDefault();
                _selectedAnalysisFromKy = BacktestKyOptions.FirstOrDefault();
                _selectedAnalysisToKy = BacktestKyOptions.LastOrDefault();
                _selectedNamOption = NamOptions.LastOrDefault();
                _isOverviewMode = !_openForecastAfterInit;
                _isForecastTab = _openForecastAfterInit;

                OnPropertyChanged(nameof(SelectedOverviewNguyenLieuOption));
                OnPropertyChanged(nameof(SelectedAnalysisNguyenLieu));
                OnPropertyChanged(nameof(SelectedKyOption));
                OnPropertyChanged(nameof(SelectedAnalysisFromKy));
                OnPropertyChanged(nameof(SelectedAnalysisToKy));
                OnPropertyChanged(nameof(SelectedNamOption));
                OnPropertyChanged(nameof(IsOverviewMode));
                OnPropertyChanged(nameof(IsAnalysisMode));
                OnPropertyChanged(nameof(IsForecastTab));
                OnPropertyChanged(nameof(IsConsumptionTab));
                OnPropertyChanged(nameof(ReportMonthHighlightText));
                OnPropertyChanged(nameof(PrevMonthHeaderText));
                OnPropertyChanged(nameof(PrevYearHeaderText));
                OnPropertyChanged(nameof(NextForecastHeaderText));
            }
            finally
            {
                _isInitializing = false;
            }

            if (_openForecastAfterInit)
                await ReloadAllAnalysisDataAsync();
            else
                await LoadBaoCaoTieuHaoAsync();
        });
    }

    /// <summary>
    /// Chuyển màn hình Tiêu hao và Dự báo về bảng tổng quan phân tích tiêu hao như mặc định và làm mới dữ liệu kỳ hiện tại.
    /// </summary>
    public async Task OpenOverviewModeAsync()
    {
        _openForecastAfterInit = false;
        if (_initializeTask != null && !_initializeTask.IsCompleted)
        {
            await _initializeTask;
            if (!IsOverviewMode)
            {
                IsOverviewMode = true;
                IsForecastTab = false;
                await LoadBaoCaoTieuHaoAsync();
            }
            return;
        }

        IsOverviewMode = true;
        IsForecastTab = false;
        await RefreshPeriodsAndCurrentViewAsync();
    }

    /// <summary>
    /// Mở trực tiếp tab Dự báo tiêu hao và đề xuất nhập kho cho nguyên liệu đang chọn (hoặc nguyên liệu đầu tiên) từ thanh điều hướng.
    /// </summary>
    public async Task OpenForecastProposalModeAsync()
    {
        _openForecastAfterInit = true;
        if (_initializeTask != null && !_initializeTask.IsCompleted)
        {
            IsOverviewMode = false;
            IsForecastTab = true;
            await _initializeTask;
            if (IsOverviewMode || !IsForecastTab)
            {
                var initTargetId = SelectedAnalysisNguyenLieu?.NguyenLieuID
                                   ?? AnalysisNguyenLieuOptions.FirstOrDefault()?.NguyenLieuID;
                await EnterAnalysisModeAsync(initTargetId, openForecastTab: true);
            }
            return;
        }

        var targetId = SelectedAnalysisNguyenLieu?.NguyenLieuID
                       ?? AnalysisNguyenLieuOptions.FirstOrDefault()?.NguyenLieuID;
        await EnterAnalysisModeAsync(targetId, openForecastTab: true);
    }

    /// <summary>
    /// Làm mới danh sách kỳ tiêu hao (ví dụ sau khi vừa lập hóa đơn bán hàng mới) và tải lại màn hình đang mở.
    /// </summary>
    public async Task RefreshPeriodsAndCurrentViewAsync()
    {
        if (_isInitializing) return;
        await SafeExecuteAsync(async () =>
        {
            var prevKy = SelectedKyOption?.KyDate;
            var prevAnalysisFrom = SelectedAnalysisFromKy?.KyDate;
            var prevAnalysisTo = SelectedAnalysisToKy?.KyDate;
            var prevLatest = BacktestKyOptions.LastOrDefault()?.KyDate;
            var kyOptions = await _databaseService.GetAvailablePeriodsAsync();

            _isInitializing = true;
            try
            {
                KyOptions.Clear();
                foreach (var ky in kyOptions)
                    KyOptions.Add(ky);

                BacktestKyOptions.Clear();
                foreach (var ky in kyOptions.OrderBy(k => k.KyDate))
                    BacktestKyOptions.Add(ky);

                NamOptions.Clear();
                var years = kyOptions.Select(k => k.KyDate.Year).Distinct().OrderBy(y => y).ToList();
                foreach (var y in years)
                    NamOptions.Add(new NamKhaoSatOption { Nam = y });

                _selectedKyOption = (prevKy.HasValue ? KyOptions.FirstOrDefault(k => k.KyDate == prevKy.Value) : null)
                                    ?? KyOptions.FirstOrDefault();

                _selectedAnalysisFromKy = (prevAnalysisFrom.HasValue ? BacktestKyOptions.FirstOrDefault(k => k.KyDate == prevAnalysisFrom.Value) : null)
                                          ?? BacktestKyOptions.FirstOrDefault();

                // Nếu trước đó đang chọn đến kỳ mới nhất và nay có kỳ mới hơn, tự mở rộng đến kỳ mới nhất
                bool wasAtLatest = prevAnalysisTo.HasValue && prevLatest.HasValue && prevAnalysisTo.Value == prevLatest.Value;
                _selectedAnalysisToKy = (!wasAtLatest && prevAnalysisTo.HasValue
                                            ? BacktestKyOptions.FirstOrDefault(k => k.KyDate == prevAnalysisTo.Value)
                                            : null)
                                        ?? BacktestKyOptions.LastOrDefault();

                _selectedNamOption = NamOptions.LastOrDefault();

                OnPropertyChanged(nameof(SelectedKyOption));
                OnPropertyChanged(nameof(SelectedAnalysisFromKy));
                OnPropertyChanged(nameof(SelectedAnalysisToKy));
                OnPropertyChanged(nameof(SelectedNamOption));
                OnPropertyChanged(nameof(ReportMonthHighlightText));
                OnPropertyChanged(nameof(PrevMonthHeaderText));
                OnPropertyChanged(nameof(PrevYearHeaderText));
                OnPropertyChanged(nameof(NextForecastHeaderText));
            }
            finally
            {
                _isInitializing = false;
            }

            if (IsOverviewMode)
                await LoadBaoCaoTieuHaoAsync();
            else
                await ReloadAllAnalysisDataAsync();
        });
    }

    /// <summary>
    /// Chuyển từ màn hình tổng quan sang chế độ phân tích chi tiết hoặc tab dự báo cho một nguyên liệu cụ thể.
    /// </summary>
    private async Task EnterAnalysisModeAsync(int? nguyenLieuId, bool openForecastTab)
    {
        _isInitializing = true;
        try
        {
            var found = AnalysisNguyenLieuOptions.FirstOrDefault(x => x.NguyenLieuID == nguyenLieuId)
                        ?? AnalysisNguyenLieuOptions.FirstOrDefault();
            _selectedAnalysisNguyenLieu = found;
            OnPropertyChanged(nameof(SelectedAnalysisNguyenLieu));

            if (_selectedAnalysisFromKy == null)
            {
                _selectedAnalysisFromKy = BacktestKyOptions.FirstOrDefault();
                OnPropertyChanged(nameof(SelectedAnalysisFromKy));
            }
            if (_selectedAnalysisToKy == null)
            {
                _selectedAnalysisToKy = BacktestKyOptions.LastOrDefault();
                OnPropertyChanged(nameof(SelectedAnalysisToKy));
            }

            var foundYear = NamOptions.FirstOrDefault(n => n.Nam == DefaultKy.Year)
                            ?? NamOptions.LastOrDefault();
            _selectedNamOption = foundYear;
            OnPropertyChanged(nameof(SelectedNamOption));
        }
        finally
        {
            _isInitializing = false;
        }

        IsForecastTab = openForecastTab;
        IsOverviewMode = false;
        await ReloadAllAnalysisDataAsync();
    }

    /// <summary>
    /// Tải lại đồng thời dữ liệu phân tích tiêu hao theo khoảng thời gian và chi tiết dự báo của nguyên liệu đang chọn.
    /// </summary>
    private async Task ReloadAllAnalysisDataAsync()
    {
        await LoadPhanTichTieuHaoAsync();
        await LoadForecastDetailAsync(persistCustom: false, useCustomRange: false);
    }

    /// <summary>
    /// Tải bảng báo cáo tổng quan tiêu hao nguyên liệu theo kỳ thời gian và bộ lọc nguyên liệu đang chọn.
    /// </summary>
    public async Task LoadBaoCaoTieuHaoAsync()
    {
        try
        {
            IsLoading = true;
            var ky = DefaultKy;
            var nlId = SelectedOverviewNguyenLieuOption?.NguyenLieuID;

            var items = await _databaseService.GetBaoCaoTieuHaoAsync(ky, nlId);

            TieuHaoItems.Clear();
            foreach (var item in items)
                TieuHaoItems.Add(item);

            OnPropertyChanged(nameof(TotalIngredientsCountText));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error in LoadBaoCaoTieuHaoAsync: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    // =========================================================================
    // TAB 1: PHÂN TÍCH TIÊU HAO THEO KHOẢNG THỜI GIAN + NHẬN XÉT DỮ LIỆU (NhanXet.docx)
    // =========================================================================

    private static readonly Color[] YearPalette =
    {
        Color.FromRgb(0x25, 0x63, 0xEB), // 2024 - Xanh dương
        Color.FromRgb(0x16, 0xA3, 0x4A), // 2025 - Xanh lá
        Color.FromRgb(0xF9, 0x73, 0x16), // 2026 - Cam
        Color.FromRgb(0x7C, 0x3A, 0xED), // Tím
        Color.FromRgb(0xDC, 0x26, 0x26), // Đỏ
    };

    private static readonly (Color Top, Color Bottom)[] YearBarGradients =
    {
        (Color.FromRgb(0x38, 0xBD, 0xF8), Color.FromRgb(0x1D, 0x4E, 0xD8)), // Xanh dương
        (Color.FromRgb(0x4A, 0xDE, 0x80), Color.FromRgb(0x15, 0x80, 0x3D)), // Xanh lá
        (Color.FromRgb(0xFB, 0xBF, 0x24), Color.FromRgb(0xEA, 0x58, 0x0C)), // Cam
        (Color.FromRgb(0xC0, 0x84, 0xFC), Color.FromRgb(0x6D, 0x28, 0xD9)), // Tím
        (Color.FromRgb(0xFC, 0xA5, 0xA5), Color.FromRgb(0xB9, 0x1C, 0x1C)), // Đỏ
    };

    /// <summary>
    /// Đóng băng đối tượng Brush nếu có thể để tối ưu hiệu năng vẽ biểu đồ trong WPF.
    /// </summary>
    private static Brush FreezeBrush(Brush brush)
    {
        if (brush.CanFreeze) brush.Freeze();
        return brush;
    }

    /// <summary>
    /// Định dạng số lượng tiêu hao cho các thẻ KPI tổng quan trên tab Phân tích tiêu hao.
    /// </summary>
    private static string FormatKpiQty(decimal val)
    {
        if (Math.Abs(val) < 1m && val != 0m)
            return val.ToString("0.##", CultureInfo.InvariantCulture);
        return Math.Round(val, 1, MidpointRounding.AwayFromZero).ToString("N1", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Định dạng số lượng tiêu hao hiển thị trong các ô dữ liệu của bảng tiêu hao theo tháng.
    /// </summary>
    private static string FormatTableCellQty(decimal val)
    {
        if (Math.Abs(val) < 1m && val != 0m)
            return val.ToString("0.##", CultureInfo.InvariantCulture);
        return Math.Round(val, 1, MidpointRounding.AwayFromZero).ToString("0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Định dạng số lượng tiêu hao theo chuẩn văn hóa Việt Nam để chèn vào các câu nhận xét tự động.
    /// </summary>
    private static string FormatInsightQty(decimal val)
    {
        if (Math.Abs(val) < 1m && val != 0m)
            return val.ToString("0.##", ViCulture);
        return Math.Round(val, 1, MidpointRounding.AwayFromZero).ToString("N1", ViCulture);
    }

    /// <summary>
    /// Làm tròn khoảng bước trục tung thành giá trị đẹp (1, 2, 2.5, 5, 10 theo bậc 10) cho biểu đồ cột trung bình năm.
    /// </summary>
    private static double NiceBarStep(double raw)
    {
        if (raw <= 0) return 2;
        double mag = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double norm = raw / mag;
        double nice = norm <= 1 ? 1 : norm <= 2 ? 2 : norm <= 2.5 ? 2.5 : norm <= 5 ? 5 : 10;
        return nice * mag;
    }

    /// <summary>
    /// Tải dữ liệu tiêu hao theo khoảng tháng đã chọn cho nguyên liệu hiện tại và cập nhật tab Phân tích tiêu hao.
    /// </summary>
    public async Task LoadPhanTichTieuHaoAsync()
    {
        var nlId = SelectedAnalysisNguyenLieu?.NguyenLieuID ?? 0;
        if (nlId <= 0) return;

        var fromKy = SelectedAnalysisFromKy?.KyDate
                     ?? BacktestKyOptions.FirstOrDefault()?.KyDate
                     ?? new DateTime(DateTime.Today.Year, 1, 1);
        var toKy = SelectedAnalysisToKy?.KyDate
                   ?? BacktestKyOptions.LastOrDefault()?.KyDate
                   ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

        if (fromKy > toKy) (fromKy, toKy) = (toKy, fromKy);

        try
        {
            IsLoading = true;
            var data = await _databaseService.GetPhanTichTieuHaoRangeAsync(nlId, fromKy, toKy);
            ApplyPhanTichTieuHaoData(data);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error in LoadPhanTichTieuHaoAsync: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Đổ dữ liệu phân tích tiêu hao vào 4 thẻ KPI, biểu đồ đường nhiều năm, bảng số liệu 12 tháng, biểu đồ cột trung bình năm và phần nhận xét.
    /// </summary>
    private void ApplyPhanTichTieuHaoData(PhanTichTieuHaoRangeResult data)
    {
        string dvt = string.IsNullOrWhiteSpace(data.DonViKho) ? "kg" : data.DonViKho;
        var points = data.Points.OrderBy(p => p.Ky).ToList();

        AnalysisTotalTitleText = $"Tổng tiêu hao ({data.FromKy:MM/yyyy} – {data.ToKy:MM/yyyy})";
        AnalysisYAxisLabelText = $"Lượng tiêu hao ({dvt})";
        AnalysisMonthlyTableTitleText = $"Bảng số liệu tiêu hao theo tháng ({dvt})";

        var hiddenYears = YearSeries.Where(s => !s.IsVisible).Select(s => s.Nam).ToHashSet();

        YearSeries.Clear();
        AnalysisMonthHeaders.Clear();
        AnalysisMonthlyRows.Clear();
        AnalysisBarYAxisTicks.Clear();
        AnalysisYearAvgBars.Clear();
        LevelInsights.Clear();
        TrendInsights.Clear();
        VolatilityInsights.Clear();

        if (points.Count == 0)
        {
            AnalysisTotalValueText = $"0.0 {dvt}";
            AnalysisMonthlyAvgValueText = $"0.00 {dvt}";
            AnalysisMaxValueText = $"0.0 {dvt}";
            AnalysisMaxMonthText = "Chưa có dữ liệu";
            AnalysisMinValueText = $"0.0 {dvt}";
            AnalysisMinMonthText = "Chưa có dữ liệu";

            for (int m = 1; m <= 12; m++)
                AnalysisMonthHeaders.Add(new MonthlyTableHeaderCell { Month = m, IsPeakColumn = false });
            for (int i = 5; i >= 0; i--)
                AnalysisBarYAxisTicks.Add((i * 2).ToString());

            LevelInsights.Add("• Chưa có dữ liệu tiêu hao trong khoảng thời gian được chọn.");
            TrendInsights.Add("• Chưa đủ dữ liệu để phân tích xu hướng tiêu hao.");
            VolatilityInsights.Add("• Chưa có dữ liệu biến động tiêu hao trong khoảng thời gian được chọn.");
            return;
        }

        // ---------------------------------------------------------------------
        // 1. 4 THẺ KPI TỔNG QUAN
        // ---------------------------------------------------------------------
        decimal totalAll = points.Sum(p => p.SoLuong);
        decimal avgMonthlyAll = totalAll / points.Count;
        var maxPt = points.OrderByDescending(p => p.SoLuong).ThenByDescending(p => p.Ky).First();
        var minPt = points.OrderBy(p => p.SoLuong).ThenByDescending(p => p.Ky).First();
        int peakMonthNum = maxPt.Ky.Month;

        AnalysisTotalValueText = $"{FormatKpiQty(totalAll)} {dvt}";
        AnalysisMonthlyAvgValueText = $"{avgMonthlyAll.ToString("N2", CultureInfo.InvariantCulture)} {dvt}";
        AnalysisMaxValueText = $"{FormatKpiQty(maxPt.SoLuong)} {dvt}";
        AnalysisMaxMonthText = $"Tháng {maxPt.Ky:MM/yyyy}";
        AnalysisMinValueText = $"{FormatKpiQty(minPt.SoLuong)} {dvt}";
        AnalysisMinMonthText = $"Tháng {minPt.Ky:MM/yyyy}";

        // ---------------------------------------------------------------------
        // 2. NHÓM DỮ LIỆU THEO NĂM CHO BIỂU ĐỒ ĐƯỜNG, BẢNG THÁNG & BIỂU ĐỒ CỘT TB NĂM
        // ---------------------------------------------------------------------
        var groupedByYear = points
            .GroupBy(p => p.Ky.Year)
            .OrderBy(g => g.Key)
            .ToList();

        // Tiêu đề 12 cột T01..T12 (highlight cột tháng cao nhất giống mẫu T07)
        for (int m = 1; m <= 12; m++)
        {
            AnalysisMonthHeaders.Add(new MonthlyTableHeaderCell
            {
                Month = m,
                IsPeakColumn = m == peakMonthNum
            });
        }

        var yearAvgPairs = new List<(int Year, decimal Avg, int MonthCount, int ColorIdx)>();
        var yearMonthDict = new Dictionary<int, Dictionary<int, decimal>>();

        for (int i = 0; i < groupedByYear.Count; i++)
        {
            var g = groupedByYear[i];
            int year = g.Key;
            var lineColor = YearPalette[i % YearPalette.Length];
            var badgeBrush = FreezeBrush(new SolidColorBrush(lineColor));

            var values12 = new decimal?[12];
            var mDict = new Dictionary<int, decimal>();
            foreach (var pt in g)
            {
                values12[pt.Ky.Month - 1] = pt.SoLuong;
                mDict[pt.Ky.Month] = pt.SoLuong;
            }
            yearMonthDict[year] = mDict;

            // Chuỗi cho MultiLineChart
            YearSeries.Add(new NamTieuHaoSeries
            {
                Nam = year,
                DonViKho = dvt,
                LineColor = lineColor,
                Values = values12,
                IsVisible = !hiddenYears.Contains(year)
            });

            // Dòng cho Bảng số liệu tiêu hao theo tháng
            decimal yearTotal = g.Sum(x => x.SoLuong);
            int yearMonthsCount = mDict.Count;
            decimal yearAvg = yearMonthsCount > 0 ? yearTotal / yearMonthsCount : 0m;

            var rowCells = new List<MonthlyTableValueCell>(12);
            for (int m = 1; m <= 12; m++)
            {
                bool hasVal = mDict.TryGetValue(m, out var mVal);
                rowCells.Add(new MonthlyTableValueCell
                {
                    Month = m,
                    HasValue = hasVal,
                    Text = hasVal ? FormatTableCellQty(mVal) : "-",
                    IsPeakColumn = m == peakMonthNum
                });
            }

            AnalysisMonthlyRows.Add(new YearMonthlyRowItem
            {
                Nam = year,
                BadgeBrush = badgeBrush,
                AccentBrush = badgeBrush,
                MonthCells = rowCells,
                TotalText = FormatTableCellQty(yearTotal),
                AvgText = yearAvg.ToString("N2", CultureInfo.InvariantCulture)
            });

            yearAvgPairs.Add((year, yearAvg, yearMonthsCount, i));
        }

        // ---------------------------------------------------------------------
        // 3. BIỂU ĐỒ CỘT TRUNG BÌNH TIÊU HAO THEO NĂM
        // ---------------------------------------------------------------------
        double maxAvgVal = yearAvgPairs.Count > 0 ? (double)yearAvgPairs.Max(x => x.Avg) : 0.0;
        double barStep = NiceBarStep((maxAvgVal <= 0 ? 10.0 : maxAvgVal * 1.15) / 5.0);
        double barYMax = barStep * 5.0;

        for (int tickIdx = 5; tickIdx >= 0; tickIdx--)
        {
            double tv = tickIdx * barStep;
            AnalysisBarYAxisTicks.Add(Math.Abs(tv - Math.Round(tv)) < 0.01
                ? $"{Math.Round(tv):N0}"
                : $"{tv:N1}");
        }

        const double barPlotMaxHeight = 140.0;
        foreach (var (year, avgVal, mCount, cIdx) in yearAvgPairs)
        {
            var (topC, botC) = YearBarGradients[cIdx % YearBarGradients.Length];
            var grad = new LinearGradientBrush(topC, botC, new Point(0, 0), new Point(0, 1));
            grad.Freeze();

            double pxHeight = barYMax > 0
                ? Math.Max(8.0, Math.Min(barPlotMaxHeight, (double)avgVal / barYMax * barPlotMaxHeight))
                : 8.0;

            AnalysisYearAvgBars.Add(new YearAvgBarItem
            {
                Nam = year,
                AvgValue = avgVal,
                ValueLabel = $"{avgVal.ToString("N2", CultureInfo.InvariantCulture)} {dvt}",
                BarHeight = pxHeight,
                BarBrush = grad,
                ToolTipText = $"Năm {year}: Trung bình {avgVal.ToString("N2", ViCulture)} {dvt}/tháng ({mCount} tháng có dữ liệu)"
            });
        }

        // ---------------------------------------------------------------------
        // 4. NHẬN XÉT DỮ LIỆU TỰ ĐỘNG (THEO ĐÚNG QUY TẮC TRONG NhanXet.docx)
        // ---------------------------------------------------------------------
        BuildAutoInsights(points, groupedByYear, yearMonthDict, maxPt, minPt, dvt);
    }

    /// <summary>
    /// Tự động sinh các nhận xét về mức tiêu hao, xu hướng tăng giảm giữa các năm và biến động tiêu hao cho nguyên liệu đang phân tích.
    /// </summary>
    private void BuildAutoInsights(
        List<PhanTichTieuHaoPoint> points,
        List<IGrouping<int, PhanTichTieuHaoPoint>> groupedByYear,
        Dictionary<int, Dictionary<int, decimal>> yearMonthDict,
        PhanTichTieuHaoPoint maxPt,
        PhanTichTieuHaoPoint minPt,
        string dvt)
    {
        // =====================================================================
        // MỤC 1. MỨC TIÊU HAO (NhanXet.docx P1–P12)
        // =====================================================================
        foreach (var g in groupedByYear)
        {
            int year = g.Key;
            decimal totalYear = g.Sum(x => x.SoLuong);
            var months = g.Select(x => x.Ky.Month).Distinct().OrderBy(m => m).ToList();
            int mCount = months.Count;

            if (mCount == 12)
            {
                LevelInsights.Add($"• Tổng tiêu hao năm {year}: {FormatInsightQty(totalYear)} {dvt}.");
            }
            else if (mCount > 0 && months[0] == 1 && months[^1] == mCount)
            {
                LevelInsights.Add($"• Tổng tiêu hao {mCount} tháng đầu năm {year}: {FormatInsightQty(totalYear)} {dvt}.");
            }
            else if (mCount > 0)
            {
                string mSpan = mCount == 1 ? $"T{months[0]:D2}" : $"T{months[0]:D2}–T{months[^1]:D2}";
                LevelInsights.Add($"• Tổng tiêu hao {mCount} tháng năm {year} ({mSpan}): {FormatInsightQty(totalYear)} {dvt}.");
            }
        }

        // =====================================================================
        // MỤC 2. XU HƯỚNG TIÊU HAO (NhanXet.docx P13–P26)
        // So sánh cùng khoảng thời gian (các tháng giao nhau giữa các năm)
        // =====================================================================
        var years = groupedByYear.Select(g => g.Key).ToList();
        if (years.Count >= 2)
        {
            var commonMonthsSet = new HashSet<int>(yearMonthDict[years[0]].Keys);
            for (int i = 1; i < years.Count; i++)
                commonMonthsSet.IntersectWith(yearMonthDict[years[i]].Keys);

            var commonMonths = commonMonthsSet.OrderBy(m => m).ToList();

            if (commonMonths.Count > 0)
            {
                string rangeLabel = BuildMonthRangeLabel(commonMonths);
                var commonAvgs = new Dictionary<int, decimal>();

                foreach (int y in years)
                {
                    decimal sumCommon = commonMonths.Sum(m => yearMonthDict[y][m]);
                    decimal avgCommon = sumCommon / commonMonths.Count;
                    commonAvgs[y] = avgCommon;
                    TrendInsights.Add($"• Trung bình tháng {rangeLabel}/{y}: {avgCommon.ToString("N2", ViCulture)} {dvt}.");
                }

                int firstYear = years[0];
                int lastYear = years[^1];
                decimal avgFirst = commonAvgs[firstYear];
                decimal avgLast = commonAvgs[lastYear];

                if (avgFirst > 0m)
                {
                    decimal pct = Math.Round((avgLast - avgFirst) / avgFirst * 100m, 2);
                    if (pct > 0m)
                    {
                        TrendInsights.Add($"• Mức tiêu hao trung bình tăng {pct.ToString("N2", ViCulture)}% giữa năm {firstYear} và năm {lastYear}.");
                    }
                    else if (pct < 0m)
                    {
                        TrendInsights.Add($"• Mức tiêu hao trung bình giảm {Math.Abs(pct).ToString("N2", ViCulture)}% giữa năm {firstYear} và năm {lastYear}.");
                    }
                    else
                    {
                        TrendInsights.Add($"• Mức tiêu hao trung bình không thay đổi giữa năm {firstYear} và năm {lastYear}.");
                    }
                }
            }
            else
            {
                // Các năm được chọn không có tháng trùng nhau (ví dụ T11-T12/2025 và T01-T02/2026)
                var ownAvgs = new Dictionary<int, decimal>();
                foreach (int y in years)
                {
                    var yMonths = yearMonthDict[y].Keys.OrderBy(m => m).ToList();
                    decimal yAvg = yearMonthDict[y].Values.Average();
                    ownAvgs[y] = yAvg;
                    TrendInsights.Add($"• Trung bình tháng {BuildMonthRangeLabel(yMonths)}/{y}: {yAvg.ToString("N2", ViCulture)} {dvt}.");
                }

                int firstYear = years[0];
                int lastYear = years[^1];
                decimal avgFirst = ownAvgs[firstYear];
                decimal avgLast = ownAvgs[lastYear];
                if (avgFirst > 0m)
                {
                    decimal pct = Math.Round((avgLast - avgFirst) / avgFirst * 100m, 2);
                    if (pct > 0m)
                        TrendInsights.Add($"• Mức tiêu hao trung bình tăng {pct.ToString("N2", ViCulture)}% giữa năm {firstYear} và năm {lastYear}.");
                    else if (pct < 0m)
                        TrendInsights.Add($"• Mức tiêu hao trung bình giảm {Math.Abs(pct).ToString("N2", ViCulture)}% giữa năm {firstYear} và năm {lastYear}.");
                    else
                        TrendInsights.Add($"• Mức tiêu hao trung bình không thay đổi giữa năm {firstYear} và năm {lastYear}.");
                }
            }
        }
        else if (years.Count == 1)
        {
            int y = years[0];
            var yMonths = yearMonthDict[y].Keys.OrderBy(m => m).ToList();
            decimal yAvg = yearMonthDict[y].Values.Average();
            TrendInsights.Add($"• Trung bình tháng {BuildMonthRangeLabel(yMonths)}/{y}: {yAvg.ToString("N2", ViCulture)} {dvt}.");
            TrendInsights.Add("• Cần chọn khoảng thời gian từ 2 năm trở lên để so sánh tỷ lệ tăng/giảm cùng kỳ giữa các năm.");
        }

        // =====================================================================
        // MỤC 3. BIẾN ĐỘNG TIÊU HAO (NhanXet.docx P27–P50)
        // =====================================================================
        decimal diffMaxMin = maxPt.SoLuong - minPt.SoLuong;
        VolatilityInsights.Add($"• Tháng tiêu hao cao nhất: T{maxPt.Ky:MM/yyyy} – {FormatInsightQty(maxPt.SoLuong)} {dvt}.");
        VolatilityInsights.Add($"• Tháng tiêu hao thấp nhất: T{minPt.Ky:MM/yyyy} – {FormatInsightQty(minPt.SoLuong)} {dvt}.");
        VolatilityInsights.Add($"• Khoảng chênh lệch giữa hai tháng: {FormatInsightQty(diffMaxMin)} {dvt}.");

        // Tìm chuỗi tăng/giảm liên tục qua ít nhất 3 lần so sánh giữa các tháng liên tiếp
        var qualifyingRuns = new List<(DateTime StartKy, DateTime EndKy, int Direction)>();
        if (points.Count >= 4)
        {
            int curDir = 0; // -1 giảm, +1 tăng
            int runStartIdx = 0;

            for (int i = 1; i < points.Count; i++)
            {
                int stepDir = points[i].SoLuong > points[i - 1].SoLuong ? 1
                            : (points[i].SoLuong < points[i - 1].SoLuong ? -1 : 0);

                if (stepDir != 0 && stepDir == curDir)
                {
                    // Tiếp tục chuỗi tăng/giảm hiện tại
                }
                else
                {
                    // Chốt chuỗi trước đó nếu đạt tối thiểu 3 lần so sánh (end - start >= 3)
                    if (curDir != 0 && (i - 1 - runStartIdx) >= 3)
                    {
                        qualifyingRuns.Add((points[runStartIdx].Ky, points[i - 1].Ky, curDir));
                    }

                    curDir = stepDir;
                    runStartIdx = i - 1;
                }
            }

            // Kiểm tra chuỗi cuối cùng đến hết mảng
            if (curDir != 0 && (points.Count - 1 - runStartIdx) >= 3)
            {
                qualifyingRuns.Add((points[runStartIdx].Ky, points[^1].Ky, curDir));
            }
        }

        if (qualifyingRuns.Count > 0)
        {
            // Ưu tiên chuỗi xu hướng gần nhất theo thời gian (ví dụ T07/2026 -> T10/2026)
            var latestRun = qualifyingRuns[^1];
            string startStr = $"{latestRun.StartKy:MM/yyyy}";
            string endStr = $"{latestRun.EndKy:MM/yyyy}";

            if (latestRun.Direction < 0)
            {
                VolatilityInsights.Add($"• Từ tháng {startStr} đến tháng {endStr}, lượng tiêu hao có xu hướng giảm liên tục.");
            }
            else
            {
                VolatilityInsights.Add($"• Từ tháng {startStr} đến tháng {endStr}, lượng tiêu hao có xu hướng tăng liên tục.");
            }
        }
        else
        {
            VolatilityInsights.Add("• Lượng tiêu hao biến động không ổn định trong khoảng thời gian được xét.");
        }
    }

    /// <summary>
    /// Tạo nhãn hiển thị dải tháng gọn gàng (dạng T01–T06 hoặc liệt kê cách dấu phẩy) từ danh sách số tháng đã sắp xếp.
    /// </summary>
    private static string BuildMonthRangeLabel(List<int> sortedMonths)
    {
        if (sortedMonths.Count == 0) return string.Empty;
        if (sortedMonths.Count == 1) return $"T{sortedMonths[0]:D2}";
        bool contiguous = (sortedMonths[^1] - sortedMonths[0] + 1) == sortedMonths.Count;
        return contiguous
            ? $"T{sortedMonths[0]:D2}–T{sortedMonths[^1]:D2}"
            : string.Join(", ", sortedMonths.Select(m => $"T{m:D2}"));
    }

    // =========================================================================
    // TAB 2: DỰ BÁO TIÊU HAO VÀ ĐỀ XUẤT NHẬP KHO (3 MÔ HÌNH: WMA, SES, HOLT)
    // =========================================================================

    /// <summary>
    /// Tải chi tiết kết quả đánh giá và dự báo tiêu hao của 3 mô hình (WMA, SES, Holt) cho nguyên liệu đang chọn.
    /// </summary>
    private async Task LoadForecastDetailAsync(bool persistCustom, bool useCustomRange)
    {
        var nlId = SelectedAnalysisNguyenLieu?.NguyenLieuID ?? 0;
        if (nlId <= 0) return;

        try
        {
            IsLoading = true;

            DateTime? trStart = useCustomRange ? SelectedTrainStartKy?.KyDate : null;
            DateTime? trEnd = useCustomRange ? SelectedTrainEndKy?.KyDate : null;
            DateTime? teStart = useCustomRange ? SelectedTestStartKy?.KyDate : null;
            DateTime? teEnd = useCustomRange ? SelectedTestEndKy?.KyDate : null;

            var detail = await Task.Run(() => _databaseService.GetSingleIngredientForecastDetailAsync(
                nlId, trStart, trEnd, teStart, teEnd, persistCustom));

            _currentForecastDetail = detail;
            _activePhuongPhapId = detail.ActivePhuongPhapID;
            _optimalPhuongPhapId = detail.OptimalPhuongPhapID;

            if (!_isSyncingBacktestCombos)
            {
                _isSyncingBacktestCombos = true;
                try
                {
                    SelectedTrainStartKy = BacktestKyOptions.FirstOrDefault(x => x.KyDate == detail.TrainStart) ?? BacktestKyOptions.FirstOrDefault();
                    SelectedTrainEndKy = BacktestKyOptions.FirstOrDefault(x => x.KyDate == detail.TrainEnd) ?? BacktestKyOptions.FirstOrDefault();
                    SelectedTestStartKy = BacktestKyOptions.FirstOrDefault(x => x.KyDate == detail.TestStart) ?? BacktestKyOptions.LastOrDefault();
                    SelectedTestEndKy = BacktestKyOptions.FirstOrDefault(x => x.KyDate == detail.TestEnd) ?? BacktestKyOptions.LastOrDefault();
                }
                finally
                {
                    _isSyncingBacktestCombos = false;
                }
            }

            ApplyForecastDetailToBindings(detail);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error in LoadForecastDetailAsync: {ex.Message}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Kiểm tra tính hợp lệ của khoảng thời gian huấn luyện và kiểm thử rồi chạy lại backtest tùy chỉnh trên tab Dự báo.
    /// </summary>
    private async Task RunCustomBacktestAsync()
    {
        if (SelectedTrainStartKy == null || SelectedTrainEndKy == null ||
            SelectedTestStartKy == null || SelectedTestEndKy == null)
            return;

        if (SelectedTrainStartKy.KyDate > SelectedTrainEndKy.KyDate)
        {
            MessageBox.Show("Kỳ bắt đầu huấn luyện phải nhỏ hơn hoặc bằng kỳ kết thúc huấn luyện.",
                "Kiểm tra kỳ huấn luyện", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int trainMonths = (SelectedTrainEndKy.KyDate.Year - SelectedTrainStartKy.KyDate.Year) * 12
                          + (SelectedTrainEndKy.KyDate.Month - SelectedTrainStartKy.KyDate.Month) + 1;
        if (trainMonths < 3)
        {
            MessageBox.Show("Tập huấn luyện cần tối thiểu 3 tháng để khởi tạo chính xác các mô hình WMA, SES và Holt.",
                "Kiểm tra kỳ huấn luyện", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (SelectedTestStartKy.KyDate > SelectedTestEndKy.KyDate)
        {
            MessageBox.Show("Kỳ bắt đầu kiểm thử phải nhỏ hơn hoặc bằng kỳ kết thúc kiểm thử.",
                "Kiểm tra kỳ kiểm thử", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (SelectedTrainEndKy.KyDate >= SelectedTestStartKy.KyDate)
        {
            MessageBox.Show("Kỳ kết thúc huấn luyện phải đứng trước kỳ bắt đầu kiểm thử.",
                "Kiểm tra khoảng thời gian", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        await LoadForecastDetailAsync(persistCustom: true, useCustomRange: true);
    }

    /// <summary>
    /// Đặt một mô hình dự báo (WMA, SES hoặc Holt) làm mô hình chính, lưu lựa chọn xuống cơ sở dữ liệu và cập nhật giao diện dự báo.
    /// </summary>
    private async Task SelectMainModelAsync(int ppId)
    {
        if (_currentForecastDetail == null) return;
        if (!_currentForecastDetail.Models.TryGetValue(ppId, out var chosenModel)) return;

        _activePhuongPhapId = ppId;
        _currentForecastDetail.ActivePhuongPhapID = ppId;

        foreach (var kv in _currentForecastDetail.Models)
            kv.Value.LaMoHinhDuocChon = kv.Key == ppId;

        await _databaseService.SetActiveForecastModelAsync(
            _currentForecastDetail.NguyenLieuID,
            chosenModel.DanhGiaID,
            ppId,
            _currentForecastDetail.NextForecastKy,
            chosenModel.NextForecast);

        if (_currentForecastDetail.MonthRows.Count > 0 &&
            _currentForecastDetail.TestEnd == _currentForecastDetail.LatestActualKy)
        {
            var lastRow = _currentForecastDetail.MonthRows[^1];
            _currentForecastDetail.HasLastKyData = true;
            _currentForecastDetail.LastKyMethodName = chosenModel.DisplayNameWithParams;
            _currentForecastDetail.LastKyForecast = ppId switch
            {
                ForecastMethodHelper.WmaId => lastRow.Wma.Forecast,
                ForecastMethodHelper.SesId => lastRow.Ses.Forecast,
                ForecastMethodHelper.HoltId => lastRow.Holt.Forecast,
                _ => _currentForecastDetail.LastKyForecast
            };
        }

        ApplyForecastDetailToBindings(_currentForecastDetail);
    }

    /// <summary>
    /// Cập nhật toàn bộ thuộc tính hiển thị trên tab Dự báo gồm kế hoạch nhập hàng, cảnh báo HSD, kết quả kỳ gần nhất, chỉ số sai số và biểu đồ đối chiếu.
    /// </summary>
    private void ApplyForecastDetailToBindings(SingleIngredientForecastDetail d)
    {
        string dvt = d.DonViKho;

        // Card A: Kế hoạch dự báo tháng tiếp theo
        NextPlanHeaderTitle = $"KẾ HOẠCH DỰ BÁO THÁNG TIẾP THEO (THÁNG {d.NextForecastKy:MM/yyyy})";

        ModelEvalSummary? activeSum = d.Models.TryGetValue(_activePhuongPhapId, out var aSum) ? aSum : null;
        ActiveModelNameText = activeSum?.DisplayNameWithParams ?? ForecastMethodHelper.ToShortName(_activePhuongPhapId);

        decimal nextF = activeSum?.NextForecast ?? 0m;
        decimal usableStock = d.TonKhoKhaDung;
        decimal expiredStock = Math.Round(d.TonDaHetHan, 2);
        decimal suggestImport = Math.Max(0m, Math.Round(nextF - usableStock, 2));

        NextForecastQtyText = $"{nextF:N2} {dvt}";
        CurrentStockQtyText = $"{usableStock:N2} {dvt}";
        SuggestedImportQtyText = $"{suggestImport:N2} {dvt}";

        // Kiểm tra Hạn sử dụng (HSD) cho Đề xuất nhập kho: chỉ loại trừ các lô đã hết hạn (HSD < hôm nay)
        HasHsdWarning = d.TonDaHetHan > 0m;

        if (HasHsdWarning)
        {
            CurrentStockSubText = $"Tổng tồn: {d.TonKhoHienTai:N2} {dvt} | Hết hạn: {d.TonDaHetHan:N2} {dvt}";
            SuggestedImportSubText = $"Đã loại trừ {expiredStock:N2} {dvt} đã hết hạn";
            HsdWarningTitle = "CẢNH BÁO HẠN SỬ DỤNG (HSD): CÓ LÔ ĐÃ HẾT HẠN";
            HsdWarningMessage =
                $"{d.TonDaHetHan:N2} {dvt} ({d.SoLoHetHan} lô) đã hết hạn sử dụng — đã loại khỏi tồn kho khả dụng (cần lập phiếu xuất hủy).";
        }
        else
        {
            CurrentStockSubText = d.HsdGanNhat.HasValue
                ? $"Còn hạn sử dụng (HSD gần nhất: {d.HsdGanNhat.Value:dd/MM/yyyy})"
                : $"Tổng tồn sổ sách: {d.TonKhoHienTai:N2} {dvt}";

            SuggestedImportSubText = suggestImport > 0m
                ? "Tính theo tồn kho còn hạn sử dụng"
                : "Tồn kho còn hạn đủ đáp ứng kỳ tới";

            HsdWarningTitle = string.Empty;
            HsdWarningMessage = string.Empty;
        }

        // Card B: Kết quả dự báo tháng vừa rồi
        LastResultHeaderTitle = $"KẾT QUẢ DỰ BÁO THÁNG VỪA RỒI ({d.LatestActualKy:MM/yyyy})";
        if (d.HasLastKyData)
        {
            decimal err = Math.Abs(d.LastKyActual - d.LastKyForecast);
            decimal ape = d.LastKyActual > 0.001m ? Math.Round(err / d.LastKyActual * 100m, 2) : 0m;
            decimal conf = Math.Max(0m, Math.Round(100m - ape, 2));

            LastModelNameText = d.LastKyMethodName;
            LastForecastQtyText = $"{d.LastKyForecast:N2} {dvt}";
            LastActualQtyText = $"{d.LastKyActual:N2} {dvt}";
            LastAbsErrorText = $"{err:N2} {dvt}";
            LastApeText = $"{ape:N2}%";
            LastConfidenceText = $"Độ tin cậy: {conf:N2}%";
        }
        else
        {
            LastModelNameText = "--";
            LastForecastQtyText = "--";
            LastActualQtyText = $"{d.LastKyActual:N2} {dvt}";
            LastAbsErrorText = "--";
            LastApeText = "--";
            LastConfidenceText = "Độ tin cậy: --";
        }

        // Card C: Tiêu đề biểu đồ & bảng chi tiết 3 mô hình (WMA, SES, Holt)
        ComparisonChartTitle = $"Đối chiếu thực nghiệm giữa các mô hình với thực tế ({d.TestStart:MM/yyyy} – {d.TestEnd:MM/yyyy})";
        ForecastUnitLabelText = $"Đơn vị tính: {dvt}";

        BacktestRows.Clear();
        foreach (var r in d.MonthRows)
            BacktestRows.Add(r);

        if (d.Models.TryGetValue(ForecastMethodHelper.WmaId, out var mWma))
        {
            WmaMaeText = mWma.MaeText;
            WmaRmseText = mWma.RmseText;
            WmaMapeText = mWma.MapeText;
        }
        if (d.Models.TryGetValue(ForecastMethodHelper.SesId, out var mSes))
        {
            SesMaeText = mSes.MaeText;
            SesRmseText = mSes.RmseText;
            SesMapeText = mSes.MapeText;
            SesParamHeaderText = mSes.DisplayNameWithParams;
        }
        if (d.Models.TryGetValue(ForecastMethodHelper.HoltId, out var mHolt))
        {
            HoltMaeText = mHolt.MaeText;
            HoltRmseText = mHolt.RmseText;
            HoltMapeText = mHolt.MapeText;
            HoltParamHeaderText = mHolt.DisplayNameWithParams;
        }

        OnPropertyChanged(nameof(IsWmaActive));
        OnPropertyChanged(nameof(IsSesActive));
        OnPropertyChanged(nameof(IsHoltActive));
        OnPropertyChanged(nameof(IsWmaLowestMape));
        OnPropertyChanged(nameof(IsSesLowestMape));
        OnPropertyChanged(nameof(IsHoltLowestMape));

        // Dựng 4 chuỗi đường cho biểu đồ đối chiếu (Tiêu hao thực tế + WMA + SES (α) + Holt (α, β))
        var hiddenIds = ForecastChartSeriesList.Where(s => !s.IsVisible).Select(s => s.PhuongPhapID).ToHashSet();
        var labels = d.TestMonthLabels.ToArray();

        var newSeries = new List<ForecastChartSeries>
        {
            new ForecastChartSeries
            {
                PhuongPhapID = 0,
                IsActual = true,
                Name = "Tiêu hao thực tế",
                LineColor = Color.FromRgb(0xDC, 0x26, 0x26),
                Values = d.TestActualValues,
                MonthLabels = labels,
                DonViKho = dvt,
                IsVisible = !hiddenIds.Contains(0)
            }
        };

        int[] modelOrder = { ForecastMethodHelper.WmaId, ForecastMethodHelper.SesId, ForecastMethodHelper.HoltId };
        foreach (int id in modelOrder)
        {
            if (!d.Models.TryGetValue(id, out var ms)) continue;
            bool isChosen = id == _activePhuongPhapId;

            Color color = id switch
            {
                ForecastMethodHelper.WmaId => Color.FromRgb(0x16, 0xA3, 0x4A),
                ForecastMethodHelper.SesId => Color.FromRgb(0x7C, 0x3A, 0xED),
                ForecastMethodHelper.HoltId => Color.FromRgb(0xEA, 0x58, 0x0C),
                _ => Color.FromRgb(0x47, 0x55, 0x69)
            };

            newSeries.Add(new ForecastChartSeries
            {
                PhuongPhapID = id,
                IsActual = false,
                IsSelectedModel = isChosen,
                Name = ms.DisplayNameWithParams,
                LineColor = color,
                Values = ms.TestPredictions,
                MonthLabels = labels,
                DonViKho = dvt,
                IsVisible = !hiddenIds.Contains(id)
            });
        }

        ForecastChartSeriesList.Clear();
        foreach (var s in newSeries)
            ForecastChartSeriesList.Add(s);
    }

    // =========================================================================
    // POPUPS (MÓN ĂN BÁN RA & LỊCH SỬ DỰ BÁO)
    // =========================================================================

    /// <summary>
    /// Tải danh sách món ăn đã bán có sử dụng nguyên liệu được chọn trong kỳ và mở popup chi tiết món ăn bán ra.
    /// </summary>
    private async Task OpenDishPopupAsync(TieuHaoNguyenLieuItem item)
    {
        try
        {
            var ky = DefaultKy;
            DishPopupTitle = $"Danh Sách Món Ăn Bán Ra - [{item.MaNguyenLieu} - {item.TenNguyenLieu}]";

            var details = await _databaseService.GetMonAnDaBanTheoNguyenLieuAsync(
                item.NguyenLieuID, item.DonViKho, ky);

            DishPopupItems.Clear();
            int totalSold = 0;
            double totalConsumed = 0;

            foreach (var d in details)
            {
                DishPopupItems.Add(d);
                totalSold += d.SoLuongDaBan;
                totalConsumed += (double)d.TongTieuHaoKho;
            }

            TotalSoldPortionsText = $"{totalSold} phần/bánh";
            TotalConsumedPopupText = $"{totalConsumed:N2} {item.DonViKho}";
            IsDishPopupOpen = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error in OpenDishPopupAsync: {ex.Message}");
        }
    }

    /// <summary>
    /// Tải lịch sử các lần dự báo tiêu hao của nguyên liệu đang phân tích và mở popup Lịch sử dự báo.
    /// </summary>
    private async Task OpenHistoryPopupAsync()
    {
        if (_currentForecastDetail == null) return;
        try
        {
            var d = _currentForecastDetail;
            HistoryPopupTitle = $"LỊCH SỬ DỰ BÁO TIÊU HAO NGUYÊN LIỆU ({d.MaNguyenLieu} - {d.TenNguyenLieu.ToUpperInvariant()})";

            var rows = await _databaseService.GetLichSuDuBaoAsync(d.NguyenLieuID, d.DonViKho);
            HistoryItems.Clear();
            foreach (var r in rows)
                HistoryItems.Add(r);

            IsHistoryPopupOpen = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error in OpenHistoryPopupAsync: {ex.Message}");
        }
    }
}
