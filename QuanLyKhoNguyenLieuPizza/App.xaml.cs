using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using Microsoft.Extensions.DependencyInjection;
using QuanLyKhoNguyenLieuPizza.Core.Interfaces;
using QuanLyKhoNguyenLieuPizza.Services;
using QuanLyKhoNguyenLieuPizza.ViewModels;
using QuanLyKhoNguyenLieuPizza.Views;

namespace QuanLyKhoNguyenLieuPizza
{
    /// <summary>
    /// Logic tương tác cho App.xaml
    /// </summary>
    public partial class App : Application
    {
        private static readonly string CrashLogPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "crash.log");

        /// <summary>
        /// DI Container — truy cập toàn cục qua App.Services
        /// </summary>
        public static IServiceProvider Services { get; private set; } = null!;

        public static void LogToFile(string message)
        {
            try
            {
                File.AppendAllText(CrashLogPath,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}");
            }
            catch { }
        }

        private static IServiceProvider ConfigureServices()
        {
            var services = new ServiceCollection();

            // ── Core Services (Singleton) ──
            services.AddSingleton<DatabaseService>();
            services.AddSingleton<IDatabaseService>(sp => sp.GetRequiredService<DatabaseService>());
            services.AddSingleton<IEmailService, EmailService>();
            services.AddSingleton<ExpiryNotificationService>();

            // ── ViewModels (Transient — mỗi lần resolve tạo instance mới) ──
            services.AddTransient<LoginViewModel>();
            services.AddTransient<VerifyInfoViewModel>();
            services.AddTransient<ChangePasswordViewModel>();
            services.AddTransient<DashboardViewModel>();
            services.AddTransient<TonKhoViewModel>();
            services.AddTransient<PhieuNhapViewModel>();
            services.AddTransient<PhieuXuatViewModel>();
            services.AddTransient<NhaCungCapViewModel>();
            services.AddTransient<NhanVienViewModel>();
            services.AddTransient<BanHangViewModel>();
            services.AddTransient<DonHangViewModel>();
            services.AddTransient<NguyenLieuViewModel>();
            services.AddTransient<LoaiNguyenLieuViewModel>();
            services.AddTransient<QuyDoiDonViViewModel>();
            services.AddTransient<PizzaViewModel>();
            services.AddTransient<QuyDinhViewModel>();
            services.AddTransient<ProfileViewModel>();
            services.AddTransient<TieuHaoDuBaoViewModel>();

            return services.BuildServiceProvider();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Đăng ký bắt ngoại lệ toàn cục NGAY ĐẦU OnStartup trước mọi thao tác DB/async
            DispatcherUnhandledException += (s, args) =>
            {
                LogToFile($"DISPATCHER EXCEPTION: {args.Exception}");
                MessageBox.Show(
                    $"Đã xảy ra lỗi:\n{args.Exception.Message}\n\nChi tiết đã được ghi vào crash.log.",
                    "Lỗi ứng dụng",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                args.Handled = true;
            };

            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                var ex = args.ExceptionObject as Exception;
                LogToFile($"DOMAIN EXCEPTION: {ex}");
            };

            TaskScheduler.UnobservedTaskException += (s, args) =>
            {
                LogToFile($"TASK EXCEPTION: {args.Exception}");
                args.SetObserved();
            };

            try
            {
                // Khởi tạo DI Container
                Services = ConfigureServices();

                // Tự động tạo Database nếu chưa tồn tại (lần đầu chạy trên máy mới)
                await DatabaseInitializer.EnsureDatabaseCreatedAsync();

                // Auto-migration: Đảm bảo cột ChuKySo và schema chuẩn tồn tại
                var dbService = Services.GetRequiredService<DatabaseService>();
                await dbService.EnsureChuKySoColumnsAsync();

                // Migrate hình ảnh cũ sang AppData nếu cần
                Helpers.ImageStorageHelper.MigrateImagesFromBaseDirectory();

                // Đặt định dạng ngày tháng theo Việt Nam (dd/MM/yyyy)
                var culture = new CultureInfo("vi-VN");
                Thread.CurrentThread.CurrentCulture = culture;
                Thread.CurrentThread.CurrentUICulture = culture;
                FrameworkElement.LanguageProperty.OverrideMetadata(
                    typeof(FrameworkElement),
                    new FrameworkPropertyMetadata(
                        XmlLanguage.GetLanguage(culture.IetfLanguageTag)));

                LogToFile("=== App Started ===");

                // Hiển thị màn hình khởi động
                var splash = new SplashWindow();
                splash.Show();

                // Đợi màn hình khởi động hiển thị (và khởi tạo bất đồng bộ)
                await splash.WaitAndCloseAsync();
                splash.Close();

                // Mở cửa sổ chính
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                var mainWindow = new MainWindow();
                try
                {
                    mainWindow.Icon = new System.Windows.Media.Imaging.BitmapImage(
                        new Uri("pack://application:,,,/Resources/Images/app.ico", UriKind.Absolute));
                }
                catch
                {
                    // Không tìm thấy tài nguyên icon - tiếp tục với icon mặc định
                }
                MainWindow = mainWindow;
                mainWindow.Show();
            }
            catch (Exception ex)
            {
                LogToFile($"STARTUP EXCEPTION: {ex}");
                MessageBox.Show(
                    $"Không thể khởi động ứng dụng:\n{ex.Message}\n\nVui lòng kiểm tra SQL Server và cấu hình kết nối.",
                    "Lỗi khởi động",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Shutdown(1);
            }
        }
    }
}
