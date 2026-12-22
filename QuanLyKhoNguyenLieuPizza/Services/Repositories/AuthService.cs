using System.Text;
using System.Globalization;
using Microsoft.Data.SqlClient;
using System.Data;
using QuanLyKhoNguyenLieuPizza.Helpers;
using QuanLyKhoNguyenLieuPizza.Models;

namespace QuanLyKhoNguyenLieuPizza.Services.Repositories;

public class AuthService : DatabaseContext
{
    public AuthService(string connectionString) : base(connectionString) { }

    /// <summary>
    /// Xác thực thông tin đăng nhập, kiểm tra trạng thái tài khoản cùng nhân viên và tự động nâng cấp mật khẩu cũ sang chuẩn băm PBKDF2-SHA256 cho màn hình Đăng nhập.
    /// </summary>
    public async Task<TaiKhoan?> AuthenticateAsync(string username, string password)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            var sql = @"SELECT tk.TaiKhoanID, tk.NhanVienID, tk.Username, tk.Password, tk.TrangThai,
                              nv.NhanVienID, nv.HoTen, nv.HinhAnh, nv.NgaySinh, nv.DiaChi, nv.SDT, nv.Email, nv.ChucVuID, nv.TrangThai,
                              cv.TenChucVu
                       FROM TaiKhoan tk
                       LEFT JOIN NhanVien nv ON tk.NhanVienID = nv.NhanVienID
                       LEFT JOIN ChucVu cv ON nv.ChucVuID = cv.ChucVuID
                       WHERE tk.Username = @Username";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Username", username);

            using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                var storedPassword = reader.IsDBNull(3) ? string.Empty : reader.GetString(3);
                if (!PasswordHasher.Verify(password, storedPassword, out bool needsRehash))
                {
                    return null;
                }

                var tkTrangThai = reader.GetBoolean(4);
                if (!tkTrangThai)
                {
                    throw new Exception("Tài khoản này đã bị khóa!");
                }

                if (!reader.IsDBNull(13))
                {
                    var nvTrangThai = reader.GetBoolean(13);
                    if (!nvTrangThai)
                    {
                        throw new Exception("Tài khoản của nhân viên đã nghỉ việc không được phép truy cập vào hệ thống!");
                    }
                }

                var taiKhoan = new TaiKhoan
                {
                    TaiKhoanID = reader.GetInt32(0),
                    NhanVienID = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                    Username = reader.GetString(2),
                    Password = string.Empty, // Không giữ mật khẩu trong bộ nhớ phiên
                    TrangThai = reader.GetBoolean(4)
                };

                if (!reader.IsDBNull(5))
                {
                    taiKhoan.NhanVien = new NhanVien
                    {
                        NhanVienID = reader.GetInt32(5),
                        HoTen = reader.GetString(6),
                        HinhAnh = reader.IsDBNull(7) ? null : reader.GetString(7),
                        NgaySinh = reader.IsDBNull(8) ? null : reader.GetDateTime(8),
                        DiaChi = reader.IsDBNull(9) ? null : reader.GetString(9),
                        SDT = reader.IsDBNull(10) ? null : reader.GetString(10),
                        Email = reader.IsDBNull(11) ? null : reader.GetString(11),
                        ChucVuID = reader.IsDBNull(12) ? null : reader.GetInt32(12),
                        TrangThai = reader.GetBoolean(13)
                    };

                    if (!reader.IsDBNull(14))
                    {
                        taiKhoan.NhanVien.ChucVu = new ChucVu
                        {
                            TenChucVu = reader.GetString(14)
                        };
                    }
                }

                reader.Close();

                // Tự động nâng cấp mật khẩu plaintext cũ sang PBKDF2-SHA256
                if (needsRehash)
                {
                    try
                    {
                        var upgradedHash = PasswordHasher.Hash(password);
                        using var upCmd = new SqlCommand(
                            "UPDATE TaiKhoan SET Password = @Password WHERE TaiKhoanID = @TaiKhoanID", conn);
                        upCmd.Parameters.AddWithValue("@Password", upgradedHash);
                        upCmd.Parameters.AddWithValue("@TaiKhoanID", taiKhoan.TaiKhoanID);
                        await upCmd.ExecuteNonQueryAsync();
                    }
                    catch (Exception upEx)
                    {
                        App.LogToFile($"Password rehash upgrade failed for TaiKhoanID={taiKhoan.TaiKhoanID}: {upEx.Message}");
                    }
                }

                return taiKhoan;
            }
        }
        catch (SqlException sqlEx)
        {
            throw new Exception($"Lỗi kết nối database: {sqlEx.Message}", sqlEx);
        }
        catch (Exception ex) {
            if (ex.Message.Contains("Tài khoản")) throw;
            throw new Exception($"Lỗi xác thực: {ex.Message}", ex);
        }

        return null;
    }

    /// <summary>
    /// Lấy danh sách tất cả chức vụ từ cơ sở dữ liệu phục vụ lựa chọn chức vụ tại màn hình Xác minh thông tin quên mật khẩu.
    /// </summary>
    public async Task<List<ChucVu>> GetChucVusAsync() =>
        await ExecuteQueryListAsync("SELECT ChucVuID, TenChucVu FROM ChucVu",
            r => new ChucVu { ChucVuID = r.GetInt32(0), TenChucVu = r.GetString(1) });

    /// <summary>
    /// Đối chiếu email, họ tên chuẩn hóa, ngày sinh và chức vụ của nhân viên đang hoạt động cho quy trình Quên mật khẩu tại màn hình Xác minh thông tin.
    /// </summary>
    public async Task<NhanVien?> VerifyUserInfoAsync(string email, string hoTen, DateTime ngaySinh, int chucVuId)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            // Xác thực nới lỏng: Tìm người dùng theo Email trước (độc nhất), sau đó xác minh thông tin khác trong bộ nhớ
            // Điều này xử lý các vấn đề về phân biệt chữ hoa/thường, khoảng trắng, định dạng ngày, v.v.
            var sql = @"SELECT NhanVienID, HoTen, Email, ChucVuID, NgaySinh
                        FROM NhanVien
                        WHERE Email = @Email AND TrangThai = 1";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Email", email ?? string.Empty);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                var dbNhanVienID = reader.GetInt32(0);
                var dbHoTen = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                var dbEmail = reader.GetString(2);
                var dbChucVuID = reader.IsDBNull(3) ? 0 : reader.GetInt32(3);
                var dbNgaySinh = reader.IsDBNull(4) ? (DateTime?)null : reader.GetDateTime(4);

                // Xác thực tên (Không phân biệt hoa/thường, bỏ TẤT CẢ khoảng trắng, bỏ dấu)
                string Normalize(string s)
                {
                    if (string.IsNullOrEmpty(s)) return string.Empty;

                    // Bỏ dấu
                    var normalized = s.Normalize(NormalizationForm.FormD);
                    var builder = new StringBuilder();
                    foreach (var c in normalized)
                    {
                        if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                        {
                            builder.Append(c);
                        }
                    }
                    var withoutAccents = builder.ToString().Normalize(NormalizationForm.FormC);

                    // Bỏ khoảng trắng và chuyển chữ thường
                    return withoutAccents.Replace(" ", "").ToLower();
                }

                if (Normalize(dbHoTen) != Normalize(hoTen))
                {
                    return null;
                }

                // Xác thực ngày sinh (Chỉ phần ngày)
                if (dbNgaySinh?.Date != ngaySinh.Date)
                {
                    return null;
                }

                // Xác thực chức vụ
                if (dbChucVuID != chucVuId)
                {
                    return null;
                }

                return new NhanVien
                {
                    NhanVienID = dbNhanVienID,
                    HoTen = dbHoTen,
                    Email = dbEmail,
                    ChucVuID = dbChucVuID,
                    NgaySinh = dbNgaySinh
                };
            }
        }
        catch {
            throw;
        }
        return null; // Không tìm thấy
    }

    /// <summary>
    /// Băm mật khẩu mới theo chuẩn PBKDF2-SHA256 và cập nhật mật khẩu tài khoản theo email nhân viên đang hoạt động cho màn hình Đổi mật khẩu.
    /// </summary>
    public async Task<bool> ChangePasswordAsync(string email, string newPassword)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            // Cập nhật mật khẩu đã băm PBKDF2-SHA256 cho người dùng đang hoạt động liên kết với email này
            var hashedPassword = PasswordHasher.IsHashed(newPassword)
                ? newPassword
                : PasswordHasher.Hash(newPassword);

            var sql = @"UPDATE tk
                        SET tk.Password = @Password
                        FROM TaiKhoan tk
                        INNER JOIN NhanVien nv ON tk.NhanVienID = nv.NhanVienID
                        WHERE nv.Email = @Email AND nv.TrangThai = 1";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Password", hashedPassword);
            cmd.Parameters.AddWithValue("@Email", email);

            int rows = await cmd.ExecuteNonQueryAsync();
            return rows > 0;
        }
        catch {
            throw;
        }
    }
}
