using System.IO;
using System.Text.Json;

namespace QuanLyKhoNguyenLieuPizza.Services;

/// <summary>
/// Dịch vụ đọc cấu hình từ appsettings.json
/// </summary>
public class ConfigurationService
{
    private static ConfigurationService? _instance;
    private readonly Dictionary<string, string> _connectionStrings = new();
    private readonly Dictionary<string, string> _appSettings = new();

    public static ConfigurationService Instance => _instance ??= new ConfigurationService();

    private ConfigurationService()
    {
        LoadConfiguration();
    }

    private void LoadConfiguration()
    {
        try
        {
            var configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");

            if (!File.Exists(configPath))
            {
                // Thử đường dẫn phát triển
                configPath = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
            }

            if (File.Exists(configPath))
            {
                MergeJsonFile(configPath);
            }
            else
            {
                // Đặt chuỗi kết nối mặc định
                _connectionStrings["DefaultConnection"] = "Server=localhost;Database=QLKNL_PIZZA;Trusted_Connection=True;TrustServerCertificate=True;";
            }

            // Ghi đè cấu hình bí mật cục bộ (không commit lên Git) nếu tồn tại
            var localCandidates = new[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.local.json"),
                Path.Combine(Directory.GetCurrentDirectory(), "appsettings.local.json"),
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "QuanLyKhoNguyenLieuPizza",
                    "appsettings.local.json")
            };

            foreach (var localPath in localCandidates)
            {
                if (File.Exists(localPath))
                {
                    MergeJsonFile(localPath);
                }
            }
        }
        catch (Exception ex)
        {
            App.LogToFile($"ConfigurationService.LoadConfiguration error: {ex.Message}");
        }
    }

    private void MergeJsonFile(string path)
    {
        var json = File.ReadAllText(path);
        var config = JsonSerializer.Deserialize<JsonElement>(json);

        // Tải ConnectionStrings
        if (config.TryGetProperty("ConnectionStrings", out var connStrings))
        {
            foreach (var prop in connStrings.EnumerateObject())
            {
                var val = prop.Value.GetString();
                if (!string.IsNullOrWhiteSpace(val))
                    _connectionStrings[prop.Name] = val;
            }
        }

        // Tải AppSettings
        if (config.TryGetProperty("AppSettings", out var appSettings))
        {
            foreach (var prop in appSettings.EnumerateObject())
            {
                var val = prop.Value.GetString();
                if (!string.IsNullOrWhiteSpace(val))
                    _appSettings[prop.Name] = val;
            }
        }
    }

    public string GetConnectionString(string name = "DefaultConnection")
    {
        return _connectionStrings.TryGetValue(name, out var value) ? value : string.Empty;
    }

    public string GetAppSetting(string key)
    {
        return _appSettings.TryGetValue(key, out var value) ? value : string.Empty;
    }
}
