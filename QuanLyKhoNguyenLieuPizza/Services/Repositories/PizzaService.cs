using System.Text;
using System.Globalization;
using Microsoft.Data.SqlClient;
using System.Data;
using QuanLyKhoNguyenLieuPizza.Models;

namespace QuanLyKhoNguyenLieuPizza.Services.Repositories;

public class PizzaService : DatabaseContext
{
    public PizzaService(string connectionString) : base(connectionString) { }

    /// <summary>
    /// Lấy danh sách tất cả loại hàng hóa phục vụ phân loại thực đơn trên trang Quản lý Pizza và Bán hàng.
    /// </summary>
    public async Task<List<LoaiHangHoa>> GetLoaiHangHoasAsync()
    {
        var result = new List<LoaiHangHoa>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("SELECT LoaiHangHoaID, TenLoaiHangHoa FROM LoaiHangHoa", conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(new LoaiHangHoa
                {
                    LoaiHangHoaID = reader.GetString(0),
                    TenLoaiHangHoa = reader.IsDBNull(1) ? null : reader.GetString(1)
                });
            }
        }
        catch { }
        return result;
    }

    /// <summary>
    /// Lấy danh sách món Pizza kèm kích thước, giá bán, đơn vị tính và loại hàng hóa cho trang Quản lý Pizza.
    /// </summary>
    public async Task<List<Pizza>> GetPizzasAsync()
    {
        var result = new List<Pizza>();

        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT hh.MaHangHoa, ISNULL(hh.TenHangHoa, '') AS TenPizza,
                               hh.HinhAnh, gts.SizeID,
                               ISNULL(ds.TenSize, gts.SizeID) AS KichThuoc,
                               ISNULL(gts.GiaBan, 0) AS GiaBan,
                               ISNULL(hh.TinhTrang, 1) AS TinhTrang,
                               hh.LoaiHangHoaID, lhh.TenLoaiHangHoa,
                               hh.DonViID, dvt.TenDonVi
                        FROM HangHoa hh
                        LEFT JOIN GiaTheo_Size gts ON hh.MaHangHoa = gts.MaHangHoa
                        LEFT JOIN DoanhMuc_Size ds ON gts.SizeID = ds.SizeID
                        LEFT JOIN LoaiHangHoa lhh ON hh.LoaiHangHoaID = lhh.LoaiHangHoaID
                        LEFT JOIN DonViTinh dvt ON hh.DonViID = dvt.DonViID";
            using var cmd = new SqlCommand(sql, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(new Pizza
                {
                    PizzaID = 0,
                    MaPizza = reader.GetString(0),
                    TenPizza = reader.GetString(1),
                    HinhAnh = reader.IsDBNull(2) ? null : reader.GetString(2),
                    SizeID = reader.IsDBNull(3) ? null : reader.GetString(3),
                    KichThuoc = reader.IsDBNull(4) ? "M" : reader.GetString(4),
                    GiaBan = reader.GetDecimal(5),
                    TrangThai = !reader.IsDBNull(6) && Convert.ToBoolean(reader.GetValue(6)),
                    LoaiHangHoaID = reader.IsDBNull(7) ? null : reader.GetString(7),
                    LoaiMonAn = reader.IsDBNull(8) ? null : reader.GetString(8),
                    DonViID = reader.IsDBNull(9) ? null : reader.GetInt32(9),
                    TenDonVi = reader.IsDBNull(10) ? null : reader.GetString(10)
                });
            }
        }
        catch { }

        return result;
    }

    /// <summary>
    /// Trả về null do schema hiện tại quản lý thực đơn qua bảng HangHoa thay vì bảng Pizza theo ID số nguyên.
    /// </summary>
    public async Task<Pizza?> GetPizzaByIdAsync(int pizzaId)
    {
        // Không sử dụng với schema dựa trên HàngHóa (không có bảng Pizza)
        return null;
    }

    /// <summary>
    /// Kiểm tra mã hàng hóa Pizza đã tồn tại trong bảng HangHoa hay chưa khi thêm mới trên trang Quản lý Pizza.
    /// </summary>
    public async Task<bool> CheckMaPizzaExistAsync(string maPizza)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("SELECT COUNT(1) FROM HangHoa WHERE MaHangHoa = @Ma", conn);
            cmd.Parameters.AddWithValue("@Ma", maPizza);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }
        catch { return false; }
    }

    /// <summary>
    /// Thêm mới hoặc cập nhật thông tin món Pizza trong bảng HangHoa cùng giá bán theo kích thước trong GiaTheo_Size cho trang Quản lý Pizza.
    /// </summary>
    public async Task<bool> SavePizzaAsync(Pizza pizza)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            if (string.IsNullOrEmpty(pizza.MaPizza))
                return false;

            // Kiểm tra nếu HàngHóa đã tồn tại
            using var checkCmd = new SqlCommand("SELECT COUNT(1) FROM HangHoa WHERE MaHangHoa = @Ma", conn);
            checkCmd.Parameters.AddWithValue("@Ma", pizza.MaPizza);
            var exists = Convert.ToInt32(await checkCmd.ExecuteScalarAsync()) > 0;

            if (exists)
            {
                // Cập nhật Hàng hóa
                using var cmdHH = new SqlCommand(
                    @"UPDATE HangHoa SET TenHangHoa=@Ten, HinhAnh=@Anh, TinhTrang=@TT, LoaiHangHoaID=@Loai, DonViID=@DVT WHERE MaHangHoa=@Ma", conn);
                cmdHH.Parameters.AddWithValue("@Ma", pizza.MaPizza);
                cmdHH.Parameters.AddWithValue("@Ten", pizza.TenPizza);
                cmdHH.Parameters.AddWithValue("@Anh", (object?)pizza.HinhAnh ?? DBNull.Value);
                cmdHH.Parameters.AddWithValue("@TT", pizza.TrangThai);
                cmdHH.Parameters.AddWithValue("@Loai", (object?)pizza.LoaiHangHoaID ?? DBNull.Value);
                cmdHH.Parameters.AddWithValue("@DVT", (object?)pizza.DonViID ?? DBNull.Value);
                await cmdHH.ExecuteNonQueryAsync();
            }
            else
            {
                // INSERT HangHoa
                using var cmdHH = new SqlCommand(
                    @"INSERT INTO HangHoa (MaHangHoa, TenHangHoa, HinhAnh, TinhTrang, LoaiHangHoaID, DonViID) VALUES (@Ma, @Ten, @Anh, @TT, @Loai, @DVT)", conn);
                cmdHH.Parameters.AddWithValue("@Ma", pizza.MaPizza);
                cmdHH.Parameters.AddWithValue("@Ten", pizza.TenPizza);
                cmdHH.Parameters.AddWithValue("@Anh", (object?)pizza.HinhAnh ?? DBNull.Value);
                cmdHH.Parameters.AddWithValue("@TT", pizza.TrangThai);
                cmdHH.Parameters.AddWithValue("@Loai", (object?)pizza.LoaiHangHoaID ?? DBNull.Value);
                cmdHH.Parameters.AddWithValue("@DVT", (object?)pizza.DonViID ?? DBNull.Value);
                await cmdHH.ExecuteNonQueryAsync();
            }

            // Resolve SizeID from KichThuoc if not set
            var sizeId = pizza.SizeID;
            if (string.IsNullOrEmpty(sizeId))
            {
                using var sizeCmd = new SqlCommand(
                    "SELECT TOP 1 SizeID FROM DoanhMuc_Size WHERE TenSize = @K OR SizeID = @K", conn);
                sizeCmd.Parameters.AddWithValue("@K", pizza.KichThuoc);
                var sizeResult = await sizeCmd.ExecuteScalarAsync();
                sizeId = sizeResult?.ToString();
            }

            if (!string.IsNullOrEmpty(sizeId))
            {
                // UPSERT GiaTheo_Size
                using var checkSize = new SqlCommand(
                    "SELECT COUNT(1) FROM GiaTheo_Size WHERE MaHangHoa=@Ma AND SizeID=@S", conn);
                checkSize.Parameters.AddWithValue("@Ma", pizza.MaPizza);
                checkSize.Parameters.AddWithValue("@S", sizeId);
                var sizeExists = Convert.ToInt32(await checkSize.ExecuteScalarAsync()) > 0;

                if (sizeExists)
                {
                    using var cmdGia = new SqlCommand(
                        "UPDATE GiaTheo_Size SET GiaBan=@Gia WHERE MaHangHoa=@Ma AND SizeID=@S", conn);
                    cmdGia.Parameters.AddWithValue("@Ma", pizza.MaPizza);
                    cmdGia.Parameters.AddWithValue("@S", sizeId);
                    cmdGia.Parameters.AddWithValue("@Gia", pizza.GiaBan);
                    await cmdGia.ExecuteNonQueryAsync();
                }
                else
                {
                    using var cmdGia = new SqlCommand(
                        "INSERT INTO GiaTheo_Size (MaHangHoa, SizeID, GiaBan) VALUES (@Ma, @S, @Gia)", conn);
                    cmdGia.Parameters.AddWithValue("@Ma", pizza.MaPizza);
                    cmdGia.Parameters.AddWithValue("@S", sizeId);
                    cmdGia.Parameters.AddWithValue("@Gia", pizza.GiaBan);
                    await cmdGia.ExecuteNonQueryAsync();
                }
            }

            return true;
        }
        catch {
            return false;
        }
    }

    /// <summary>
    /// Trả về false do schema hiện tại xóa món theo mã hàng hóa thay vì khóa chính số nguyên PizzaID.
    /// </summary>
    public async Task<bool> DeletePizzaAsync(int pizzaId)
    {
        // Không sử dụng với schema dựa trên HàngHóa
        return false;
    }

    /// <summary>
    /// Xóa món ăn cùng công thức và giá theo kích thước, hoặc tự động chuyển sang ngừng bán nếu đã phát sinh hóa đơn cho trang Quản lý Pizza.
    /// </summary>
    public async Task<bool> DeletePizzaByMaAsync(string maHangHoa)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand(@"
                BEGIN TRY
                    BEGIN TRAN;
                    DELETE FROM CongThuc_Pizza WHERE MaHangHoa = @Ma;
                    DELETE FROM GiaTheo_Size WHERE MaHangHoa = @Ma;
                    DELETE FROM HangHoa WHERE MaHangHoa = @Ma;
                    COMMIT TRAN;
                END TRY
                BEGIN CATCH
                    ROLLBACK TRAN;
                    -- Lỗi 547 là vi phạm khoá ngoại (vd: đã từng bán trong hoá đơn)
                    -- Trường hợp này ta fallback về Soft Delete (Ngừng bán)
                    IF ERROR_NUMBER() = 547
                    BEGIN
                        UPDATE HangHoa SET TinhTrang = 0 WHERE MaHangHoa = @Ma;
                    END
                    ELSE
                    BEGIN
                        THROW;
                    END
                END CATCH", conn);
            cmd.Parameters.AddWithValue("@Ma", maHangHoa);
            await cmd.ExecuteNonQueryAsync();
            return true;
        }
        catch {
            return false;
        }
    }

    /// <summary>
    /// Bật hoặc tắt trạng thái kinh doanh của món ăn trong bảng HangHoa cho trang Quản lý Pizza.
    /// </summary>
    public async Task<bool> TogglePizzaTrangThaiAsync(string maHangHoa, bool newStatus)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("UPDATE HangHoa SET TinhTrang = @TT WHERE MaHangHoa = @Ma", conn);
            cmd.Parameters.AddWithValue("@TT", newStatus);
            cmd.Parameters.AddWithValue("@Ma", maHangHoa);
            await cmd.ExecuteNonQueryAsync();
            return true;
        }
        catch {
            return false;
        }
    }
    /// <summary>
    /// Lấy danh sách định lượng công thức nguyên liệu theo PizzaID từ bảng CongThuc cho trang Quản lý Pizza.
    /// </summary>
    public async Task<List<CongThuc>> GetCongThucsAsync(int pizzaId)
    {
        var result = new List<CongThuc>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT ct.CongThucID, ct.PizzaID, ct.NguyenLieuID, ct.SoLuong, ct.DonViID,
                              nl.TenNguyenLieu, dv.TenDonVi
                       FROM CongThuc ct
                       LEFT JOIN NguyenLieu nl ON ct.NguyenLieuID = nl.NguyenLieuID
                       LEFT JOIN DonViTinh dv ON ct.DonViID = dv.DonViID
                       WHERE ct.PizzaID = @PizzaID";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@PizzaID", pizzaId);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var ct = new CongThuc
                {
                    CongThucID = reader.GetInt32(0),
                    PizzaID = reader.GetInt32(1),
                    NguyenLieuID = reader.GetInt32(2),
                    SoLuong = reader.GetDecimal(3),
                    DonViID = reader.IsDBNull(4) ? null : reader.GetInt32(4)
                };
                ct.NguyenLieu = new NguyenLieu
                {
                    NguyenLieuID = ct.NguyenLieuID,
                    TenNguyenLieu = reader.IsDBNull(5) ? "" : reader.GetString(5)
                };
                if (!reader.IsDBNull(6))
                {
                    ct.DonViTinh = new DonViTinh
                    {
                        DonViID = ct.DonViID ?? 0,
                        TenDonVi = reader.GetString(6)
                    };
                }
                result.Add(ct);
            }
        }
        catch { }
        return result;
    }

    /// <summary>
    /// Thêm mới hoặc cập nhật một dòng định lượng nguyên liệu trong bảng CongThuc cho trang Quản lý Pizza.
    /// </summary>
    public async Task<bool> SaveCongThucAsync(CongThuc congThuc)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            string sql;
            if (congThuc.CongThucID == 0)
            {
                sql = @"INSERT INTO CongThuc (PizzaID, NguyenLieuID, SoLuong, DonViID)
                       VALUES (@PizzaID, @NguyenLieuID, @SoLuong, @DonViID);
                       SELECT SCOPE_IDENTITY();";
            }
            else
            {
                sql = @"UPDATE CongThuc SET NguyenLieuID=@NguyenLieuID, SoLuong=@SoLuong, DonViID=@DonViID
                       WHERE CongThucID=@CongThucID";
            }
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@PizzaID", congThuc.PizzaID);
            cmd.Parameters.AddWithValue("@NguyenLieuID", congThuc.NguyenLieuID);
            cmd.Parameters.AddWithValue("@SoLuong", congThuc.SoLuong);
            cmd.Parameters.AddWithValue("@DonViID", (object?)congThuc.DonViID ?? DBNull.Value);

            if (congThuc.CongThucID > 0)
            {
                cmd.Parameters.AddWithValue("@CongThucID", congThuc.CongThucID);
                await cmd.ExecuteNonQueryAsync();
            }
            else
            {
                var result = await cmd.ExecuteScalarAsync();
                if (result != null && result != DBNull.Value)
                    congThuc.CongThucID = Convert.ToInt32(result);
            }
            return true;
        }
        catch {
            return false;
        }
    }

    /// <summary>
    /// Xóa một dòng định lượng nguyên liệu theo CongThucID khỏi bảng CongThuc cho trang Quản lý Pizza.
    /// </summary>
    public async Task<bool> DeleteCongThucAsync(int congThucId)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("DELETE FROM CongThuc WHERE CongThucID = @CongThucID", conn);
            cmd.Parameters.AddWithValue("@CongThucID", congThucId);
            await cmd.ExecuteNonQueryAsync();
            return true;
        }
        catch {
            return false;
        }
    }

    /// <summary>
    /// Trả về 0 do schema hiện tại tính giá vốn dựa trên mã hàng hóa và kích thước thay vì PizzaID số nguyên.
    /// </summary>
    public async Task<decimal> CalculateGiaVonAsync(int pizzaId)
    {
        // Không sử dụng với schema dựa trên HàngHóa
        return 0;
    }

    /// <summary>
    /// Tính giá vốn ước tính của một món Pizza theo công thức CongThuc_Pizza và đơn giá nhập gần nhất cho trang Quản lý Pizza.
    /// </summary>
    public async Task<decimal> CalculateGiaVonByMaAsync(string maHangHoa, string sizeId)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT ISNULL(SUM(ct.SoLuong * ISNULL(
                           (SELECT TOP 1 ctn.DonGia FROM CT_PhieuNhap ctn
                            INNER JOIN PhieuNhap pn ON ctn.PhieuNhapID = pn.PhieuNhapID
                            WHERE ctn.NguyenLieuID = ct.NguyenLieuID AND pn.TrangThai = 2
                            ORDER BY pn.NgayNhap DESC),
                           ISNULL((SELECT TOP 1 nnc.GiaNhap FROM NguyenLieuNhaCungCap nnc
                                   WHERE nnc.NguyenLieuID = ct.NguyenLieuID
                                   ORDER BY nnc.NgayCapNhat DESC), 0)
                       )), 0) AS GiaVon
                       FROM CongThuc_Pizza ct WHERE ct.MaHangHoa = @Ma AND ct.SizeID = @S";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Ma", maHangHoa);
            cmd.Parameters.AddWithValue("@S", sizeId);
            var result = await cmd.ExecuteScalarAsync();
            return result != null && result != DBNull.Value ? Convert.ToDecimal(result) : 0;
        }
        catch {
            return 0;
        }
    }
    /// <summary>
    /// Lấy danh sách hàng hóa đang kinh doanh và đã được thiết lập công thức chế biến để hiển thị trên màn hình Bán hàng (POS).
    /// </summary>
    public async Task<List<HangHoa>> GetHangHoasAsync()
    {
        var result = new List<HangHoa>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT hh.MaHangHoa, hh.TenHangHoa, hh.HinhAnh, hh.DonViID, hh.LoaiHangHoaID, hh.TinhTrang,
                              dv.TenDonVi, lhh.TenLoaiHangHoa
                       FROM HangHoa hh
                       LEFT JOIN DonViTinh dv ON hh.DonViID = dv.DonViID
                       LEFT JOIN LoaiHangHoa lhh ON hh.LoaiHangHoaID = lhh.LoaiHangHoaID
                       WHERE hh.TinhTrang = 1
                         AND EXISTS (SELECT 1 FROM CongThuc_Pizza ctp WHERE ctp.MaHangHoa = hh.MaHangHoa)";
            using var cmd = new SqlCommand(sql, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var hh = new HangHoa
                {
                    MaHangHoa = reader.GetString(0),
                    TenHangHoa = reader.IsDBNull(1) ? null : reader.GetString(1),
                    HinhAnh = reader.IsDBNull(2) ? null : reader.GetString(2),
                    DonViID = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    LoaiHangHoaID = reader.IsDBNull(4) ? null : reader.GetString(4),
                    TinhTrang = reader.IsDBNull(5) ? null : reader.GetBoolean(5)
                };
                if (!reader.IsDBNull(6))
                    hh.DonViTinh = new DonViTinh { TenDonVi = reader.GetString(6) };
                if (!reader.IsDBNull(7))
                    hh.LoaiHangHoa = new LoaiHangHoa { TenLoaiHangHoa = reader.GetString(7) };
                result.Add(hh);
            }
        }
        catch { }
        return result;
    }

    /// <summary>
    /// Lấy thông tin chi tiết một hàng hóa theo mã MaHangHoa kèm đơn vị tính và loại hàng hóa cho trang Bán hàng và Quản lý Pizza.
    /// </summary>
    public async Task<HangHoa?> GetHangHoaByIdAsync(string maHangHoa)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT hh.MaHangHoa, hh.TenHangHoa, hh.HinhAnh, hh.DonViID, hh.LoaiHangHoaID, hh.TinhTrang,
                              dv.TenDonVi, lhh.TenLoaiHangHoa
                       FROM HangHoa hh
                       LEFT JOIN DonViTinh dv ON hh.DonViID = dv.DonViID
                       LEFT JOIN LoaiHangHoa lhh ON hh.LoaiHangHoaID = lhh.LoaiHangHoaID
                       WHERE hh.MaHangHoa = @MaHangHoa";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaHangHoa", maHangHoa);
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                var hh = new HangHoa
                {
                    MaHangHoa = reader.GetString(0),
                    TenHangHoa = reader.IsDBNull(1) ? null : reader.GetString(1),
                    HinhAnh = reader.IsDBNull(2) ? null : reader.GetString(2),
                    DonViID = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    LoaiHangHoaID = reader.IsDBNull(4) ? null : reader.GetString(4),
                    TinhTrang = reader.IsDBNull(5) ? null : reader.GetBoolean(5)
                };
                if (!reader.IsDBNull(6))
                    hh.DonViTinh = new DonViTinh { TenDonVi = reader.GetString(6) };
                if (!reader.IsDBNull(7))
                    hh.LoaiHangHoa = new LoaiHangHoa { TenLoaiHangHoa = reader.GetString(7) };
                return hh;
            }
        }
        catch { }
        return null;
    }

    /// <summary>
    /// Kiểm tra các nguyên liệu nhân, bột và viền bị thiếu tồn kho cho từng hàng hóa theo danh sách mã để cảnh báo hết món trên màn hình Bán hàng (POS).
    /// </summary>
    public async Task<Dictionary<string, List<string>>> GetOutOfStockIngredientsByHangHoaAsync(IEnumerable<string> maHangHoas)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var maList = maHangHoas?
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? new List<string>();

        if (maList.Count == 0)
            return result;

        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            var parameters = maList.Select((m, i) => new SqlParameter($"@Ma{i}", m)).ToArray();
            var inClause = string.Join(",", parameters.Select(p => p.ParameterName));

            var sql = $@"
                SELECT req.MaHangHoa,
                       req.SizeID,
                       req.MaDeBanh,
                       req.NguyenLieuID,
                       req.SoLuong,
                       req.DonViID,
                       req.TenNguyenLieu,
                       req.SoLuongTon
                FROM (
                    -- Nguyên liệu nhân bánh
                    SELECT gs.MaHangHoa,
                           gs.SizeID,
                           gtd.MaDeBanh,
                           ctp.NguyenLieuID,
                           CAST(ctp.SoLuong AS decimal(18,4)) AS SoLuong,
                           ctp.DonViID,
                           nl.TenNguyenLieu,
                           ISNULL(tk.SoLuongTon, 0) AS SoLuongTon
                    FROM GiaTheo_Size gs
                    INNER JOIN GiaTheo_De gtd ON gs.SizeID = gtd.SizeID
                    INNER JOIN CongThuc_Pizza ctp
                        ON gs.MaHangHoa = ctp.MaHangHoa
                       AND gs.SizeID = ctp.SizeID
                    INNER JOIN NguyenLieu nl
                        ON ctp.NguyenLieuID = nl.NguyenLieuID
                    LEFT JOIN TonKho tk
                        ON ctp.NguyenLieuID = tk.NguyenLieuID
                    WHERE gs.MaHangHoa IN ({inClause})

                    UNION ALL

                    -- Nguyên liệu bột theo size + đế
                    SELECT gs.MaHangHoa,
                           gs.SizeID,
                           gtd.MaDeBanh,
                           botNl.NguyenLieuID,
                           CAST(qb.TrongLuongBot AS decimal(18,4)) AS SoLuong,
                           qb.DonViID,
                           botNl.TenNguyenLieu,
                           ISNULL(tk.SoLuongTon, 0) AS SoLuongTon
                    FROM GiaTheo_Size gs
                    INNER JOIN GiaTheo_De gtd
                        ON gs.SizeID = gtd.SizeID
                    INNER JOIN DoanhMuc_De dd
                        ON gtd.MaDeBanh = dd.MaDeBanh
                    INNER JOIN QuyDinh_Bot qb
                        ON gs.SizeID = qb.SizeID
                       AND dd.LoaiCotBanh = qb.LoaiCotBanh
                    CROSS APPLY (
                        SELECT TOP 1 nl.NguyenLieuID, nl.TenNguyenLieu
                        FROM NguyenLieu nl
                        WHERE (nl.TenNguyenLieu LIKE N'%Bột mì%'
                           OR nl.TenNguyenLieu LIKE N'%Bot mi%')
                    ) botNl
                    LEFT JOIN TonKho tk
                        ON botNl.NguyenLieuID = tk.NguyenLieuID
                    WHERE gs.MaHangHoa IN ({inClause})

                    UNION ALL

                    -- Nguyên liệu viền theo size + đế
                    SELECT gs.MaHangHoa,
                           gs.SizeID,
                           gtd.MaDeBanh,
                           qv.NguyenLieuID,
                           CAST(qv.SoLuongVien AS decimal(18,4)) AS SoLuong,
                           qv.DonViID,
                           nl.TenNguyenLieu,
                           ISNULL(tk.SoLuongTon, 0) AS SoLuongTon
                    FROM GiaTheo_Size gs
                    INNER JOIN GiaTheo_De gtd
                        ON gs.SizeID = gtd.SizeID
                    INNER JOIN QuyDinh_Vien qv
                        ON gtd.MaDeBanh = qv.MaDeBanh
                       AND gs.SizeID = qv.SizeID
                    INNER JOIN NguyenLieu nl
                        ON qv.NguyenLieuID = nl.NguyenLieuID
                    LEFT JOIN TonKho tk
                        ON qv.NguyenLieuID = tk.NguyenLieuID
                    WHERE gs.MaHangHoa IN ({inClause})
                ) req";

            var rows = new List<(string MaHangHoa, string SizeID, string MaDeBanh, int NguyenLieuId, decimal Required, int? DonViId, string TenNguyenLieu, decimal SoLuongTon)>();

            using var cmd = CreateCommand(sql, conn);
            cmd.Parameters.AddRange(parameters);

            using (var reader = await cmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    rows.Add((
                        reader.GetString(0),
                        reader.GetString(1),
                        reader.GetString(2),
                        reader.GetInt32(3),
                        reader.IsDBNull(4) ? 0m : reader.GetDecimal(4),
                        reader.IsDBNull(5) ? null : reader.GetInt32(5),
                        reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                        reader.IsDBNull(7) ? 0m : reader.GetDecimal(7)));
                }
            }

            var unitContextCache = new Dictionary<int, IngredientUnitContext>();
            var unitNameCache = new Dictionary<int, string>();
            var missingMap = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

            var comboReqs = new Dictionary<string, Dictionary<int, decimal>>();
            var nguyenLieuInfo = new Dictionary<int, (string Name, decimal Stock)>();
            var comboMaHangHoa = new Dictionary<string, string>(); // To trace "MaHangHoa|SizeID|MaDeBanh" -> MaHangHoa

            foreach (var row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.TenNguyenLieu))
                    continue;

                try
                {
                    var normalizedRequired = await ConvertAmountToStockUnitAsync(
                        conn, null, row.NguyenLieuId, row.Required, row.DonViId, unitContextCache, unitNameCache);

                    var key = $"{row.MaHangHoa}|{row.SizeID}|{row.MaDeBanh}";
                    comboMaHangHoa[key] = row.MaHangHoa;

                    if (!comboReqs.TryGetValue(key, out var reqList))
                    {
                        reqList = new Dictionary<int, decimal>();
                        comboReqs[key] = reqList;
                    }

                    if (!reqList.ContainsKey(row.NguyenLieuId))
                        reqList[row.NguyenLieuId] = 0;

                    reqList[row.NguyenLieuId] += normalizedRequired;
                    nguyenLieuInfo[row.NguyenLieuId] = (row.TenNguyenLieu, row.SoLuongTon);
                }
                catch { }
            }

            // Check each combination against stock
            foreach (var kvp in comboReqs)
            {
                var maHangHoa = comboMaHangHoa[kvp.Key];
                foreach (var req in kvp.Value)
                {
                    var nlId = req.Key;
                    var totalRequired = req.Value;
                    var info = nguyenLieuInfo[nlId];

                    if (totalRequired > info.Stock)
                    {
                        if (!missingMap.TryGetValue(maHangHoa, out var missingIngredients))
                        {
                            missingIngredients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            missingMap[maHangHoa] = missingIngredients;
                        }

                        missingIngredients.Add(info.Name);
                    }
                }
            }

            foreach (var entry in missingMap)
            {
                result[entry.Key] = entry.Value
                    .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
        }
        catch { }

        return result;
    }
    /// <summary>
    /// Lấy danh mục kích thước bánh Pizza từ bảng DoanhMuc_Size cho các trang Quản lý Pizza, Quy định và Bán hàng.
    /// </summary>
    public async Task<List<DoanhMuc_Size>> GetDoanhMucSizesAsync()
    {
        var result = new List<DoanhMuc_Size>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("SELECT SizeID, TenSize FROM DoanhMuc_Size", conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(new DoanhMuc_Size
                {
                    SizeID = reader.GetString(0),
                    TenSize = reader.IsDBNull(1) ? null : reader.GetString(1)
                });
            }
        }
        catch { }
        return result;
    }

    /// <summary>
    /// Lấy danh mục các loại đế bánh và loại cốt bánh từ bảng DoanhMuc_De cho trang Quản lý quy định và Bán hàng.
    /// </summary>
    public async Task<List<DoanhMuc_De>> GetDoanhMucDesAsync()
    {
        var result = new List<DoanhMuc_De>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("SELECT MaDeBanh, TenDeBanh, LoaiCotBanh FROM DoanhMuc_De", conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(new DoanhMuc_De
                {
                    MaDeBanh = reader.GetString(0),
                    TenDeBanh = reader.IsDBNull(1) ? null : reader.GetString(1),
                    LoaiCotBanh = reader.IsDBNull(2) ? null : reader.GetString(2)
                });
            }
        }
        catch { }
        return result;
    }
    /// <summary>
    /// Lấy bảng giá bán theo từng kích thước của một hàng hóa cho hộp thoại Chọn size/đế trên màn hình Bán hàng và Quản lý Pizza.
    /// </summary>
    public async Task<List<GiaTheo_Size>> GetGiaTheoSizeByHangHoaAsync(string maHangHoa)
    {
        var result = new List<GiaTheo_Size>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT gts.MaHangHoa, gts.SizeID, gts.GiaBan, ds.TenSize
                       FROM GiaTheo_Size gts
                       LEFT JOIN DoanhMuc_Size ds ON gts.SizeID = ds.SizeID
                       WHERE gts.MaHangHoa = @MaHangHoa";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaHangHoa", maHangHoa);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(new GiaTheo_Size
                {
                    MaHangHoa = reader.GetString(0),
                    SizeID = reader.GetString(1),
                    GiaBan = reader.IsDBNull(2) ? null : reader.GetDecimal(2),
                    DoanhMucSize = reader.IsDBNull(3) ? null : new DoanhMuc_Size
                    {
                        SizeID = reader.GetString(1),
                        TenSize = reader.GetString(3)
                    }
                });
            }
        }
        catch { }
        return result;
    }

    /// <summary>
    /// Lấy danh sách giá phụ thu theo từng loại đế bánh ứng với một kích thước cho hộp thoại Chọn size/đế trên màn hình Bán hàng.
    /// </summary>
    public async Task<List<GiaTheo_De>> GetGiaTheoDeAsync(string sizeId)
    {
        var result = new List<GiaTheo_De>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT gtd.SizeID, gtd.MaDeBanh, gtd.GiaThem, dd.TenDeBanh
                       FROM GiaTheo_De gtd
                       LEFT JOIN DoanhMuc_De dd ON gtd.MaDeBanh = dd.MaDeBanh
                       WHERE gtd.SizeID = @SizeID";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@SizeID", sizeId);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(new GiaTheo_De
                {
                    SizeID = reader.GetString(0),
                    MaDeBanh = reader.GetString(1),
                    GiaThem = reader.IsDBNull(2) ? null : reader.GetDecimal(2),
                    DoanhMucDe = reader.IsDBNull(3) ? null : new DoanhMuc_De
                    {
                        MaDeBanh = reader.GetString(1),
                        TenDeBanh = reader.GetString(3)
                    }
                });
            }
        }
        catch { }
        return result;
    }
    /// <summary>
    /// Lấy danh sách nguyên liệu định lượng của công thức Pizza theo mã hàng hóa và kích thước cho trang Quản lý Pizza.
    /// </summary>
    public async Task<List<CongThuc_Pizza>> GetCongThucPizzaAsync(string maHangHoa, string sizeId)
    {
        var result = new List<CongThuc_Pizza>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT ct.MaHangHoa, ct.SizeID, ct.NguyenLieuID, ct.SoLuong, ct.DonViID,
                              nl.TenNguyenLieu, dv.TenDonVi
                       FROM CongThuc_Pizza ct
                       LEFT JOIN NguyenLieu nl ON ct.NguyenLieuID = nl.NguyenLieuID
                       LEFT JOIN DonViTinh dv ON ct.DonViID = dv.DonViID
                       WHERE ct.MaHangHoa = @MaHangHoa AND ct.SizeID = @SizeID";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaHangHoa", maHangHoa);
            cmd.Parameters.AddWithValue("@SizeID", sizeId);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var ct = new CongThuc_Pizza
                {
                    MaHangHoa = reader.GetString(0),
                    SizeID = reader.GetString(1),
                    NguyenLieuID = reader.GetInt32(2),
                    SoLuong = reader.IsDBNull(3) ? null : reader.GetDouble(3),
                    DonViID = reader.IsDBNull(4) ? null : reader.GetInt32(4)
                };
                if (!reader.IsDBNull(5))
                    ct.NguyenLieu = new NguyenLieu { NguyenLieuID = ct.NguyenLieuID, TenNguyenLieu = reader.GetString(5) };
                if (!reader.IsDBNull(6))
                    ct.DonViTinh = new DonViTinh { TenDonVi = reader.GetString(6) };
                result.Add(ct);
            }
        }
        catch { }
        return result;
    }

    /// <summary>
    /// Thêm mới hoặc cập nhật định lượng một nguyên liệu trong bảng CongThuc_Pizza bằng lệnh MERGE cho trang Quản lý Pizza.
    /// </summary>
    public async Task<bool> SaveCongThucPizzaAsync(CongThuc_Pizza congThuc)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"MERGE CongThuc_Pizza AS target
                        USING (SELECT @MaHangHoa AS MaHangHoa, @SizeID AS SizeID, @NguyenLieuID AS NguyenLieuID) AS source
                        ON target.MaHangHoa = source.MaHangHoa AND target.SizeID = source.SizeID AND target.NguyenLieuID = source.NguyenLieuID
                        WHEN MATCHED THEN
                            UPDATE SET SoLuong = @SoLuong, DonViID = @DonViID
                        WHEN NOT MATCHED THEN
                            INSERT (MaHangHoa, SizeID, NguyenLieuID, SoLuong, DonViID)
                            VALUES (@MaHangHoa, @SizeID, @NguyenLieuID, @SoLuong, @DonViID);";
            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaHangHoa", congThuc.MaHangHoa);
            cmd.Parameters.AddWithValue("@SizeID", congThuc.SizeID);
            cmd.Parameters.AddWithValue("@NguyenLieuID", congThuc.NguyenLieuID);
            cmd.Parameters.AddWithValue("@SoLuong", (object?)congThuc.SoLuong ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@DonViID", (object?)congThuc.DonViID ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
            return true;
        }
        catch {
            return false;
        }
    }

    /// <summary>
    /// Xóa một nguyên liệu khỏi công thức chế biến trong bảng CongThuc_Pizza theo mã hàng hóa và kích thước cho trang Quản lý Pizza.
    /// </summary>
    public async Task<bool> DeleteCongThucPizzaAsync(string maHangHoa, string sizeId, int nguyenLieuId)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand(
                "DELETE FROM CongThuc_Pizza WHERE MaHangHoa = @MaHangHoa AND SizeID = @SizeID AND NguyenLieuID = @NguyenLieuID", conn);
            cmd.Parameters.AddWithValue("@MaHangHoa", maHangHoa);
            cmd.Parameters.AddWithValue("@SizeID", sizeId);
            cmd.Parameters.AddWithValue("@NguyenLieuID", nguyenLieuId);
            await cmd.ExecuteNonQueryAsync();
            return true;
        }
        catch {
            return false;
        }
    }

    /// <summary>
    /// Lấy danh sách quy định trọng lượng bột theo kích thước và loại cốt bánh cho trang Quản lý quy định bột và viền.
    /// </summary>
    public async Task<List<QuyDinh_Bot>> GetQuyDinhBotsAsync()
    {
        var result = new List<QuyDinh_Bot>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT qb.SizeID, qb.LoaiCotBanh, qb.TrongLuongBot, qb.DonViID,
                               ds.TenSize, dv.TenDonVi
                        FROM QuyDinh_Bot qb
                        LEFT JOIN DoanhMuc_Size ds ON qb.SizeID = ds.SizeID
                        LEFT JOIN DonViTinh dv ON qb.DonViID = dv.DonViID";
            using var cmd = new SqlCommand(sql, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(new QuyDinh_Bot
                {
                    SizeID = reader.GetString(0),
                    LoaiCotBanh = reader.GetString(1),
                    TrongLuongBot = reader.IsDBNull(2) ? null : Convert.ToDouble(reader.GetValue(2)),
                    DonViID = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    DoanhMucSize = reader.IsDBNull(4) ? null : new DoanhMuc_Size { SizeID = reader.GetString(0), TenSize = reader.GetString(4) },
                    DonViTinh = reader.IsDBNull(5) ? null : new DonViTinh { DonViID = reader.GetInt32(3), TenDonVi = reader.GetString(5) }
                });
            }
        }
        catch { }
        return result;
    }

    /// <summary>
    /// Thêm mới hoặc cập nhật định lượng trọng lượng bột theo kích thước và loại cốt bánh cho trang Quản lý quy định bột và viền.
    /// </summary>
    public async Task<bool> SaveQuyDinhBotAsync(QuyDinh_Bot item)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"MERGE QuyDinh_Bot AS target
                        USING (SELECT @SizeID AS SizeID, @LoaiCotBanh AS LoaiCotBanh) AS source
                        ON target.SizeID = source.SizeID AND target.LoaiCotBanh = source.LoaiCotBanh
                        WHEN MATCHED THEN
                            UPDATE SET TrongLuongBot = @TrongLuong, DonViID = @DonViID
                        WHEN NOT MATCHED THEN
                            INSERT (SizeID, LoaiCotBanh, TrongLuongBot, DonViID)
                            VALUES (@SizeID, @LoaiCotBanh, @TrongLuong, @DonViID);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@SizeID", item.SizeID);
            cmd.Parameters.AddWithValue("@LoaiCotBanh", item.LoaiCotBanh);
            cmd.Parameters.AddWithValue("@TrongLuong", item.TrongLuongBot ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@DonViID", item.DonViID ?? (object)DBNull.Value);
            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch {
            return false;
        }
    }

    /// <summary>
    /// Xóa quy định trọng lượng bột theo kích thước và loại cốt bánh khỏi bảng QuyDinh_Bot cho trang Quản lý quy định bột và viền.
    /// </summary>
    public async Task<bool> DeleteQuyDinhBotAsync(string sizeId, string loaiCotBanh)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("DELETE FROM QuyDinh_Bot WHERE SizeID = @SizeID AND LoaiCotBanh = @LoaiCotBanh", conn);
            cmd.Parameters.AddWithValue("@SizeID", sizeId);
            cmd.Parameters.AddWithValue("@LoaiCotBanh", loaiCotBanh);
            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch {
            return false;
        }
    }

    /// <summary>
    /// Lấy danh sách quy định định lượng nguyên liệu làm viền bánh theo loại đế và kích thước cho trang Quản lý quy định bột và viền.
    /// </summary>
    public async Task<List<QuyDinh_Vien>> GetQuyDinhViensAsync()
    {
        var result = new List<QuyDinh_Vien>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT qv.MaDeBanh, qv.SizeID, qv.NguyenLieuID, qv.SoLuongVien, qv.DonViID,
                               dd.TenDeBanh, ds.TenSize, nl.TenNguyenLieu, dv.TenDonVi
                        FROM QuyDinh_Vien qv
                        LEFT JOIN DoanhMuc_De dd ON qv.MaDeBanh = dd.MaDeBanh
                        LEFT JOIN DoanhMuc_Size ds ON qv.SizeID = ds.SizeID
                        LEFT JOIN NguyenLieu nl ON qv.NguyenLieuID = nl.NguyenLieuID
                        LEFT JOIN DonViTinh dv ON qv.DonViID = dv.DonViID";
            using var cmd = new SqlCommand(sql, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(new QuyDinh_Vien
                {
                    MaDeBanh = reader.GetString(0),
                    SizeID = reader.GetString(1),
                    NguyenLieuID = reader.GetInt32(2),
                    SoLuongVien = reader.IsDBNull(3) ? null : Convert.ToDouble(reader.GetValue(3)),
                    DonViID = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    DoanhMucDe = reader.IsDBNull(5) ? null : new DoanhMuc_De { MaDeBanh = reader.GetString(0), TenDeBanh = reader.GetString(5) },
                    DoanhMucSize = reader.IsDBNull(6) ? null : new DoanhMuc_Size { SizeID = reader.GetString(1), TenSize = reader.GetString(6) },
                    NguyenLieu = reader.IsDBNull(7) ? null : new NguyenLieu { NguyenLieuID = reader.GetInt32(2), TenNguyenLieu = reader.GetString(7) },
                    DonViTinh = reader.IsDBNull(8) ? null : new DonViTinh { DonViID = reader.GetInt32(4), TenDonVi = reader.GetString(8) }
                });
            }
        }
        catch { }
        return result;
    }

    /// <summary>
    /// Thêm mới hoặc cập nhật định lượng nguyên liệu viền bánh theo loại đế, kích thước và nguyên liệu cho trang Quản lý quy định bột và viền.
    /// </summary>
    public async Task<bool> SaveQuyDinhVienAsync(QuyDinh_Vien item)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"MERGE QuyDinh_Vien AS target
                        USING (SELECT @MaDeBanh AS MaDeBanh, @SizeID AS SizeID, @NguyenLieuID AS NguyenLieuID) AS source
                        ON target.MaDeBanh = source.MaDeBanh AND target.SizeID = source.SizeID AND target.NguyenLieuID = source.NguyenLieuID
                        WHEN MATCHED THEN
                            UPDATE SET SoLuongVien = @SoLuong, DonViID = @DonViID
                        WHEN NOT MATCHED THEN
                            INSERT (MaDeBanh, SizeID, NguyenLieuID, SoLuongVien, DonViID)
                            VALUES (@MaDeBanh, @SizeID, @NguyenLieuID, @SoLuong, @DonViID);";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@MaDeBanh", item.MaDeBanh);
            cmd.Parameters.AddWithValue("@SizeID", item.SizeID);
            cmd.Parameters.AddWithValue("@NguyenLieuID", item.NguyenLieuID);
            cmd.Parameters.AddWithValue("@SoLuong", item.SoLuongVien ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@DonViID", item.DonViID ?? (object)DBNull.Value);
            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch {
            return false;
        }
    }

    /// <summary>
    /// Xóa quy định nguyên liệu viền bánh khỏi bảng QuyDinh_Vien theo loại đế, kích thước và nguyên liệu cho trang Quản lý quy định bột và viền.
    /// </summary>
    public async Task<bool> DeleteQuyDinhVienAsync(string maDeBanh, string sizeId, int nguyenLieuId)
    {
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var cmd = new SqlCommand("DELETE FROM QuyDinh_Vien WHERE MaDeBanh = @MaDeBanh AND SizeID = @SizeID AND NguyenLieuID = @NguyenLieuID", conn);
            cmd.Parameters.AddWithValue("@MaDeBanh", maDeBanh);
            cmd.Parameters.AddWithValue("@SizeID", sizeId);
            cmd.Parameters.AddWithValue("@NguyenLieuID", nguyenLieuId);
            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch {
            return false;
        }
    }
}
