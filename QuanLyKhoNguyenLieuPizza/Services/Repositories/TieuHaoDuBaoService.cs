using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using QuanLyKhoNguyenLieuPizza.Models;

namespace QuanLyKhoNguyenLieuPizza.Services.Repositories;

public class TieuHaoDuBaoService : DatabaseContext
{
    public TieuHaoDuBaoService(string connectionString) : base(connectionString) { }

    /// <summary>
    /// Lấy danh sách tùy chọn lọc nguyên liệu đang hoạt động (gồm mục Tất cả nguyên liệu) cho bộ lọc trang Tiêu hao và Dự báo.
    /// </summary>
    public async Task<List<NguyenLieuFilterOption>> GetNguyenLieuFilterOptionsAsync()
    {
        var list = new List<NguyenLieuFilterOption>
        {
            new NguyenLieuFilterOption { NguyenLieuID = null, TenHienThi = "Tất cả nguyên liệu" }
        };

        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            const string sql = @"
                SELECT nl.NguyenLieuID, nl.MaNguyenLieu, nl.TenNguyenLieu, ISNULL(dvt.TenDonVi, 'kg')
                FROM NguyenLieu nl
                LEFT JOIN DonViTinh dvt ON nl.DonViID = dvt.DonViID
                WHERE ISNULL(nl.TrangThai, 1) = 1
                ORDER BY nl.NguyenLieuID";
            using var cmd = new SqlCommand(sql, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var id = reader.GetInt32(0);
                var ma = $"NL{id:D3}";
                var ten = reader.GetString(2);
                var dvt = reader.IsDBNull(3) ? "kg" : reader.GetString(3);
                list.Add(new NguyenLieuFilterOption
                {
                    NguyenLieuID = id,
                    TenHienThi = $"{ma} - {ten} ({dvt})"
                });
            }
        }
        catch { }

        return list;
    }

    /// <summary>
    /// Lấy danh sách các kỳ tháng có dữ liệu tiêu hao sắp xếp giảm dần theo thời gian cho bộ lọc trang Tiêu hao và Dự báo.
    /// </summary>
    public async Task<List<KyThoiGianOption>> GetAvailablePeriodsAsync()
    {
        var list = new List<KyThoiGianOption>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            const string sql = @"
                SELECT DISTINCT KyTieuHao
                FROM DuLieuTieuHao
                ORDER BY KyTieuHao DESC";
            using var cmd = new SqlCommand(sql, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var dt = reader.GetDateTime(0);
                var ky = new DateTime(dt.Year, dt.Month, 1);
                list.Add(new KyThoiGianOption
                {
                    KyDate = ky,
                    DisplayEnglish = ky.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
                    DisplayMMYYYY = ky.ToString("MM/yyyy")
                });
            }
        }
        catch { }

        return list;
    }

    /// <summary>
    /// Tổng hợp báo cáo tiêu hao nguyên liệu theo kỳ tháng kèm so sánh tháng trước, cùng kỳ năm trước, số món đã bán và dự báo kỳ tới cho trang Tiêu hao và Dự báo.
    /// </summary>
    public async Task<List<TieuHaoNguyenLieuItem>> GetBaoCaoTieuHaoAsync(DateTime kyTieuHao, int? nguyenLieuId = null)
    {
        var result = new List<TieuHaoNguyenLieuItem>();
        var kyCur = new DateTime(kyTieuHao.Year, kyTieuHao.Month, 1);
        var kyPrevMonth = kyCur.AddMonths(-1);
        var kyPrevYear = kyCur.AddYears(-1);
        var nextMonth = kyCur.AddMonths(1);

        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            // Đảm bảo đã có dữ liệu đánh giá & dự báo cho 3 mô hình (WMA, SES, Holt)
            int dgCount = 0;
            using (var chkDgCmd = new SqlCommand("SELECT COUNT(*) FROM DanhGiaDuBao WHERE LaMoHinhDuocChon = 1", conn))
            {
                dgCount = Convert.ToInt32(await chkDgCmd.ExecuteScalarAsync() ?? 0);
            }
            if (dgCount == 0)
            {
                await EnsureThreeModelsForecastForAllAsync(conn);
            }

            // Nếu đang xem kỳ mới nhất mà chưa có dự báo cho kỳ tiếp theo (nextMonth) của mô hình được chọn, tự tính theo Trường hợp 2
            DateTime? maxActualKy = null;
            using (var maxCmd = new SqlCommand("SELECT MAX(KyTieuHao) FROM DuLieuTieuHao", conn))
            {
                var obj = await maxCmd.ExecuteScalarAsync();
                if (obj != null && obj != DBNull.Value)
                {
                    var d = Convert.ToDateTime(obj);
                    maxActualKy = new DateTime(d.Year, d.Month, 1);
                }
            }
            if (maxActualKy.HasValue && kyCur == maxActualKy.Value)
            {
                int nextCount = 0;
                using (var cntCmd = new SqlCommand(@"
                    SELECT COUNT(*)
                    FROM DuBao db
                    INNER JOIN DanhGiaDuBao dg ON db.DanhGiaID = dg.DanhGiaID
                    WHERE db.KyDuBao = @KyNext AND db.TrangThai = 1 AND dg.LaMoHinhDuocChon = 1", conn))
                {
                    cntCmd.Parameters.AddWithValue("@KyNext", nextMonth);
                    nextCount = Convert.ToInt32(await cntCmd.ExecuteScalarAsync() ?? 0);
                }
                if (nextCount == 0)
                {
                    await EnsureNextPeriodForecastFromSelectedModelsAsync(conn, nextMonth);
                }
            }

            var dishCountMap = new Dictionary<int, int>();
            const string dishCountSql = @"
                WITH SoldPizzas AS (
                    SELECT DISTINCT ct.MaHangHoa, RTRIM(ct.SizeID) AS SizeID, RTRIM(ct.MaDeBanh) AS MaDeBanh
                    FROM CT_PhieuBan ct
                    INNER JOIN PhieuBanHang pb ON ct.MaPhieuBan = pb.MaPhieuBan
                    WHERE pb.NgayBan >= @FromDate AND pb.NgayBan < @ToDate
                ),
                IngredientDishes AS (
                    SELECT cp.NguyenLieuID, sp.MaHangHoa, sp.SizeID
                    FROM SoldPizzas sp
                    INNER JOIN CongThuc_Pizza cp ON RTRIM(sp.MaHangHoa) = RTRIM(cp.MaHangHoa) AND sp.SizeID = RTRIM(cp.SizeID)
                    UNION
                    SELECT 26 AS NguyenLieuID, sp.MaHangHoa, sp.SizeID
                    FROM SoldPizzas sp
                    INNER JOIN DoanhMuc_De dd ON sp.MaDeBanh = RTRIM(dd.MaDeBanh)
                    INNER JOIN QuyDinh_Bot qb ON sp.SizeID = RTRIM(qb.SizeID) AND RTRIM(dd.LoaiCotBanh) = RTRIM(qb.LoaiCotBanh)
                    UNION
                    SELECT qv.NguyenLieuID, sp.MaHangHoa, sp.SizeID
                    FROM SoldPizzas sp
                    INNER JOIN QuyDinh_Vien qv ON sp.MaDeBanh = RTRIM(qv.MaDeBanh) AND sp.SizeID = RTRIM(qv.SizeID)
                )
                SELECT NguyenLieuID, COUNT(DISTINCT MaHangHoa + '|' + SizeID) AS DishCount
                FROM IngredientDishes
                GROUP BY NguyenLieuID";

            using (var dishCmd = new SqlCommand(dishCountSql, conn))
            {
                dishCmd.Parameters.AddWithValue("@FromDate", kyCur);
                dishCmd.Parameters.AddWithValue("@ToDate", nextMonth);
                using var r = await dishCmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    dishCountMap[r.GetInt32(0)] = r.GetInt32(1);
                }
            }

            var sql = @"
                SELECT nl.NguyenLieuID,
                       ISNULL(nl.MaNguyenLieu, 'NL' + RIGHT('000' + CAST(nl.NguyenLieuID AS VARCHAR(10)), 3)) AS MaNL,
                       nl.TenNguyenLieu,
                       ISNULL(dvt.TenDonVi, 'kg') AS TenDonVi,
                       ISNULL(thCur.SoLuongTieuHao, 0) AS CurVal,
                       ISNULL(thPrevM.SoLuongTieuHao, 0) AS PrevMVal,
                       ISNULL(thPrevY.SoLuongTieuHao, 0) AS PrevYVal,
                       ISNULL(dbChosen.PhuongPhapID, ISNULL(dgChosen.PhuongPhapID, 1)) AS ChosenPpId,
                       ISNULL(dbChosen.TenPhuongPhap, ISNULL(dgChosen.TenPhuongPhap, N'WMA')) AS ChosenPpName,
                       ISNULL(dbChosen.SoLuongDuBao, 0) AS NextForecastVal
                FROM NguyenLieu nl
                LEFT JOIN DonViTinh dvt ON nl.DonViID = dvt.DonViID
                LEFT JOIN DuLieuTieuHao thCur ON nl.NguyenLieuID = thCur.NguyenLieuID AND thCur.KyTieuHao = @KyCur
                LEFT JOIN DuLieuTieuHao thPrevM ON nl.NguyenLieuID = thPrevM.NguyenLieuID AND thPrevM.KyTieuHao = @KyPrevM
                LEFT JOIN DuLieuTieuHao thPrevY ON nl.NguyenLieuID = thPrevY.NguyenLieuID AND thPrevY.KyTieuHao = @KyPrevY
                OUTER APPLY (
                    SELECT TOP 1 db.PhuongPhapID, pp.TenPhuongPhap, db.SoLuongDuBao
                    FROM DuBao db
                    INNER JOIN DanhGiaDuBao dg ON db.DanhGiaID = dg.DanhGiaID
                    LEFT JOIN PhuongPhapDuBao pp ON db.PhuongPhapID = pp.PhuongPhapID
                    WHERE db.NguyenLieuID = nl.NguyenLieuID
                      AND db.KyDuBao = @KyNext
                      AND db.TrangThai = 1
                      AND dg.LaMoHinhDuocChon = 1
                    ORDER BY db.NgayDuBao DESC, db.DuBaoID DESC
                ) dbChosen
                OUTER APPLY (
                    SELECT TOP 1 dg.PhuongPhapID, pp.TenPhuongPhap
                    FROM DanhGiaDuBao dg
                    LEFT JOIN PhuongPhapDuBao pp ON dg.PhuongPhapID = pp.PhuongPhapID
                    WHERE dg.NguyenLieuID = nl.NguyenLieuID
                      AND dg.LaMoHinhDuocChon = 1
                    ORDER BY dg.NgayDanhGia DESC, dg.DanhGiaID DESC
                ) dgChosen
                WHERE ISNULL(nl.TrangThai, 1) = 1";

            if (nguyenLieuId.HasValue)
            {
                sql += " AND nl.NguyenLieuID = @NguyenLieuID";
            }
            sql += " ORDER BY nl.NguyenLieuID ASC";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@KyCur", kyCur);
            cmd.Parameters.AddWithValue("@KyPrevM", kyPrevMonth);
            cmd.Parameters.AddWithValue("@KyPrevY", kyPrevYear);
            cmd.Parameters.AddWithValue("@KyNext", nextMonth);
            if (nguyenLieuId.HasValue)
            {
                cmd.Parameters.AddWithValue("@NguyenLieuID", nguyenLieuId.Value);
            }

            using var reader = await cmd.ExecuteReaderAsync();
            int stt = 1;
            while (await reader.ReadAsync())
            {
                var nlId = reader.GetInt32(0);
                var tenNl = reader.GetString(2);
                var donVi = reader.GetString(3);
                var curVal = reader.GetDecimal(4);
                var prevMVal = reader.GetDecimal(5);
                var prevYVal = reader.GetDecimal(6);
                var ppId = reader.GetInt32(7);
                var ppName = reader.GetString(8);
                var nextForecast = reader.GetDecimal(9);

                dishCountMap.TryGetValue(nlId, out var soMon);

                result.Add(new TieuHaoNguyenLieuItem
                {
                    STT = stt++,
                    NguyenLieuID = nlId,
                    MaNguyenLieu = $"NL{nlId:D3}",
                    TenNguyenLieu = tenNl,
                    DonViKho = donVi,
                    SoMonAnDaBan = soMon,
                    TongTieuHao = curVal,
                    TieuHaoThangTruoc = prevMVal,
                    TieuHaoCungKyNamTruoc = prevYVal,
                    DuBaoPhuongPhapID = ppId,
                    DuBaoTenPhuongPhapBadge = ForecastMethodHelper.ToBadgeName(ppId, ppName),
                    DuBaoKyToi = Math.Round(nextForecast, 2)
                });
            }
        }
        catch { }

        return result;
    }

    /// <summary>
    /// Thống kê chi tiết từng món ăn đã bán trong kỳ có sử dụng nguyên liệu qua công thức nhân, bột và viền kèm lượng tiêu hao quy đổi cho trang Tiêu hao và Dự báo.
    /// </summary>
    public async Task<List<MonAnTieuHaoItem>> GetMonAnDaBanTheoNguyenLieuAsync(
        int nguyenLieuId,
        string donViKho,
        DateTime kyTieuHao)
    {
        var result = new List<MonAnTieuHaoItem>();
        var fromDate = new DateTime(kyTieuHao.Year, kyTieuHao.Month, 1);
        var toDate = fromDate.AddMonths(1);

        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            var quyDoiMap = new Dictionary<int, decimal>();
            int stockDonViId = 1;
            using (var nlCmd = new SqlCommand("SELECT ISNULL(DonViID, 1) FROM NguyenLieu WHERE NguyenLieuID = @Id", conn))
            {
                nlCmd.Parameters.AddWithValue("@Id", nguyenLieuId);
                var obj = await nlCmd.ExecuteScalarAsync();
                if (obj != null && obj != DBNull.Value)
                    stockDonViId = Convert.ToInt32(obj);
            }

            using (var qdCmd = new SqlCommand("SELECT DonViID, HeSo FROM QuyDoiDonVi WHERE NguyenLieuID = @Id", conn))
            {
                qdCmd.Parameters.AddWithValue("@Id", nguyenLieuId);
                using var r = await qdCmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    quyDoiMap[r.GetInt32(0)] = r.GetDecimal(1);
                }
            }

            decimal ConvertToStock(decimal amount, int fromDonViId)
            {
                if (fromDonViId == stockDonViId) return amount;
                decimal heSoFrom = quyDoiMap.TryGetValue(fromDonViId, out var hf) ? hf : 1m;
                decimal heSoStock = quyDoiMap.TryGetValue(stockDonViId, out var hs) ? hs : 1m;
                if (heSoStock <= 0) heSoStock = 1m;
                return amount * (heSoFrom / heSoStock);
            }

            const string sql = @"
                WITH SoldLines AS (
                    SELECT ct.MaHangHoa,
                           RTRIM(ct.SizeID) AS SizeID,
                           RTRIM(ct.MaDeBanh) AS MaDeBanh,
                           SUM(ct.SoLuong) AS SoLuongBan
                    FROM CT_PhieuBan ct
                    INNER JOIN PhieuBanHang pb ON ct.MaPhieuBan = pb.MaPhieuBan
                    WHERE pb.NgayBan >= @FromDate AND pb.NgayBan < @ToDate
                    GROUP BY ct.MaHangHoa, RTRIM(ct.SizeID), RTRIM(ct.MaDeBanh)
                ),
                BomMatched AS (
                    SELECT sl.MaHangHoa,
                           sl.SizeID,
                           sl.SoLuongBan,
                           CAST(cp.SoLuong AS DECIMAL(18,4)) AS BomPerPizza,
                           ISNULL(cp.DonViID, 2) AS BomDonViID,
                           sl.SoLuongBan * CAST(cp.SoLuong AS DECIMAL(18,4)) AS TotalBomAmount
                    FROM SoldLines sl
                    INNER JOIN CongThuc_Pizza cp
                        ON RTRIM(sl.MaHangHoa) = RTRIM(cp.MaHangHoa)
                       AND sl.SizeID = RTRIM(cp.SizeID)
                    WHERE cp.NguyenLieuID = @NguyenLieuID

                    UNION ALL

                    SELECT sl.MaHangHoa,
                           sl.SizeID,
                           sl.SoLuongBan,
                           CAST(qb.TrongLuongBot AS DECIMAL(18,4)) AS BomPerPizza,
                           ISNULL(qb.DonViID, 2) AS BomDonViID,
                           sl.SoLuongBan * CAST(qb.TrongLuongBot AS DECIMAL(18,4)) AS TotalBomAmount
                    FROM SoldLines sl
                    INNER JOIN DoanhMuc_De dd ON sl.MaDeBanh = RTRIM(dd.MaDeBanh)
                    INNER JOIN QuyDinh_Bot qb
                        ON sl.SizeID = RTRIM(qb.SizeID)
                       AND RTRIM(dd.LoaiCotBanh) = RTRIM(qb.LoaiCotBanh)
                    WHERE @NguyenLieuID = 26

                    UNION ALL

                    SELECT sl.MaHangHoa,
                           sl.SizeID,
                           sl.SoLuongBan,
                           CAST(qv.SoLuongVien AS DECIMAL(18,4)) AS BomPerPizza,
                           ISNULL(qv.DonViID, 2) AS BomDonViID,
                           sl.SoLuongBan * CAST(qv.SoLuongVien AS DECIMAL(18,4)) AS TotalBomAmount
                    FROM SoldLines sl
                    INNER JOIN QuyDinh_Vien qv
                        ON sl.MaDeBanh = RTRIM(qv.MaDeBanh)
                       AND sl.SizeID = RTRIM(qv.SizeID)
                    WHERE qv.NguyenLieuID = @NguyenLieuID
                ),
                PizzaSoldTotals AS (
                    SELECT MaHangHoa, SizeID, SUM(SoLuongBan) AS TotalPizzaSold
                    FROM SoldLines
                    GROUP BY MaHangHoa, SizeID
                )
                SELECT bm.MaHangHoa,
                       ISNULL(hh.TenHangHoa, bm.MaHangHoa) AS TenHangHoa,
                       bm.SizeID,
                       SUM(bm.TotalBomAmount) AS TotalRawConsumed,
                       AVG(bm.BomPerPizza) AS AvgBomPerPizza,
                       MAX(bm.BomDonViID) AS BomDonViID,
                       ISNULL(dvt.TenDonVi, 'g') AS TenDonViBom,
                       MAX(pst.TotalPizzaSold) AS TotalSold
                FROM BomMatched bm
                INNER JOIN PizzaSoldTotals pst ON bm.MaHangHoa = pst.MaHangHoa AND bm.SizeID = pst.SizeID
                LEFT JOIN HangHoa hh ON bm.MaHangHoa = hh.MaHangHoa
                LEFT JOIN DonViTinh dvt ON bm.BomDonViID = dvt.DonViID
                GROUP BY bm.MaHangHoa, hh.TenHangHoa, bm.SizeID, dvt.TenDonVi
                ORDER BY SUM(bm.TotalBomAmount) DESC";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@FromDate", fromDate);
            cmd.Parameters.AddWithValue("@ToDate", toDate);
            cmd.Parameters.AddWithValue("@NguyenLieuID", nguyenLieuId);

            using var reader = await cmd.ExecuteReaderAsync();
            int stt = 1;
            while (await reader.ReadAsync())
            {
                var maHh = reader.GetString(0);
                var tenHh = reader.GetString(1);
                var sizeId = reader.GetString(2).Trim();
                var totalRaw = reader.GetDecimal(3);
                var avgBom = reader.GetDecimal(4);
                var bomDvId = reader.GetInt32(5);
                var tenDvBom = reader.GetString(6);
                var soLuongBan = reader.GetInt32(7);

                var totalStockConsumed = Math.Round(ConvertToStock(totalRaw, bomDvId), 3);
                var effectivePerUnit = soLuongBan > 0 ? Math.Round(totalRaw / soLuongBan, 1) : avgBom;

                var sizeLabel = sizeId.ToUpperInvariant() switch
                {
                    "L" => "Size L (12 inch)",
                    "R" => "Size M (9 inch)",
                    "M" => "Size M (9 inch)",
                    "S" => "Size S (7 inch)",
                    _ => $"Size {sizeId}"
                };

                result.Add(new MonAnTieuHaoItem
                {
                    STT = stt++,
                    MaHangHoa = maHh,
                    TenMonAn = tenHh,
                    SizeID = sizeId,
                    KichCoText = sizeLabel,
                    DinhMucBomText = $"{effectivePerUnit:0.##} {tenDvBom} / cái",
                    SoLuongDaBan = soLuongBan,
                    TongTieuHaoKho = totalStockConsumed,
                    DonViKho = donViKho
                });
            }
        }
        catch { }

        return result;
    }

    // =========================================================================
    // ĐÁNH GIÁ & DỰ BÁO 3 MÔ HÌNH: WMA (1), SES (2), HOLT (3)
    // =========================================================================

    private sealed class ThreeModelRunResult
    {
        public int PhuongPhapID { get; init; }
        public decimal? Alpha { get; init; }
        public decimal? Beta { get; init; }
        public double MaeTrain { get; init; }
        public double Mae { get; init; }
        public double Rmse { get; init; }
        public double Mape { get; init; }
        public double[] TestPredictions { get; init; } = Array.Empty<double>();
        public double NextForecast { get; init; }
    }

    /// <summary>
    /// Tổng hợp chi tiết tồn kho khả dụng theo hạn sử dụng, kết quả đánh giá và backtest 3 mô hình (WMA, SES, Holt) cho một nguyên liệu trên trang Tiêu hao và Dự báo.
    /// </summary>
    public async Task<SingleIngredientForecastDetail> GetSingleIngredientForecastDetailAsync(
        int nguyenLieuId,
        DateTime? customTrainStart = null,
        DateTime? customTrainEnd = null,
        DateTime? customTestStart = null,
        DateTime? customTestEnd = null,
        bool persistCustomEval = false)
    {
        var detail = new SingleIngredientForecastDetail
        {
            NguyenLieuID = nguyenLieuId,
            MaNguyenLieu = $"NL{nguyenLieuId:D3}"
        };

        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            // 1) Thông tin nguyên liệu + Tồn kho tổng & phân tích tồn kho khả dụng theo HSD (CT_PhieuNhap)
            const string infoSql = @"
                SELECT nl.TenNguyenLieu,
                       ISNULL(dvtNl.TenDonVi, 'kg') AS DonViKho,
                       ISNULL(nl.HanCanhBao, 7) AS HanCanhBaoNgay,
                       ROUND(ISNULL(tk.SoLuongTon, 0) *
                             CASE
                                 WHEN ISNULL(tk.DonViID, nl.DonViID) = nl.DonViID THEN 1.0
                                 ELSE ISNULL(qdTk.HeSo, 1.0) / NULLIF(ISNULL(qdNl.HeSo, 1.0), 0)
                             END, 2) AS TonKhoChuan,
                       ISNULL(lo.HasActiveLots, 0) AS HasActiveLots,
                       ROUND(ISNULL(lo.TonDaHetHan, 0), 2) AS TonDaHetHan,
                       ROUND(ISNULL(lo.TonSapHetHan, 0), 2) AS TonSapHetHan,
                       ROUND(ISNULL(lo.TonKhaDungLo, 0), 2) AS TonKhaDungLo,
                       ISNULL(lo.SoLoHetHan, 0) AS SoLoHetHan,
                       ISNULL(lo.SoLoSapHetHan, 0) AS SoLoSapHetHan,
                       lo.HsdGanNhat
                FROM NguyenLieu nl
                LEFT JOIN DonViTinh dvtNl ON nl.DonViID = dvtNl.DonViID
                LEFT JOIN TonKho tk ON nl.NguyenLieuID = tk.NguyenLieuID
                LEFT JOIN QuyDoiDonVi qdTk ON qdTk.NguyenLieuID = nl.NguyenLieuID AND qdTk.DonViID = tk.DonViID
                LEFT JOIN QuyDoiDonVi qdNl ON qdNl.NguyenLieuID = nl.NguyenLieuID AND qdNl.DonViID = nl.DonViID
                OUTER APPLY (
                    SELECT
                        CASE WHEN COUNT(*) > 0 THEN 1 ELSE 0 END AS HasActiveLots,
                        SUM(CASE
                            WHEN ct.HSD IS NOT NULL AND ct.HSD < CAST(GETDATE() AS DATE) THEN
                                CASE
                                    WHEN ISNULL(ct.DonViID, nl2.DonViID) = nl2.DonViID THEN ct.SoLuongCon
                                    ELSE ct.SoLuongCon * ISNULL(qdCt.HeSo, ISNULL(NULLIF(ct.HeSo, 0), 1.0)) / NULLIF(ISNULL(qdNl2.HeSo, 1.0), 0)
                                END
                            ELSE 0
                        END) AS TonDaHetHan,
                        SUM(CASE
                            WHEN ct.HSD IS NOT NULL
                             AND ct.HSD >= CAST(GETDATE() AS DATE)
                             AND ct.HSD <= DATEADD(DAY, ISNULL(nl2.HanCanhBao, 7), CAST(GETDATE() AS DATE)) THEN
                                CASE
                                    WHEN ISNULL(ct.DonViID, nl2.DonViID) = nl2.DonViID THEN ct.SoLuongCon
                                    ELSE ct.SoLuongCon * ISNULL(qdCt.HeSo, ISNULL(NULLIF(ct.HeSo, 0), 1.0)) / NULLIF(ISNULL(qdNl2.HeSo, 1.0), 0)
                                END
                            ELSE 0
                        END) AS TonSapHetHan,
                        SUM(CASE
                            WHEN ct.HSD IS NULL
                              OR ct.HSD > DATEADD(DAY, ISNULL(nl2.HanCanhBao, 7), CAST(GETDATE() AS DATE)) THEN
                                CASE
                                    WHEN ISNULL(ct.DonViID, nl2.DonViID) = nl2.DonViID THEN ct.SoLuongCon
                                    ELSE ct.SoLuongCon * ISNULL(qdCt.HeSo, ISNULL(NULLIF(ct.HeSo, 0), 1.0)) / NULLIF(ISNULL(qdNl2.HeSo, 1.0), 0)
                                END
                            ELSE 0
                        END) AS TonKhaDungLo,
                        SUM(CASE WHEN ct.HSD IS NOT NULL AND ct.HSD < CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END) AS SoLoHetHan,
                        SUM(CASE WHEN ct.HSD IS NOT NULL AND ct.HSD >= CAST(GETDATE() AS DATE) AND ct.HSD <= DATEADD(DAY, ISNULL(nl2.HanCanhBao, 7), CAST(GETDATE() AS DATE)) THEN 1 ELSE 0 END) AS SoLoSapHetHan,
                        MIN(ct.HSD) AS HsdGanNhat
                    FROM CT_PhieuNhap ct
                    INNER JOIN PhieuNhap pn ON ct.PhieuNhapID = pn.PhieuNhapID
                    INNER JOIN NguyenLieu nl2 ON nl2.NguyenLieuID = ct.NguyenLieuID
                    LEFT JOIN QuyDoiDonVi qdCt ON qdCt.NguyenLieuID = ct.NguyenLieuID AND qdCt.DonViID = ct.DonViID
                    LEFT JOIN QuyDoiDonVi qdNl2 ON qdNl2.NguyenLieuID = nl2.NguyenLieuID AND qdNl2.DonViID = nl2.DonViID
                    WHERE ct.NguyenLieuID = nl.NguyenLieuID
                      AND pn.TrangThai = 2
                      AND ct.SoLuongCon > 0
                ) lo
                WHERE nl.NguyenLieuID = @NlId";

            using (var infoCmd = new SqlCommand(infoSql, conn))
            {
                infoCmd.Parameters.AddWithValue("@NlId", nguyenLieuId);
                using var r = await infoCmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    detail.TenNguyenLieu = r.GetString(0);
                    detail.DonViKho = r.GetString(1);
                    detail.HanCanhBaoNgay = r.GetInt32(2);
                    detail.TonKhoHienTai = r.GetDecimal(3);
                    detail.HasActiveLots = r.GetInt32(4) == 1;
                    detail.TonDaHetHan = r.GetDecimal(5);
                    detail.TonSapHetHan = r.GetDecimal(6);
                    var tonKhaDungLo = r.GetDecimal(7);
                    detail.SoLoHetHan = r.GetInt32(8);
                    detail.SoLoSapHetHan = r.GetInt32(9);
                    detail.HsdGanNhat = r.IsDBNull(10) ? null : r.GetDateTime(10);

                    // Tồn kho khả dụng chỉ tính các lô còn hạn an toàn (> HanCanhBao ngày)
                    detail.TonKhoKhaDung = detail.HasActiveLots
                        ? Math.Min(detail.TonKhoHienTai, Math.Max(0m, tonKhaDungLo))
                        : detail.TonKhoHienTai;
                }
            }

            // 2) Đọc toàn bộ chuỗi lịch sử tiêu hao của nguyên liệu từ SQL
            var allDates = new List<DateTime>();
            var allVals = new List<double>();
            using (var thCmd = new SqlCommand(@"
                SELECT KyTieuHao, SoLuongTieuHao
                FROM DuLieuTieuHao
                WHERE NguyenLieuID = @NlId
                ORDER BY KyTieuHao ASC", conn))
            {
                thCmd.Parameters.AddWithValue("@NlId", nguyenLieuId);
                using var r = await thCmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    var d = r.GetDateTime(0);
                    allDates.Add(new DateTime(d.Year, d.Month, 1));
                    allVals.Add((double)r.GetDecimal(1));
                }
            }

            if (allDates.Count == 0)
                return detail;

            // Bù tháng rỗng (giá trị 0) nếu chuỗi tiêu hao bị ngắt quãng giữa kỳ đầu và kỳ cuối
            FillMonthlyGaps(allDates, allVals);

            var latestKy = allDates[^1];
            var nextKy = latestKy.AddMonths(1);
            detail.LatestActualKy = latestKy;
            detail.NextForecastKy = nextKy;
            detail.LastKyActual = (decimal)allVals[^1];

            // Không chạy đánh giá chồng lấn Train == Test khi nguyên liệu mới chưa đủ tối thiểu 3 tháng dữ liệu
            if (allDates.Count < 3)
                return detail;

            // 3) Nếu người dùng bấm "Chạy đánh giá" HOẶC nguyên liệu chưa có bản ghi đánh giá trong DanhGiaDuBao
            var savedBatch = !persistCustomEval && !customTrainStart.HasValue
                ? await LoadLatestEvalBatchAsync(conn, nguyenLieuId)
                : new Dictionary<int, DanhGiaDuBao>();

            bool mustRunAndPersist = persistCustomEval || savedBatch.Count < 3;

            if (mustRunAndPersist)
            {
                var (defTrEndIdx, defTeStartIdx) = DefaultSplitIndices(allDates.Count);
                DateTime trStartReq = customTrainStart ?? allDates[0];
                DateTime trEndReq = customTrainEnd ?? allDates[defTrEndIdx];
                DateTime teStartReq = customTestStart ?? allDates[defTeStartIdx];
                DateTime teEndReq = customTestEnd ?? latestKy;

                int idxStart = FindNearestIndex(allDates, trStartReq);
                int idxTrEnd = Math.Max(idxStart, FindNearestIndex(allDates, trEndReq));
                int idxTeStart = Math.Max(idxTrEnd + 1, FindNearestIndex(allDates, teStartReq));
                if (idxTeStart >= allDates.Count) idxTeStart = allDates.Count - 1;
                if (idxTrEnd >= idxTeStart && idxTeStart > idxStart) idxTrEnd = idxTeStart - 1;
                int idxTeEnd = Math.Max(idxTeStart, FindNearestIndex(allDates, teEndReq));

                savedBatch = await EvaluateAndPersistThreeModelsAsync(
                    conn, nguyenLieuId, allDates, allVals, idxStart, idxTrEnd, idxTeStart, idxTeEnd);
            }

            // 4) Đọc dữ liệu từ lần đánh giá đang áp dụng trong DanhGiaDuBao & DuBao
            var refDg = savedBatch.Values.First();
            DateTime trStart = new DateTime(refDg.TuKyTrain.Year, refDg.TuKyTrain.Month, 1);
            DateTime trEnd = new DateTime(refDg.DenKyTrain.Year, refDg.DenKyTrain.Month, 1);
            DateTime teStart = new DateTime(refDg.TuKyTest.Year, refDg.TuKyTest.Month, 1);
            DateTime teEnd = new DateTime(refDg.DenKyTest.Year, refDg.DenKyTest.Month, 1);

            int fIdxStart = FindNearestIndex(allDates, trStart);
            int fIdxTrEnd = Math.Max(fIdxStart, FindNearestIndex(allDates, trEnd));
            int fIdxTeStart = Math.Max(fIdxTrEnd + 1, FindNearestIndex(allDates, teStart));
            if (fIdxTeStart >= allDates.Count) fIdxTeStart = allDates.Count - 1;
            int fIdxTeEnd = Math.Max(fIdxTeStart, FindNearestIndex(allDates, teEnd));

            detail.TrainStart = allDates[fIdxStart];
            detail.TrainEnd = allDates[fIdxTrEnd];
            detail.TestStart = allDates[fIdxTeStart];
            detail.TestEnd = allDates[fIdxTeEnd];
            detail.TrainMonthsCount = fIdxTrEnd - fIdxStart + 1;
            detail.TestMonthsCount = fIdxTeEnd - fIdxTeStart + 1;

            int testCount = fIdxTeEnd - fIdxTeStart + 1;
            detail.TestActualValues = new double[testCount];
            var testDateList = new List<DateTime>(testCount);
            for (int i = 0; i < testCount; i++)
            {
                var d = allDates[fIdxTeStart + i];
                testDateList.Add(d);
                detail.TestMonthLabels.Add($"{d:MM/yyyy}");
                detail.TestActualValues[i] = Math.Round(allVals[fIdxTeStart + i], 2);
            }

            // Đọc các bản ghi dự báo tập kiểm tra (Trường hợp 1) từ bảng DuBao theo DanhGiaID
            var savedTestPreds = await LoadSavedTestForecastsByDanhGiaIdsAsync(
                conn, savedBatch.Values.Select(x => x.DanhGiaID).ToList());

            // Tìm phương pháp đang được chọn (LaMoHinhDuocChon = 1) và phương pháp tối ưu (MAE -> RMSE -> MAPE nhỏ nhất)
            int optimalPp = savedBatch.Values
                .OrderBy(x => x.MAE ?? decimal.MaxValue)
                .ThenBy(x => x.RMSE ?? decimal.MaxValue)
                .ThenBy(x => x.MAPE ?? decimal.MaxValue)
                .First().PhuongPhapID;

            int activePp = savedBatch.Values.FirstOrDefault(x => x.LaMoHinhDuocChon)?.PhuongPhapID ?? optimalPp;
            detail.OptimalPhuongPhapID = optimalPp;
            detail.ActivePhuongPhapID = activePp;

            // Đảm bảo đã có bản ghi dự báo kỳ tiếp theo (Trường hợp 2) cho mô hình đang chọn
            var activeDg = savedBatch[activePp];
            decimal? savedNextActive = await LoadSavedNextForecastAsync(conn, nguyenLieuId, activeDg.DanhGiaID, nextKy);

            foreach (int ppId in new[] { ForecastMethodHelper.WmaId, ForecastMethodHelper.SesId, ForecastMethodHelper.HoltId })
            {
                if (!savedBatch.TryGetValue(ppId, out var dg)) continue;

                // Lấy đường dự báo tập Test từ bảng DuBao (fallback tính theo tham số Alpha/Beta đã lưu nếu thiếu tháng)
                var preds = new double[testCount];
                double[]? fallbackPreds = null;
                savedTestPreds.TryGetValue(dg.DanhGiaID, out var byDate);

                for (int i = 0; i < testCount; i++)
                {
                    if (byDate != null && byDate.TryGetValue(testDateList[i], out var dbVal))
                    {
                        preds[i] = Math.Round((double)dbVal, 2);
                    }
                    else
                    {
                        fallbackPreds ??= ComputePredictionsWithFixedParams(allVals, fIdxStart, ppId, dg.Alpha, dg.Beta).Preds;
                        preds[i] = Math.Round(fallbackPreds[fIdxTeStart + i], 2);
                    }
                }

                // Tính dự báo kỳ tiếp theo dựa trên dữ liệu tiêu hao lịch sử mới nhất + tham số tối ưu đã lưu
                double computedNext = ComputePredictionsWithFixedParams(allVals, fIdxStart, ppId, dg.Alpha, dg.Beta).NextForecast;
                decimal nextF = (ppId == activePp && savedNextActive.HasValue)
                    ? Math.Round(savedNextActive.Value, 2)
                    : Math.Round((decimal)computedNext, 2);

                // Nếu là mô hình đang chọn mà chưa có bản ghi kỳ tiếp theo trong DuBao -> lưu ngay theo Trường hợp 2
                if (ppId == activePp && !savedNextActive.HasValue)
                {
                    await SaveNextPeriodForecastRowAsync(conn, nguyenLieuId, ppId, dg.DanhGiaID, nextKy, Math.Round((decimal)computedNext, 3));
                    nextF = Math.Round((decimal)computedNext, 2);
                }

                detail.Models[ppId] = new ModelEvalSummary
                {
                    DanhGiaID = dg.DanhGiaID,
                    PhuongPhapID = ppId,
                    DonViKho = detail.DonViKho,
                    Alpha = dg.Alpha,
                    Beta = dg.Beta,
                    MaeTrain = Math.Round(dg.MAE_Train ?? 0m, 2),
                    LaMoHinhDuocChon = dg.LaMoHinhDuocChon,
                    NextForecast = nextF,
                    Mae = Math.Round(dg.MAE ?? 0m, 2),
                    Rmse = Math.Round(dg.RMSE ?? 0m, 2),
                    Mape = Math.Round(dg.MAPE ?? 0m, 2),
                    TestPredictions = preds
                };
            }

            // Tạo danh sách các dòng đối chiếu từng tháng kiểm thử (3 mô hình: WMA, SES, Holt)
            for (int i = 0; i < testCount; i++)
            {
                decimal act = (decimal)detail.TestActualValues[i];
                detail.MonthRows.Add(new BacktestMonthRow
                {
                    ThangText = detail.TestMonthLabels[i],
                    Actual = act,
                    DonViKho = detail.DonViKho,
                    Wma = new ModelCellValue
                    {
                        Forecast = detail.Models.TryGetValue(ForecastMethodHelper.WmaId, out var mw) ? (decimal)mw.TestPredictions[i] : 0m,
                        Actual = act,
                        DonViKho = detail.DonViKho
                    },
                    Ses = new ModelCellValue
                    {
                        Forecast = detail.Models.TryGetValue(ForecastMethodHelper.SesId, out var ms) ? (decimal)ms.TestPredictions[i] : 0m,
                        Actual = act,
                        DonViKho = detail.DonViKho
                    },
                    Holt = new ModelCellValue
                    {
                        Forecast = detail.Models.TryGetValue(ForecastMethodHelper.HoltId, out var mh) ? (decimal)mh.TestPredictions[i] : 0m,
                        Actual = act,
                        DonViKho = detail.DonViKho
                    }
                });
            }

            // 5) Đọc kết quả dự báo tháng vừa rồi (latestKy) của mô hình được chọn từ bảng DuBao + DanhGiaDuBao
            using (var lastKyCmd = new SqlCommand(@"
                SELECT TOP 1 db.PhuongPhapID, dg.Alpha, dg.Beta, db.SoLuongDuBao
                FROM DuBao db
                INNER JOIN DanhGiaDuBao dg ON db.DanhGiaID = dg.DanhGiaID
                WHERE db.NguyenLieuID = @NlId
                  AND db.KyDuBao = @LatestKy
                  AND db.TrangThai = 1
                  AND dg.LaMoHinhDuocChon = 1
                ORDER BY db.NgayDuBao DESC, db.DuBaoID DESC", conn))
            {
                lastKyCmd.Parameters.AddWithValue("@NlId", nguyenLieuId);
                lastKyCmd.Parameters.AddWithValue("@LatestKy", latestKy);
                using var r = await lastKyCmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    int lPid = r.GetInt32(0);
                    decimal? lAlpha = r.IsDBNull(1) ? null : r.GetDecimal(1);
                    decimal? lBeta = r.IsDBNull(2) ? null : r.GetDecimal(2);
                    detail.HasLastKyData = true;
                    detail.LastKyMethodName = ForecastMethodHelper.ToDisplayWithParams(lPid, lAlpha, lBeta);
                    detail.LastKyForecast = Math.Round(r.GetDecimal(3), 2);
                }
            }
        }
        catch { }

        return detail;
    }

    /// <summary>
    /// Cập nhật mô hình được chọn làm chính (LaMoHinhDuocChon = 1 trong DanhGiaDuBao)
    /// và lưu bản ghi dự báo kỳ tiếp theo (Trường hợp 2) vào bảng DuBao liên kết qua DanhGiaID.
    /// </summary>
    public async Task<bool> SetActiveForecastModelAsync(
        int nguyenLieuId,
        int chosenDanhGiaId,
        int phuongPhapId,
        DateTime nextKyDuBao,
        decimal nextForecastValue)
    {
        var kyNext = new DateTime(nextKyDuBao.Year, nextKyDuBao.Month, 1);
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();
            try
            {
                // Bước 1: Đánh dấu LaMoHinhDuocChon = 1 cho bản ghi DanhGiaDuBao được chọn (các bản ghi khác của nguyên liệu = 0)
                using (var updDg = new SqlCommand(@"
                    UPDATE DanhGiaDuBao
                    SET LaMoHinhDuocChon = CASE WHEN DanhGiaID = @DgId THEN 1 ELSE 0 END
                    WHERE NguyenLieuID = @NlId", conn, tx))
                {
                    updDg.Parameters.AddWithValue("@DgId", chosenDanhGiaId);
                    updDg.Parameters.AddWithValue("@NlId", nguyenLieuId);
                    await updDg.ExecuteNonQueryAsync();
                }

                // Bước 2: Vô hiệu hóa bản ghi dự báo kỳ tiếp theo cũ (nếu có) và lưu bản ghi dự báo kỳ tiếp theo mới theo mô hình đã chọn
                using (var deactCmd = new SqlCommand(@"
                    UPDATE DuBao
                    SET TrangThai = 0
                    WHERE NguyenLieuID = @NlId AND KyDuBao = @KyNext AND TrangThai = 1", conn, tx))
                {
                    deactCmd.Parameters.AddWithValue("@NlId", nguyenLieuId);
                    deactCmd.Parameters.AddWithValue("@KyNext", kyNext);
                    await deactCmd.ExecuteNonQueryAsync();
                }

                using (var insDb = new SqlCommand(@"
                    INSERT INTO DuBao (NguyenLieuID, PhuongPhapID, DanhGiaID, KyDuBao, SoLuongDuBao, NgayDuBao, TrangThai)
                    VALUES (@NlId, @PpId, @DgId, @KyNext, @Val, GETDATE(), 1)", conn, tx))
                {
                    insDb.Parameters.AddWithValue("@NlId", nguyenLieuId);
                    insDb.Parameters.AddWithValue("@PpId", phuongPhapId);
                    insDb.Parameters.AddWithValue("@DgId", chosenDanhGiaId);
                    insDb.Parameters.AddWithValue("@KyNext", kyNext);
                    insDb.Parameters.AddWithValue("@Val", Math.Round(Math.Max(0m, nextForecastValue), 3));
                    await insDb.ExecuteNonQueryAsync();
                }

                tx.Commit();
                return true;
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Đọc lịch sử dự báo của một nguyên liệu qua các kỳ từ bảng DuBao kết nối DanhGiaDuBao (LaMoHinhDuocChon = 1).
    /// </summary>
    public async Task<List<LichSuDuBaoRow>> GetLichSuDuBaoAsync(int nguyenLieuId, string donViKho)
    {
        var rows = new List<LichSuDuBaoRow>();
        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            const string sql = @"
                SELECT db.KyDuBao,
                       db.NgayDuBao,
                       db.PhuongPhapID,
                       dg.Alpha,
                       dg.Beta,
                       db.SoLuongDuBao,
                       th.SoLuongTieuHao
                FROM DuBao db
                INNER JOIN DanhGiaDuBao dg ON db.DanhGiaID = dg.DanhGiaID
                LEFT JOIN DuLieuTieuHao th ON th.NguyenLieuID = db.NguyenLieuID AND th.KyTieuHao = db.KyDuBao
                WHERE db.NguyenLieuID = @NlId
                  AND dg.LaMoHinhDuocChon = 1
                  AND db.TrangThai = 1
                ORDER BY db.KyDuBao DESC, db.DuBaoID DESC";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@NlId", nguyenLieuId);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                var ky = r.GetDateTime(0);
                var ngayDb = r.IsDBNull(1) ? ky.AddDays(-1) : r.GetDateTime(1);
                int ppId = r.GetInt32(2);
                decimal? alpha = r.IsDBNull(3) ? null : r.GetDecimal(3);
                decimal? beta = r.IsDBNull(4) ? null : r.GetDecimal(4);
                decimal duBao = Math.Round(r.GetDecimal(5), 2);
                bool isPending = r.IsDBNull(6);

                string thucTeStr = "--";
                string saiSoStr = "--";
                string apeStr = "--";

                if (!isPending)
                {
                    decimal thucTe = Math.Round(r.GetDecimal(6), 2);
                    decimal saiSo = Math.Abs(thucTe - duBao);
                    decimal ape = thucTe > 0.001m ? Math.Round(saiSo / thucTe * 100m, 2) : 0m;
                    thucTeStr = $"{thucTe:N2} {donViKho}";
                    saiSoStr = $"{saiSo:N2} {donViKho}";
                    apeStr = $"{ape:N2}%";
                }

                rows.Add(new LichSuDuBaoRow
                {
                    KyDuBao = ky,
                    IsPending = isPending,
                    NgayThucHienText = $"{ngayDb:dd/MM/yyyy}",
                    TenPhuongPhap = ForecastMethodHelper.ToDisplayWithParams(ppId, alpha, beta),
                    TieuHaoDuBaoText = $"{duBao:N2} {donViKho}",
                    TieuHaoThucTeText = thucTeStr,
                    SaiSoLechText = saiSoStr,
                    ApeText = apeStr
                });
            }
        }
        catch { }

        return rows;
    }

    /// <summary>
    /// Lấy danh sách kết quả dự báo nhu cầu kỳ tới của mô hình đang chọn kèm phân tích tồn kho khả dụng và hạn sử dụng cho trang Tiêu hao và Dự báo.
    /// </summary>
    public async Task<List<KetQuaDuBaoItem>> RunHoltWintersForecastAsync(DateTime currentKy, int? filterNguyenLieuId = null)
    {
        var results = new List<KetQuaDuBaoItem>();
        var kyEnd = new DateTime(currentKy.Year, currentKy.Month, 1);
        var kyForecast = kyEnd.AddMonths(1);

        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            var sql = @"
                SELECT nl.NguyenLieuID,
                       nl.TenNguyenLieu,
                       ISNULL(dvt.TenDonVi, 'kg') AS TenDonVi,
                       ROUND(ISNULL(tk.SoLuongTon, 0) *
                             CASE
                                 WHEN ISNULL(tk.DonViID, nl.DonViID) = nl.DonViID THEN 1.0
                                 ELSE ISNULL(qdTk.HeSo, 1.0) / NULLIF(ISNULL(qdNl.HeSo, 1.0), 0)
                             END, 2) AS SoLuongTon,
                       ISNULL(thCur.SoLuongTieuHao, 0) AS TieuHaoHienTai,
                       ISNULL(dbChon.PhuongPhapID, 1) AS ChonPpId,
                       dbChon.Alpha AS ChonAlpha,
                       dbChon.Beta AS ChonBeta,
                       ISNULL(dbChon.SoLuongDuBao, 0) AS ChonVal,
                       ISNULL(dbChon.MAE, 0) AS ChonMae,
                       ISNULL(dbChon.RMSE, 0) AS ChonRmse,
                       ISNULL(dbChon.MAPE, 0) AS ChonMape,
                       ISNULL(nl.HanCanhBao, 7) AS HanCanhBaoNgay,
                       ISNULL(lo.HasActiveLots, 0) AS HasActiveLots,
                       ROUND(ISNULL(lo.TonDaHetHan, 0), 2) AS TonDaHetHan,
                       ROUND(ISNULL(lo.TonSapHetHan, 0), 2) AS TonSapHetHan,
                       ROUND(ISNULL(lo.TonKhaDungLo, 0), 2) AS TonKhaDungLo,
                       lo.HsdGanNhat
                FROM NguyenLieu nl
                LEFT JOIN DonViTinh dvt ON nl.DonViID = dvt.DonViID
                LEFT JOIN TonKho tk ON nl.NguyenLieuID = tk.NguyenLieuID
                LEFT JOIN QuyDoiDonVi qdTk ON qdTk.NguyenLieuID = nl.NguyenLieuID AND qdTk.DonViID = tk.DonViID
                LEFT JOIN QuyDoiDonVi qdNl ON qdNl.NguyenLieuID = nl.NguyenLieuID AND qdNl.DonViID = nl.DonViID
                LEFT JOIN DuLieuTieuHao thCur ON nl.NguyenLieuID = thCur.NguyenLieuID AND thCur.KyTieuHao = @KyEnd
                OUTER APPLY (
                    SELECT
                        CASE WHEN COUNT(*) > 0 THEN 1 ELSE 0 END AS HasActiveLots,
                        SUM(CASE
                            WHEN ct.HSD IS NOT NULL AND ct.HSD < CAST(GETDATE() AS DATE) THEN
                                CASE
                                    WHEN ISNULL(ct.DonViID, nl2.DonViID) = nl2.DonViID THEN ct.SoLuongCon
                                    ELSE ct.SoLuongCon * ISNULL(qdCt.HeSo, ISNULL(NULLIF(ct.HeSo, 0), 1.0)) / NULLIF(ISNULL(qdNl2.HeSo, 1.0), 0)
                                END
                            ELSE 0
                        END) AS TonDaHetHan,
                        SUM(CASE
                            WHEN ct.HSD IS NOT NULL
                             AND ct.HSD >= CAST(GETDATE() AS DATE)
                             AND ct.HSD <= DATEADD(DAY, ISNULL(nl2.HanCanhBao, 7), CAST(GETDATE() AS DATE)) THEN
                                CASE
                                    WHEN ISNULL(ct.DonViID, nl2.DonViID) = nl2.DonViID THEN ct.SoLuongCon
                                    ELSE ct.SoLuongCon * ISNULL(qdCt.HeSo, ISNULL(NULLIF(ct.HeSo, 0), 1.0)) / NULLIF(ISNULL(qdNl2.HeSo, 1.0), 0)
                                END
                            ELSE 0
                        END) AS TonSapHetHan,
                        SUM(CASE
                            WHEN ct.HSD IS NULL
                              OR ct.HSD > DATEADD(DAY, ISNULL(nl2.HanCanhBao, 7), CAST(GETDATE() AS DATE)) THEN
                                CASE
                                    WHEN ISNULL(ct.DonViID, nl2.DonViID) = nl2.DonViID THEN ct.SoLuongCon
                                    ELSE ct.SoLuongCon * ISNULL(qdCt.HeSo, ISNULL(NULLIF(ct.HeSo, 0), 1.0)) / NULLIF(ISNULL(qdNl2.HeSo, 1.0), 0)
                                END
                            ELSE 0
                        END) AS TonKhaDungLo,
                        MIN(ct.HSD) AS HsdGanNhat
                    FROM CT_PhieuNhap ct
                    INNER JOIN PhieuNhap pn ON ct.PhieuNhapID = pn.PhieuNhapID
                    INNER JOIN NguyenLieu nl2 ON nl2.NguyenLieuID = ct.NguyenLieuID
                    LEFT JOIN QuyDoiDonVi qdCt ON qdCt.NguyenLieuID = ct.NguyenLieuID AND qdCt.DonViID = ct.DonViID
                    LEFT JOIN QuyDoiDonVi qdNl2 ON qdNl2.NguyenLieuID = nl2.NguyenLieuID AND qdNl2.DonViID = nl2.DonViID
                    WHERE ct.NguyenLieuID = nl.NguyenLieuID
                      AND pn.TrangThai = 2
                      AND ct.SoLuongCon > 0
                ) lo
                OUTER APPLY (
                    SELECT TOP 1 db.PhuongPhapID, dg.Alpha, dg.Beta, db.SoLuongDuBao, dg.MAE, dg.RMSE, dg.MAPE
                    FROM DuBao db
                    INNER JOIN DanhGiaDuBao dg ON db.DanhGiaID = dg.DanhGiaID
                    WHERE db.NguyenLieuID = nl.NguyenLieuID
                      AND db.KyDuBao = @KyDuBao
                      AND db.TrangThai = 1
                      AND dg.LaMoHinhDuocChon = 1
                    ORDER BY db.NgayDuBao DESC, db.DuBaoID DESC
                ) dbChon
                WHERE ISNULL(nl.TrangThai, 1) = 1";

            if (filterNguyenLieuId.HasValue)
                sql += " AND nl.NguyenLieuID = @NlId";
            sql += " ORDER BY nl.NguyenLieuID";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@KyEnd", kyEnd);
            cmd.Parameters.AddWithValue("@KyDuBao", kyForecast);
            if (filterNguyenLieuId.HasValue)
                cmd.Parameters.AddWithValue("@NlId", filterNguyenLieuId.Value);

            using var r = await cmd.ExecuteReaderAsync();
            int stt = 1;
            while (await r.ReadAsync())
            {
                int id = r.GetInt32(0);
                int ppId = r.GetInt32(5);
                decimal? alpha = r.IsDBNull(6) ? null : r.GetDecimal(6);
                decimal? beta = r.IsDBNull(7) ? null : r.GetDecimal(7);
                decimal tonKhoChuan = r.GetDecimal(3);
                int hanCanhBao = r.GetInt32(12);
                bool hasActiveLots = r.GetInt32(13) == 1;
                decimal tonDaHetHan = r.GetDecimal(14);
                decimal tonSapHetHan = r.GetDecimal(15);
                decimal tonKhaDungLo = r.GetDecimal(16);
                DateTime? hsdGanNhat = r.IsDBNull(17) ? null : r.GetDateTime(17);
                decimal tonKhaDung = hasActiveLots
                    ? Math.Min(tonKhoChuan, Math.Max(0m, tonKhaDungLo))
                    : tonKhoChuan;

                results.Add(new KetQuaDuBaoItem
                {
                    STT = stt++,
                    NguyenLieuID = id,
                    MaNguyenLieu = $"NL{id:D3}",
                    TenNguyenLieu = r.GetString(1),
                    DonViKho = r.GetString(2),
                    TonKhoHienTai = tonKhoChuan,
                    TonKhoKhaDung = tonKhaDung,
                    TonDaHetHan = tonDaHetHan,
                    TonSapHetHan = tonSapHetHan,
                    HanCanhBaoNgay = hanCanhBao,
                    HsdGanNhat = hsdGanNhat,
                    TieuHaoKyHienTai = Math.Round(r.GetDecimal(4), 2),
                    PhuongPhapDuocChon = ForecastMethodHelper.ToDisplayWithParams(ppId, alpha, beta),
                    SoLuongDuBaoChon = Math.Round(r.GetDecimal(8), 2),
                    MaeChon = Math.Round(r.GetDecimal(9), 2),
                    RmseChon = Math.Round(r.GetDecimal(10), 2),
                    MapeChon = Math.Round(r.GetDecimal(11), 2)
                });
            }
        }
        catch { }

        return results;
    }

    // =========================================================================
    // TRUY XUẤT & LƯU TRỮ CSDL THEO QUY TRÌNH ĐÁNH GIÁ - DỰ BÁO (2 TRƯỜNG HỢP)
    // =========================================================================

    /// <summary>
    /// Đọc bản ghi đánh giá mới nhất của từng phương pháp dự báo (WMA, SES, Holt) cho một nguyên liệu từ bảng DanhGiaDuBao.
    /// </summary>
    private async Task<Dictionary<int, DanhGiaDuBao>> LoadLatestEvalBatchAsync(SqlConnection conn, int nguyenLieuId)
    {
        var map = new Dictionary<int, DanhGiaDuBao>();
        const string sql = @"
            WITH Ranked AS (
                SELECT DanhGiaID, NguyenLieuID, PhuongPhapID,
                       TuKyTrain, DenKyTrain, TuKyTest, DenKyTest,
                       Alpha, Beta, MAE_Train, MAE, RMSE, MAPE,
                       LaMoHinhDuocChon, NgayDanhGia,
                       ROW_NUMBER() OVER (PARTITION BY PhuongPhapID ORDER BY NgayDanhGia DESC, DanhGiaID DESC) AS rn
                FROM DanhGiaDuBao
                WHERE NguyenLieuID = @NlId AND PhuongPhapID IN (1, 2, 3)
            )
            SELECT DanhGiaID, NguyenLieuID, PhuongPhapID,
                   TuKyTrain, DenKyTrain, TuKyTest, DenKyTest,
                   Alpha, Beta, MAE_Train, MAE, RMSE, MAPE,
                   LaMoHinhDuocChon, NgayDanhGia
            FROM Ranked
            WHERE rn = 1
            ORDER BY PhuongPhapID ASC";

        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@NlId", nguyenLieuId);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var dg = new DanhGiaDuBao
            {
                DanhGiaID = r.GetInt32(0),
                NguyenLieuID = r.GetInt32(1),
                PhuongPhapID = r.GetInt32(2),
                TuKyTrain = r.GetDateTime(3),
                DenKyTrain = r.GetDateTime(4),
                TuKyTest = r.GetDateTime(5),
                DenKyTest = r.GetDateTime(6),
                Alpha = r.IsDBNull(7) ? null : r.GetDecimal(7),
                Beta = r.IsDBNull(8) ? null : r.GetDecimal(8),
                MAE_Train = r.IsDBNull(9) ? null : r.GetDecimal(9),
                MAE = r.IsDBNull(10) ? null : r.GetDecimal(10),
                RMSE = r.IsDBNull(11) ? null : r.GetDecimal(11),
                MAPE = r.IsDBNull(12) ? null : r.GetDecimal(12),
                LaMoHinhDuocChon = !r.IsDBNull(13) && r.GetBoolean(13),
                NgayDanhGia = r.IsDBNull(14) ? DateTime.Now : r.GetDateTime(14)
            };
            map[dg.PhuongPhapID] = dg;
        }
        return map;
    }

    /// <summary>
    /// Đọc các giá trị dự báo trên tập kiểm tra đã lưu trong bảng DuBao theo danh sách mã đánh giá DanhGiaID.
    /// </summary>
    private async Task<Dictionary<int, Dictionary<DateTime, decimal>>> LoadSavedTestForecastsByDanhGiaIdsAsync(
        SqlConnection conn, List<int> danhGiaIds)
    {
        var map = new Dictionary<int, Dictionary<DateTime, decimal>>();
        if (danhGiaIds.Count == 0) return map;

        var idParams = danhGiaIds.Select((id, i) => new SqlParameter($"@Dg{i}", id)).ToArray();
        var inClause = string.Join(",", idParams.Select(p => p.ParameterName));
        var sql = $@"
            SELECT DanhGiaID, KyDuBao, SoLuongDuBao
            FROM DuBao
            WHERE DanhGiaID IN ({inClause}) AND TrangThai = 1
            ORDER BY KyDuBao ASC";

        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddRange(idParams);
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            int dgId = r.GetInt32(0);
            var d = r.GetDateTime(1);
            var ky = new DateTime(d.Year, d.Month, 1);
            decimal val = r.GetDecimal(2);
            if (!map.TryGetValue(dgId, out var dict))
            {
                dict = new Dictionary<DateTime, decimal>();
                map[dgId] = dict;
            }
            dict[ky] = val;
        }
        return map;
    }

    /// <summary>
    /// Truy vấn giá trị dự báo đang hoạt động cho kỳ tiếp theo của một nguyên liệu theo DanhGiaID từ bảng DuBao.
    /// </summary>
    private async Task<decimal?> LoadSavedNextForecastAsync(SqlConnection conn, int nguyenLieuId, int danhGiaId, DateTime kyNext)
    {
        const string sql = @"
            SELECT TOP 1 SoLuongDuBao
            FROM DuBao
            WHERE NguyenLieuID = @NlId
              AND DanhGiaID = @DgId
              AND KyDuBao = @KyNext
              AND TrangThai = 1
            ORDER BY DuBaoID DESC";
        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@NlId", nguyenLieuId);
        cmd.Parameters.AddWithValue("@DgId", danhGiaId);
        cmd.Parameters.AddWithValue("@KyNext", kyNext);
        var obj = await cmd.ExecuteScalarAsync();
        return (obj != null && obj != DBNull.Value) ? Convert.ToDecimal(obj) : null;
    }

    /// <summary>
    /// Vô hiệu hóa dự báo cũ cùng kỳ và lưu bản ghi dự báo kỳ tiếp theo mới vào bảng DuBao trong một giao dịch.
    /// </summary>
    private async Task SaveNextPeriodForecastRowAsync(
        SqlConnection conn, int nguyenLieuId, int phuongPhapId, int danhGiaId, DateTime kyNext, decimal soLuongDuBao)
    {
        using var tx = conn.BeginTransaction();
        try
        {
            using (var deact = new SqlCommand(@"
                UPDATE DuBao SET TrangThai = 0
                WHERE NguyenLieuID = @NlId AND KyDuBao = @KyNext AND TrangThai = 1", conn, tx))
            {
                deact.Parameters.AddWithValue("@NlId", nguyenLieuId);
                deact.Parameters.AddWithValue("@KyNext", kyNext);
                await deact.ExecuteNonQueryAsync();
            }
            using (var ins = new SqlCommand(@"
                INSERT INTO DuBao (NguyenLieuID, PhuongPhapID, DanhGiaID, KyDuBao, SoLuongDuBao, NgayDuBao, TrangThai)
                VALUES (@NlId, @PpId, @DgId, @KyNext, @Val, GETDATE(), 1)", conn, tx))
            {
                ins.Parameters.AddWithValue("@NlId", nguyenLieuId);
                ins.Parameters.AddWithValue("@PpId", phuongPhapId);
                ins.Parameters.AddWithValue("@DgId", danhGiaId);
                ins.Parameters.AddWithValue("@KyNext", kyNext);
                ins.Parameters.AddWithValue("@Val", Math.Round(Math.Max(0m, soLuongDuBao), 3));
                await ins.ExecuteNonQueryAsync();
            }
            tx.Commit();
        }
        catch (Exception ex)
        {
            tx.Rollback();
            App.LogToFile($"SaveNextPeriodForecastRowAsync error (NL={nguyenLieuId}, Ky={kyNext:yyyy-MM}): {ex.Message}");
        }
    }

    /// <summary>
    /// Khởi tạo danh mục 3 phương pháp dự báo (WMA, SES, Holt) nếu chưa có và chạy đánh giá lưu kết quả cho toàn bộ nguyên liệu đủ dữ liệu.
    /// </summary>
    private async Task EnsureThreeModelsForecastForAllAsync(SqlConnection conn)
    {
        // Đảm bảo bảng PhuongPhapDuBao có đủ 3 phương pháp WMA, SES, Holt
        int ppCount = Convert.ToInt32(await new SqlCommand("SELECT COUNT(*) FROM PhuongPhapDuBao", conn).ExecuteScalarAsync() ?? 0);
        if (ppCount == 0)
        {
            using var insPp = new SqlCommand(
                "INSERT INTO PhuongPhapDuBao (TenPhuongPhap, TrangThai) VALUES (N'WMA', 1), (N'SES', 1), (N'Holt', 1);", conn);
            await insPp.ExecuteNonQueryAsync();
        }

        var seriesMap = new Dictionary<int, (List<DateTime> Dates, List<double> Vals)>();
        using (var cmd = new SqlCommand("SELECT NguyenLieuID, KyTieuHao, SoLuongTieuHao FROM DuLieuTieuHao ORDER BY NguyenLieuID, KyTieuHao ASC", conn))
        {
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                int id = r.GetInt32(0);
                if (!seriesMap.TryGetValue(id, out var tuple))
                {
                    tuple = (new List<DateTime>(), new List<double>());
                    seriesMap[id] = tuple;
                }
                var d = r.GetDateTime(1);
                tuple.Dates.Add(new DateTime(d.Year, d.Month, 1));
                tuple.Vals.Add((double)r.GetDecimal(2));
            }
        }

        foreach (var (nlId, (dates, vals)) in seriesMap)
        {
            FillMonthlyGaps(dates, vals);
            if (vals.Count < 3) continue;
            var (trEnd, teStart) = DefaultSplitIndices(vals.Count);
            await EvaluateAndPersistThreeModelsAsync(conn, nlId, dates, vals, 0, trEnd, teStart, vals.Count - 1);
        }
    }

    /// <summary>
    /// Tự động tính và lưu dự báo cho kỳ tiếp theo đối với tất cả nguyên liệu dựa trên mô hình đang được chọn và tham số đã lưu.
    /// </summary>
    private async Task EnsureNextPeriodForecastFromSelectedModelsAsync(SqlConnection conn, DateTime kyNext)
    {
        var chosenList = new List<(int NlId, int DgId, int PpId, DateTime TuTrain, decimal? Alpha, decimal? Beta)>();
        using (var cmd = new SqlCommand(@"
            SELECT dg.NguyenLieuID, dg.DanhGiaID, dg.PhuongPhapID, dg.TuKyTrain, dg.Alpha, dg.Beta
            FROM DanhGiaDuBao dg
            WHERE dg.LaMoHinhDuocChon = 1", conn))
        {
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                chosenList.Add((
                    r.GetInt32(0),
                    r.GetInt32(1),
                    r.GetInt32(2),
                    r.GetDateTime(3),
                    r.IsDBNull(4) ? null : r.GetDecimal(4),
                    r.IsDBNull(5) ? null : r.GetDecimal(5)
                ));
            }
        }

        foreach (var item in chosenList)
        {
            var dates = new List<DateTime>();
            var vals = new List<double>();
            using (var thCmd = new SqlCommand(@"
                SELECT KyTieuHao, SoLuongTieuHao
                FROM DuLieuTieuHao
                WHERE NguyenLieuID = @NlId
                ORDER BY KyTieuHao ASC", conn))
            {
                thCmd.Parameters.AddWithValue("@NlId", item.NlId);
                using var r = await thCmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    var d = r.GetDateTime(0);
                    dates.Add(new DateTime(d.Year, d.Month, 1));
                    vals.Add((double)r.GetDecimal(1));
                }
            }
            if (vals.Count == 0) continue;
            FillMonthlyGaps(dates, vals);
            int idxStart = FindNearestIndex(dates, item.TuTrain);
            var (_, nextVal) = ComputePredictionsWithFixedParams(vals, idxStart, item.PpId, item.Alpha, item.Beta);
            await SaveNextPeriodForecastRowAsync(conn, item.NlId, item.PpId, item.DgId, kyNext, Math.Round((decimal)nextVal, 3));
        }
    }

    /// <summary>
    /// Chạy trọn gói quy trình đánh giá 3 mô hình (WMA, SES, Holt) trên RAM,
    /// lưu kết quả đánh giá + tham số tối ưu vào DanhGiaDuBao,
    /// lưu dự báo tập kiểm tra cho cả 3 phương pháp (Trường hợp 1)
    /// và lưu dự báo kỳ tiếp theo cho phương pháp được chọn (Trường hợp 2) vào bảng DuBao.
    /// </summary>
    private async Task<Dictionary<int, DanhGiaDuBao>> EvaluateAndPersistThreeModelsAsync(
        SqlConnection conn,
        int nguyenLieuId,
        List<DateTime> allDates,
        List<double> allVals,
        int idxStart,
        int idxTrEnd,
        int idxTeStart,
        int idxTeEnd)
    {
        var results = RunThreeModelsInRam(allVals, idxStart, idxTrEnd, idxTeStart, idxTeEnd);

        // Bước 5: So sánh MAE, RMSE, MAPE để chọn mô hình phù hợp nhất (LaMoHinhDuocChon = 1)
        int bestPp = results.Values
            .OrderBy(r => Math.Round(r.Mae, 4))
            .ThenBy(r => Math.Round(r.Rmse, 4))
            .ThenBy(r => Math.Round(r.Mape, 4))
            .First().PhuongPhapID;

        var savedMap = new Dictionary<int, DanhGiaDuBao>();
        DateTime tuTrain = allDates[idxStart];
        DateTime denTrain = allDates[idxTrEnd];
        DateTime tuTest = allDates[idxTeStart];
        DateTime denTest = allDates[idxTeEnd];
        DateTime nextKy = allDates[^1].AddMonths(1);
        DateTime now = DateTime.Now;

        using var tx = conn.BeginTransaction();
        try
        {
            // Bỏ cờ đang chọn ở các lần đánh giá cũ của nguyên liệu và tắt trạng thái hoạt động các bản ghi DuBao cũ
            using (var resetDg = new SqlCommand(
                "UPDATE DanhGiaDuBao SET LaMoHinhDuocChon = 0 WHERE NguyenLieuID = @NlId AND LaMoHinhDuocChon = 1", conn, tx))
            {
                resetDg.Parameters.AddWithValue("@NlId", nguyenLieuId);
                await resetDg.ExecuteNonQueryAsync();
            }

            using (var resetDb = new SqlCommand(
                "UPDATE DuBao SET TrangThai = 0 WHERE NguyenLieuID = @NlId AND TrangThai = 1", conn, tx))
            {
                resetDb.Parameters.AddWithValue("@NlId", nguyenLieuId);
                await resetDb.ExecuteNonQueryAsync();
            }

            // Bước 4 & 5: Lưu 3 bản ghi đánh giá vào DanhGiaDuBao + Trường hợp 1: Lưu dự báo tập kiểm tra cho cả 3 phương pháp
            foreach (int ppId in new[] { ForecastMethodHelper.WmaId, ForecastMethodHelper.SesId, ForecastMethodHelper.HoltId })
            {
                var r = results[ppId];
                bool isChosen = ppId == bestPp;

                int dgId;
                using (var insDg = new SqlCommand(@"
                    INSERT INTO DanhGiaDuBao
                        (NguyenLieuID, PhuongPhapID, TuKyTrain, DenKyTrain, TuKyTest, DenKyTest,
                         Alpha, Beta, MAE_Train, MAE, RMSE, MAPE, LaMoHinhDuocChon, NgayDanhGia)
                    OUTPUT INSERTED.DanhGiaID
                    VALUES
                        (@NlId, @PpId, @TuTr, @DenTr, @TuTe, @DenTe,
                         @Alpha, @Beta, @MaeTrain, @Mae, @Rmse, @Mape, @Chosen, @NgayDg)", conn, tx))
                {
                    insDg.Parameters.AddWithValue("@NlId", nguyenLieuId);
                    insDg.Parameters.AddWithValue("@PpId", ppId);
                    insDg.Parameters.AddWithValue("@TuTr", tuTrain);
                    insDg.Parameters.AddWithValue("@DenTr", denTrain);
                    insDg.Parameters.AddWithValue("@TuTe", tuTest);
                    insDg.Parameters.AddWithValue("@DenTe", denTest);
                    insDg.Parameters.AddWithValue("@Alpha", r.Alpha.HasValue ? r.Alpha.Value : (object)DBNull.Value);
                    insDg.Parameters.AddWithValue("@Beta", r.Beta.HasValue ? r.Beta.Value : (object)DBNull.Value);
                    insDg.Parameters.AddWithValue("@MaeTrain", Math.Round((decimal)r.MaeTrain, 4));
                    insDg.Parameters.AddWithValue("@Mae", Math.Round((decimal)r.Mae, 4));
                    insDg.Parameters.AddWithValue("@Rmse", Math.Round((decimal)r.Rmse, 4));
                    insDg.Parameters.AddWithValue("@Mape", Math.Round((decimal)r.Mape, 4));
                    insDg.Parameters.AddWithValue("@Chosen", isChosen);
                    insDg.Parameters.AddWithValue("@NgayDg", now);
                    dgId = Convert.ToInt32(await insDg.ExecuteScalarAsync());
                }

                savedMap[ppId] = new DanhGiaDuBao
                {
                    DanhGiaID = dgId,
                    NguyenLieuID = nguyenLieuId,
                    PhuongPhapID = ppId,
                    TuKyTrain = tuTrain,
                    DenKyTrain = denTrain,
                    TuKyTest = tuTest,
                    DenKyTest = denTest,
                    Alpha = r.Alpha,
                    Beta = r.Beta,
                    MAE_Train = Math.Round((decimal)r.MaeTrain, 4),
                    MAE = Math.Round((decimal)r.Mae, 4),
                    RMSE = Math.Round((decimal)r.Rmse, 4),
                    MAPE = Math.Round((decimal)r.Mape, 4),
                    LaMoHinhDuocChon = isChosen,
                    NgayDanhGia = now
                };

                // Trường hợp 1: Lưu dự báo từng tháng trên tập kiểm tra cho phương pháp này
                int testCount = idxTeEnd - idxTeStart + 1;
                for (int i = 0; i < testCount; i++)
                {
                    using var insTestDb = new SqlCommand(@"
                        INSERT INTO DuBao (NguyenLieuID, PhuongPhapID, DanhGiaID, KyDuBao, SoLuongDuBao, NgayDuBao, TrangThai)
                        VALUES (@NlId, @PpId, @DgId, @KyDb, @Val, @NgayDb, 1)", conn, tx);
                    insTestDb.Parameters.AddWithValue("@NlId", nguyenLieuId);
                    insTestDb.Parameters.AddWithValue("@PpId", ppId);
                    insTestDb.Parameters.AddWithValue("@DgId", dgId);
                    insTestDb.Parameters.AddWithValue("@KyDb", allDates[idxTeStart + i]);
                    insTestDb.Parameters.AddWithValue("@Val", Math.Round((decimal)Math.Max(0.0, r.TestPredictions[i]), 3));
                    insTestDb.Parameters.AddWithValue("@NgayDb", now);
                    await insTestDb.ExecuteNonQueryAsync();
                }
            }

            // Trường hợp 2: Lưu kết quả dự báo kỳ tiếp theo cho phương pháp được chọn (LaMoHinhDuocChon = 1)
            var chosenDg = savedMap[bestPp];
            var chosenRes = results[bestPp];
            using (var insNextDb = new SqlCommand(@"
                INSERT INTO DuBao (NguyenLieuID, PhuongPhapID, DanhGiaID, KyDuBao, SoLuongDuBao, NgayDuBao, TrangThai)
                VALUES (@NlId, @PpId, @DgId, @KyNext, @Val, @NgayDb, 1)", conn, tx))
            {
                insNextDb.Parameters.AddWithValue("@NlId", nguyenLieuId);
                insNextDb.Parameters.AddWithValue("@PpId", bestPp);
                insNextDb.Parameters.AddWithValue("@DgId", chosenDg.DanhGiaID);
                insNextDb.Parameters.AddWithValue("@KyNext", nextKy);
                insNextDb.Parameters.AddWithValue("@Val", Math.Round((decimal)Math.Max(0.0, chosenRes.NextForecast), 3));
                insNextDb.Parameters.AddWithValue("@NgayDb", now);
                await insNextDb.ExecuteNonQueryAsync();
            }

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }

        return savedMap;
    }

    // =========================================================================
    // CÁC CÔNG THỨC DỰ BÁO CHÍNH XÁC: WMA (1,2,3), SES (α), HOLT (α, β)
    // =========================================================================

    private static readonly decimal[] GridSteps = { 0.1m, 0.2m, 0.3m, 0.4m, 0.5m, 0.6m, 0.7m, 0.8m, 0.9m };

    /// <summary>
    /// Xác định cặp chỉ số mặc định phân chia tập huấn luyện (Train) và tập kiểm tra (Test) theo độ dài chuỗi lịch sử tiêu hao.
    /// </summary>
    private static (int TrainEndIdx, int TestStartIdx) DefaultSplitIndices(int n)
    {
        if (n >= 25) return (23, 24);
        if (n > 12) return (11, 12);
        if (n > 3)
        {
            int testLen = Math.Max(1, n / 3);
            return (n - testLen - 1, n - testLen);
        }
        if (n > 1) return (n - 2, n - 1);
        return (0, 0);
    }

    /// <summary>
    /// Tìm chỉ số kỳ tháng gần nhất lớn hơn hoặc bằng mốc thời gian mục tiêu trong danh sách kỳ đã sắp xếp.
    /// </summary>
    private static int FindNearestIndex(List<DateTime> dates, DateTime target)
    {
        var norm = new DateTime(target.Year, target.Month, 1);
        for (int i = 0; i < dates.Count; i++)
        {
            if (dates[i] >= norm) return i;
        }
        return dates.Count - 1;
    }

    /// <summary>
    /// Điền giá trị 0 cho các tháng bị khuyết giữa tháng đầu và tháng cuối để chuỗi thời gian liên tục theo tháng.
    /// </summary>
    private static void FillMonthlyGaps(List<DateTime> dates, List<double> vals)
    {
        if (dates.Count <= 1) return;

        var byMonth = new Dictionary<DateTime, double>();
        for (int i = 0; i < dates.Count; i++)
        {
            var key = new DateTime(dates[i].Year, dates[i].Month, 1);
            byMonth[key] = byMonth.TryGetValue(key, out var existing) ? existing + vals[i] : vals[i];
        }

        var first = byMonth.Keys.Min();
        var last = byMonth.Keys.Max();
        dates.Clear();
        vals.Clear();

        for (var cur = first; cur <= last; cur = cur.AddMonths(1))
        {
            dates.Add(cur);
            vals.Add(byMonth.TryGetValue(cur, out var v) ? v : 0.0);
        }
    }

    /// <summary>
    /// Tính các chỉ số sai số đánh giá mô hình gồm MAE, RMSE và MAPE giữa giá trị thực tế và dự báo trong đoạn chỉ số chỉ định.
    /// </summary>
    private static (double Mae, double Rmse, double Mape) CalcMetrics(IReadOnlyList<double> actual, double[] preds, int startIdx, int endIdx)
    {
        int n = actual.Count;
        if (n == 0) return (0, 0, 0);
        int s = Math.Clamp(startIdx, 0, n - 1);
        int e = Math.Clamp(endIdx, s, n - 1);
        double sumAbs = 0, sumSq = 0, sumPct = 0;
        int cnt = 0;
        int pctCnt = 0;
        for (int t = s; t <= e; t++)
        {
            double err = Math.Abs(actual[t] - preds[t]);
            sumAbs += err;
            sumSq += err * err;
            if (actual[t] > 0.001)
            {
                sumPct += (err / actual[t]) * 100.0;
                pctCnt++;
            }
            cnt++;
        }
        if (cnt == 0) return (0, 0, 0);
        return (sumAbs / cnt, Math.Sqrt(sumSq / cnt), pctCnt > 0 ? sumPct / pctCnt : 0.0);
    }

    /// <summary>
    /// Thực thi huấn luyện tối ưu tham số lưới và đánh giá đồng thời 3 mô hình dự báo (WMA, SES, Holt) trên bộ nhớ RAM.
    /// </summary>
    private static Dictionary<int, ThreeModelRunResult> RunThreeModelsInRam(
        List<double> allVals, int idxStart, int idxTrEnd, int idxTeStart, int idxTeEnd)
    {
        int totalLen = allVals.Count;
        int testCount = idxTeEnd - idxTeStart + 1;

        // ---------------------------------------------------------------------
        // 1. WMA: F(t+1) = (1*Y(t-2) + 2*Y(t-1) + 3*Y(t)) / (1 + 2 + 3)
        // ---------------------------------------------------------------------
        var (wmaFullPreds, wmaNext) = RunWmaSeries(allVals);
        int wmaTrEvalStart = (idxTrEnd - idxStart >= 3) ? idxStart + 3 : Math.Min(idxStart + 1, idxTrEnd);
        var (wmaMaeTrain, _, _) = CalcMetrics(allVals, wmaFullPreds, wmaTrEvalStart, idxTrEnd);
        var (wmaMae, wmaRmse, wmaMape) = CalcMetrics(allVals, wmaFullPreds, idxTeStart, idxTeEnd);
        var wmaTestPreds = new double[testCount];
        for (int i = 0; i < testCount; i++) wmaTestPreds[i] = wmaFullPreds[idxTeStart + i];

        // ---------------------------------------------------------------------
        // 2. SES: L1 = Y1, Lt = α*Yt + (1 - α)*L(t-1), F(t+1) = Lt
        //    Ma trận Alpha 0.1 -> 0.9 bước nhảy 0.1 trên RAM, chọn Alpha có MAE_Train nhỏ nhất
        // ---------------------------------------------------------------------
        decimal bestSesAlpha = 0.1m;
        double bestSesMaeTrain = double.MaxValue;
        int sesTrainEvalStart = Math.Min(idxStart + 1, idxTrEnd);
        foreach (decimal aDec in GridSteps)
        {
            var (p, _) = RunSesSeries(allVals, idxStart, idxTrEnd, (double)aDec);
            var (maeTr, _, _) = CalcMetrics(allVals, p, sesTrainEvalStart, idxTrEnd);
            if (maeTr < bestSesMaeTrain)
            {
                bestSesMaeTrain = maeTr;
                bestSesAlpha = aDec;
            }
        }
        var (sesFullPreds, sesNext) = RunSesSeries(allVals, idxStart, totalLen - 1, (double)bestSesAlpha);
        var (sesMae, sesRmse, sesMape) = CalcMetrics(allVals, sesFullPreds, idxTeStart, idxTeEnd);
        var sesTestPreds = new double[testCount];
        for (int i = 0; i < testCount; i++) sesTestPreds[i] = sesFullPreds[idxTeStart + i];

        // ---------------------------------------------------------------------
        // 3. Holt: L2 = Y2, B2 = Y2 - Y1,
        //          Lt = α*Yt + (1 - α)*(L(t-1) + B(t-1)),
        //          Bt = β*(Lt - L(t-1)) + (1 - β)*B(t-1),
        //          F(t+1) = Lt + Bt
        //    Ma trận cặp (Alpha, Beta) 0.1 -> 0.9 bước nhảy 0.1 trên RAM, chọn cặp có MAE_Train nhỏ nhất
        // ---------------------------------------------------------------------
        decimal bestHoltAlpha = 0.1m;
        decimal bestHoltBeta = 0.1m;
        double bestHoltMaeTrain = double.MaxValue;
        int holtTrainEvalStart = (idxTrEnd - idxStart >= 2) ? idxStart + 2 : Math.Min(idxStart + 1, idxTrEnd);
        if (idxTrEnd - idxStart >= 2)
        {
            foreach (decimal aDec in GridSteps)
            {
                foreach (decimal bDec in GridSteps)
                {
                    var (p, _) = RunHoltSeries(allVals, idxStart, idxTrEnd, (double)aDec, (double)bDec);
                    var (maeTr, _, _) = CalcMetrics(allVals, p, holtTrainEvalStart, idxTrEnd);
                    if (maeTr < bestHoltMaeTrain)
                    {
                        bestHoltMaeTrain = maeTr;
                        bestHoltAlpha = aDec;
                        bestHoltBeta = bDec;
                    }
                }
            }
        }
        else
        {
            bestHoltMaeTrain = 0;
        }
        var (holtFullPreds, holtNext) = RunHoltSeries(allVals, idxStart, totalLen - 1, (double)bestHoltAlpha, (double)bestHoltBeta);
        var (holtMae, holtRmse, holtMape) = CalcMetrics(allVals, holtFullPreds, idxTeStart, idxTeEnd);
        var holtTestPreds = new double[testCount];
        for (int i = 0; i < testCount; i++) holtTestPreds[i] = holtFullPreds[idxTeStart + i];

        return new Dictionary<int, ThreeModelRunResult>
        {
            [ForecastMethodHelper.WmaId] = new ThreeModelRunResult
            {
                PhuongPhapID = ForecastMethodHelper.WmaId,
                Alpha = null,
                Beta = null,
                MaeTrain = wmaMaeTrain,
                Mae = wmaMae,
                Rmse = wmaRmse,
                Mape = wmaMape,
                TestPredictions = wmaTestPreds,
                NextForecast = wmaNext
            },
            [ForecastMethodHelper.SesId] = new ThreeModelRunResult
            {
                PhuongPhapID = ForecastMethodHelper.SesId,
                Alpha = bestSesAlpha,
                Beta = null,
                MaeTrain = bestSesMaeTrain,
                Mae = sesMae,
                Rmse = sesRmse,
                Mape = sesMape,
                TestPredictions = sesTestPreds,
                NextForecast = sesNext
            },
            [ForecastMethodHelper.HoltId] = new ThreeModelRunResult
            {
                PhuongPhapID = ForecastMethodHelper.HoltId,
                Alpha = bestHoltAlpha,
                Beta = bestHoltBeta,
                MaeTrain = bestHoltMaeTrain,
                Mae = holtMae,
                Rmse = holtRmse,
                Mape = holtMape,
                TestPredictions = holtTestPreds,
                NextForecast = holtNext
            }
        };
    }

    /// <summary>
    /// Tính chuỗi dự báo và giá trị dự báo kỳ tiếp theo bằng phương pháp chỉ định với bộ tham số Alpha và Beta cố định.
    /// </summary>
    private static (double[] Preds, double NextForecast) ComputePredictionsWithFixedParams(
        List<double> allVals, int idxStart, int ppId, decimal? alpha, decimal? beta)
    {
        return ppId switch
        {
            ForecastMethodHelper.WmaId => RunWmaSeries(allVals),
            ForecastMethodHelper.SesId => RunSesSeries(allVals, idxStart, allVals.Count - 1, (double)(alpha ?? 0.5m)),
            ForecastMethodHelper.HoltId => RunHoltSeries(allVals, idxStart, allVals.Count - 1, (double)(alpha ?? 0.5m), (double)(beta ?? 0.2m)),
            _ => RunWmaSeries(allVals)
        };
    }

    /// <summary>
    /// Tính chuỗi dự báo theo phương pháp Trung bình trượt có trọng số WMA với bộ trọng số 1, 2, 3 cho 3 kỳ gần nhất.
    /// </summary>
    private static (double[] Preds, double NextForecast) RunWmaSeries(IReadOnlyList<double> y)
    {
        int n = y.Count;
        var preds = new double[n];
        for (int t = 0; t < n; t++)
        {
            if (t == 0) preds[t] = y[0];
            else if (t == 1) preds[t] = y[0];
            else if (t == 2) preds[t] = (1.0 * y[0] + 2.0 * y[1]) / 3.0;
            else preds[t] = (1.0 * y[t - 3] + 2.0 * y[t - 2] + 3.0 * y[t - 1]) / 6.0;
            preds[t] = Math.Max(0.0, preds[t]);
        }

        double nextF = n switch
        {
            0 => 0.0,
            1 => y[0],
            2 => (1.0 * y[0] + 2.0 * y[1]) / 3.0,
            _ => (1.0 * y[n - 3] + 2.0 * y[n - 2] + 3.0 * y[n - 1]) / 6.0
        };
        return (preds, Math.Max(0.0, nextF));
    }

    /// <summary>
    /// Tính chuỗi dự báo theo phương pháp San mũ giản đơn SES với tham số san bằng mức độ Alpha cho chuỗi dữ liệu tiêu hao.
    /// </summary>
    private static (double[] Preds, double NextForecast) RunSesSeries(
        IReadOnlyList<double> y, int startIdx, int endIdx, double alpha)
    {
        var preds = new double[y.Count];
        if (y.Count == 0 || startIdx > endIdx) return (preds, 0.0);

        // Khởi tạo: L1 = Y1 (tháng đầu tiên của tập huấn luyện)
        double level = y[startIdx];
        preds[startIdx] = Math.Max(0.0, level);

        for (int t = startIdx + 1; t <= endIdx; t++)
        {
            // F_t = L_{t-1}
            preds[t] = Math.Max(0.0, level);
            // L_t = α * Y_t + (1 - α) * L_{t-1}
            level = alpha * y[t] + (1.0 - alpha) * level;
        }

        // F_{T+1} = L_T
        return (preds, Math.Max(0.0, level));
    }

    /// <summary>
    /// Tính chuỗi dự báo theo phương pháp San mũ tuyến tính Holt với hai tham số mức độ Alpha và xu hướng Beta cho chuỗi dữ liệu tiêu hao.
    /// </summary>
    private static (double[] Preds, double NextForecast) RunHoltSeries(
        IReadOnlyList<double> y, int startIdx, int endIdx, double alpha, double beta)
    {
        var preds = new double[y.Count];
        if (y.Count == 0 || startIdx > endIdx) return (preds, 0.0);

        if (endIdx == startIdx)
        {
            preds[startIdx] = Math.Max(0.0, y[startIdx]);
            return (preds, Math.Max(0.0, y[startIdx]));
        }

        // Khởi tạo theo 2 tháng đầu của tập huấn luyện: L2 = Y2, B2 = Y2 - Y1
        preds[startIdx] = Math.Max(0.0, y[startIdx]);
        preds[startIdx + 1] = Math.Max(0.0, y[startIdx + 1]);
        double level = y[startIdx + 1];
        double trend = y[startIdx + 1] - y[startIdx];

        // Bắt đầu dự báo từ tháng thứ 3 (startIdx + 2)
        for (int t = startIdx + 2; t <= endIdx; t++)
        {
            // F_t = L_{t-1} + B_{t-1}
            preds[t] = Math.Max(0.0, level + trend);
            double prevLevel = level;
            // L_t = α * Y_t + (1 - α) * (L_{t-1} + B_{t-1})
            level = alpha * y[t] + (1.0 - alpha) * (prevLevel + trend);
            // B_t = β * (L_t - L_{t-1}) + (1 - β) * B_{t-1}
            trend = beta * (level - prevLevel) + (1.0 - beta) * trend;
        }

        // F_{T+1} = L_T + B_T
        return (preds, Math.Max(0.0, level + trend));
    }

    // =========================================================================
    // PHÂN TÍCH TIÊU HAO THEO KHOẢNG THỜI GIAN (TAB 1 + NHẬN XÉT DỮ LIỆU)
    // =========================================================================

    /// <summary>
    /// Truy vấn chuỗi dữ liệu tiêu hao của một nguyên liệu trong khoảng thời gian từ kỳ bắt đầu đến kỳ kết thúc cho biểu đồ phân tích trang Tiêu hao và Dự báo.
    /// </summary>
    public async Task<PhanTichTieuHaoRangeResult> GetPhanTichTieuHaoRangeAsync(
        int nguyenLieuId,
        DateTime fromKy,
        DateTime toKy)
    {
        var kyFrom = new DateTime(fromKy.Year, fromKy.Month, 1);
        var kyTo = new DateTime(toKy.Year, toKy.Month, 1);
        if (kyFrom > kyTo) (kyFrom, kyTo) = (kyTo, kyFrom);

        var res = new PhanTichTieuHaoRangeResult
        {
            NguyenLieuID = nguyenLieuId,
            MaNguyenLieu = $"NL{nguyenLieuId:D3}",
            TenNguyenLieu = $"Nguyên liệu #{nguyenLieuId}",
            DonViKho = "kg",
            FromKy = kyFrom,
            ToKy = kyTo
        };

        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            const string nlSql = @"
                SELECT nl.TenNguyenLieu, ISNULL(dvt.TenDonVi, 'kg')
                FROM NguyenLieu nl
                LEFT JOIN DonViTinh dvt ON nl.DonViID = dvt.DonViID
                WHERE nl.NguyenLieuID = @NguyenLieuID";
            using (var nlCmd = new SqlCommand(nlSql, conn))
            {
                nlCmd.Parameters.AddWithValue("@NguyenLieuID", nguyenLieuId);
                using var r = await nlCmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    res.TenNguyenLieu = r.GetString(0);
                    res.DonViKho = r.GetString(1);
                }
            }

            const string thSql = @"
                SELECT KyTieuHao, SUM(SoLuongTieuHao) AS TongTieuHao
                FROM DuLieuTieuHao
                WHERE NguyenLieuID = @NguyenLieuID
                  AND KyTieuHao >= @FromKy
                  AND KyTieuHao <= @ToKy
                GROUP BY KyTieuHao
                ORDER BY KyTieuHao ASC";
            using (var thCmd = new SqlCommand(thSql, conn))
            {
                thCmd.Parameters.AddWithValue("@NguyenLieuID", nguyenLieuId);
                thCmd.Parameters.AddWithValue("@FromKy", kyFrom);
                thCmd.Parameters.AddWithValue("@ToKy", kyTo);
                using var r = await thCmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    var d = r.GetDateTime(0);
                    var val = r.GetDecimal(1);
                    if (val > 0)
                    {
                        res.Points.Add(new PhanTichTieuHaoPoint
                        {
                            Ky = new DateTime(d.Year, d.Month, 1),
                            SoLuong = val
                        });
                    }
                }
            }
        }
        catch { }

        return res;
    }

    // =========================================================================
    // THỐNG KÊ MÙA VỤ 12 THÁNG (TAB 1)
    // =========================================================================

    /// <summary>
    /// Tổng hợp dữ liệu tiêu hao mùa vụ đủ 12 tháng trong năm cho một nguyên liệu cụ thể hoặc toàn bộ nguyên liệu trên trang Tiêu hao và Dự báo.
    /// </summary>
    public async Task<ThongKeMuaVu12ThangResult> GetThongKeMuaVu12ThangAsync(int nguyenLieuId, int nam)
    {
        var res = new ThongKeMuaVu12ThangResult
        {
            NguyenLieuID = nguyenLieuId,
            MaNguyenLieu = $"NL{nguyenLieuId:D3}",
            TenNguyenLieu = $"Nguyên liệu #{nguyenLieuId}",
            DonViKho = "kg",
            Nam = nam
        };

        var monthMap = new Dictionary<int, decimal>();

        try
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            if (nguyenLieuId > 0)
            {
                const string nlSql = @"
                    SELECT nl.TenNguyenLieu, ISNULL(dvt.TenDonVi, 'kg')
                    FROM NguyenLieu nl
                    LEFT JOIN DonViTinh dvt ON nl.DonViID = dvt.DonViID
                    WHERE nl.NguyenLieuID = @NguyenLieuID";
                using (var nlCmd = new SqlCommand(nlSql, conn))
                {
                    nlCmd.Parameters.AddWithValue("@NguyenLieuID", nguyenLieuId);
                    using var r = await nlCmd.ExecuteReaderAsync();
                    if (await r.ReadAsync())
                    {
                        res.TenNguyenLieu = r.GetString(0);
                        res.DonViKho = r.GetString(1);
                    }
                }

                const string thSql = @"
                    SELECT MONTH(KyTieuHao) AS Thang, SUM(SoLuongTieuHao) AS TongTieuHao
                    FROM DuLieuTieuHao
                    WHERE NguyenLieuID = @NguyenLieuID AND YEAR(KyTieuHao) = @Nam
                    GROUP BY MONTH(KyTieuHao)";
                using (var thCmd = new SqlCommand(thSql, conn))
                {
                    thCmd.Parameters.AddWithValue("@NguyenLieuID", nguyenLieuId);
                    thCmd.Parameters.AddWithValue("@Nam", nam);
                    using var r = await thCmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        monthMap[r.GetInt32(0)] = r.GetDecimal(1);
                    }
                }
            }
            else
            {
                res.MaNguyenLieu = "TẤT CẢ";
                res.TenNguyenLieu = "Tổng hợp nguyên liệu";
                res.DonViKho = "đơn vị";

                const string thSql = @"
                    SELECT MONTH(KyTieuHao) AS Thang, SUM(SoLuongTieuHao) AS TongTieuHao
                    FROM DuLieuTieuHao
                    WHERE YEAR(KyTieuHao) = @Nam
                    GROUP BY MONTH(KyTieuHao)";
                using (var thCmd = new SqlCommand(thSql, conn))
                {
                    thCmd.Parameters.AddWithValue("@Nam", nam);
                    using var r = await thCmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        monthMap[r.GetInt32(0)] = r.GetDecimal(1);
                    }
                }
            }
        }
        catch { }

        for (int m = 1; m <= 12; m++)
        {
            monthMap.TryGetValue(m, out var val);
            res.ThangItems.Add(new ThangTieuHaoChartItem
            {
                Thang = m,
                SoLuongTieuHao = Math.Round(val, 1),
                DonViKho = res.DonViKho
            });
        }

        return res;
    }
}
