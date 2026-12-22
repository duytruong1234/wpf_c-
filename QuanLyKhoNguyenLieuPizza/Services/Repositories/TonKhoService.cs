using System.Text;
using System.Globalization;
using Microsoft.Data.SqlClient;
using System.Data;
using QuanLyKhoNguyenLieuPizza.Models;

namespace QuanLyKhoNguyenLieuPizza.Services.Repositories;

public class TonKhoService : DatabaseContext
{
    public TonKhoService(string connectionString) : base(connectionString) { }

    /// <summary>
    /// Truy vấn danh sách tồn kho của toàn bộ nguyên liệu đang hoạt động kèm đơn vị lưu tồn kho và hệ số chuẩn cho trang Quản lý tồn kho và Tổng quan.
    /// </summary>
    public async Task<List<TonKho>> GetTonKhosAsync()
    {
        var result = new List<TonKho>();

        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            // Ưu tiên DonViID từ TonKho, fallback về NguyenLieu.DonViID
            // Lấy thêm HeSoChuan để quy đổi ngược cho tính MucDoTonKho
            var sql = @"SELECT ISNULL(tk.TonKhoID, 0), nl.NguyenLieuID,
                              ISNULL(tk.SoLuongTon, 0), ISNULL(tk.NgayCapNhat, GETDATE()),
                              nl.TenNguyenLieu, nl.HinhAnh,
                              COALESCE(dvTk.TenDonVi, dv.TenDonVi) AS TenDonVi,
                              nl.MaNguyenLieu,
                              tk.DonViID AS TonKhoDonViID,
                              ISNULL(qdc.HeSo, 1) AS HeSoChuan
                       FROM NguyenLieu nl
                       LEFT JOIN TonKho tk ON nl.NguyenLieuID = tk.NguyenLieuID
                       LEFT JOIN DonViTinh dv ON nl.DonViID = dv.DonViID
                       LEFT JOIN DonViTinh dvTk ON tk.DonViID = dvTk.DonViID
                       OUTER APPLY (
                           SELECT TOP 1 qd.HeSo
                           FROM QuyDoiDonVi qd
                           WHERE qd.NguyenLieuID = nl.NguyenLieuID AND qd.LaDonViChuan = 1
                       ) qdc
                       WHERE nl.TrangThai = 1
                       ORDER BY nl.NguyenLieuID ASC";

            using var cmd = new SqlCommand(sql, conn);
            using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var tk = new TonKho
                {
                    TonKhoID = reader.GetInt32(0),
                    NguyenLieuID = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                    SoLuongTon = reader.GetDecimal(2),
                    NgayCapNhat = reader.GetDateTime(3),
                    DonViID = reader.IsDBNull(8) ? null : reader.GetInt32(8),
                    HeSoChuan = reader.GetDecimal(9),
                    NguyenLieu = new NguyenLieu
                    {
                        TenNguyenLieu = reader.GetString(4),
                        HinhAnh = reader.IsDBNull(5) ? null : reader.GetString(5),
                        DonViTinh = reader.IsDBNull(6) ? null : new DonViTinh { TenDonVi = reader.GetString(6) },
                        MaNguyenLieu = reader.IsDBNull(7) ? null : reader.GetString(7)
                    }
                };

                result.Add(tk);
            }
        }
        catch { }

        return result;
    }
}
