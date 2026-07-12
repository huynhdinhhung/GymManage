using GYM_Manage.Data;
using GYM_Manage.Helpers;
using GYM_Manage.Models;
using GYM_Manage.Models.Momo;
using GYM_Manage.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Text;

namespace GYM_Manage.Controllers
{
    public class PaymentController : Controller
    {
        private readonly IMomoService _momoService;
        private readonly GYM_DBcontext _context;

        public PaymentController(IMomoService momoService, GYM_DBcontext context)
        {
            _momoService = momoService;
            _context = context;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreatePaymentMomo(
            int maGoiTap,
            int maNguoiDung,
            string? ngaySinh,
            string? gioiTinh,
            string? soDienThoai,
            string? diaChi,
            int? MaHuanLuyenVien,
            int? ThuTrongTuan,
            int? MaCa)
        {
            if (maGoiTap <= 0 || maNguoiDung <= 0)
            {
                TempData["ErrorMessage"] = "Thiếu thông tin gói tập hoặc người dùng.";
                return RedirectToAction("Index", "GoiTap");
            }

            if (string.IsNullOrWhiteSpace(ngaySinh) ||
                string.IsNullOrWhiteSpace(gioiTinh) ||
                string.IsNullOrWhiteSpace(soDienThoai) ||
                string.IsNullOrWhiteSpace(diaChi))
            {
                TempData["ErrorMessage"] = "Vui lòng điền đầy đủ thông tin cá nhân trước khi thanh toán MoMo.";
                return RedirectToAction("ThanhToan", "GoiTap", new { maGoiTap, maNguoiDung });
            }

            var goiTap = await _context.GoiTaps
                .AsNoTracking()
                .FirstOrDefaultAsync(g => g.MaGoiTap == maGoiTap);

            if (goiTap == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy gói tập.";
                return RedirectToAction("Index", "GoiTap");
            }

            Console.WriteLine("=== PaymentController Debug ===");
            Console.WriteLine($"maGoiTap: {maGoiTap}");
            Console.WriteLine($"maNguoiDung: {maNguoiDung}");
            Console.WriteLine($"ngaySinh: {ngaySinh}");
            Console.WriteLine($"gioiTinh: {gioiTinh}");
            Console.WriteLine($"soDienThoai: {soDienThoai}");
            Console.WriteLine($"diaChi: {diaChi}");
            Console.WriteLine($"MaHuanLuyenVien: {MaHuanLuyenVien}");
            Console.WriteLine($"ThuTrongTuan: {ThuTrongTuan}");
            Console.WriteLine($"MaCa: {MaCa}");
            Console.WriteLine("=============================");

            var orderContext = new MomoOrderContext
            {
                MaGoiTap = maGoiTap,
                MaNguoiDung = maNguoiDung,
                NgaySinh = ngaySinh,
                GioiTinh = gioiTinh,
                SoDienThoai = soDienThoai,
                DiaChi = diaChi,
                MaHuanLuyenVien = MaHuanLuyenVien,
                ThuTrongTuan = ThuTrongTuan,
                MaCa = MaCa
            };

            var orderContextJson = JsonConvert.SerializeObject(orderContext);
            Console.WriteLine($"OrderContext JSON: {orderContextJson}");

            var extraData = Convert.ToBase64String(
                Encoding.UTF8.GetBytes(orderContextJson));
            Console.WriteLine($"ExtraData (base64: {extraData}");

            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var redirectUrl = $"{baseUrl}/Payment/MomoReturn";
            var ipnUrl = $"{baseUrl}/Payment/MomoNotify";
            Console.WriteLine($"Redirect URL: {redirectUrl}");
            Console.WriteLine($"IPN URL: {ipnUrl}");

            try
            {
                HttpContext.Session.SetString("PendingMomoOrder", orderContextJson);

                var response = await _momoService.CreatePaymentAsync(
                    maGoiTap,
                    goiTap.GiaTien,
                    extraData,
                    redirectUrl,
                    ipnUrl);

                if (!string.IsNullOrEmpty(response.PayUrl))
                    return Redirect(response.PayUrl);

                TempData["ErrorMessage"] = $"Không thể tạo liên kết thanh toán với MoMo: {response.Message ?? "Lỗi không xác định"} (ResultCode: {response.ResultCode})";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "Lỗi khi kết nối MoMo: " + (ex.InnerException?.Message ?? ex.Message) + " | StackTrace: " + ex.StackTrace;
            }

            return RedirectToAction("ThanhToan", "GoiTap", new { maGoiTap, maNguoiDung });
        }

        [HttpGet]
        public async Task<IActionResult> MomoReturn(
            string? orderId,
            string? requestId,
            string? resultCode,
            string? message,
            string? extraData)
        {
            var orderContext = TryParseOrderContext(extraData) ?? TryParseOrderFromSession();
            HttpContext.Session.Remove("PendingMomoOrder");

            if (orderContext == null)
            {
                TempData["ErrorMessage"] = "Không đọc được thông tin đơn hàng từ MoMo.";
                return RedirectToAction("Index", "Home");
            }

            if (resultCode != "0")
            {
                TempData["ErrorMessage"] = string.IsNullOrWhiteSpace(message)
                    ? "Thanh toán MoMo thất bại. Vui lòng thử lại."
                    : $"Thanh toán MoMo thất bại: {message}";

                return RedirectToAction("ThanhToan", "GoiTap", new
                {
                    maGoiTap = orderContext.MaGoiTap,
                    maNguoiDung = orderContext.MaNguoiDung
                });
            }

            var success = await CompleteMomoOrderAsync(orderContext);
            if (success)
            {
                TempData["SuccessMessage"] = "Thanh toán MoMo thành công! Gói tập đã được kích hoạt.";
                return RedirectToAction("Index", "Home");
            }

            return RedirectToAction("ThanhToan", "GoiTap", new
            {
                maGoiTap = orderContext.MaGoiTap,
                maNguoiDung = orderContext.MaNguoiDung
            });
        }

        [HttpPost]
        public async Task<IActionResult> MomoNotify(
            string? orderId,
            string? requestId,
            string? resultCode,
            string? extraData)
        {
            if (resultCode != "0" || string.IsNullOrEmpty(extraData))
                return Ok();

            var orderContext = TryParseOrderContext(extraData) ?? TryParseOrderFromSession();
            if (orderContext != null)
                await CompleteMomoOrderAsync(orderContext);

            return Ok();
        }

        private MomoOrderContext? TryParseOrderFromSession()
        {
            var json = HttpContext.Session.GetString("PendingMomoOrder");
            if (string.IsNullOrEmpty(json))
                return null;

            try
            {
                return JsonConvert.DeserializeObject<MomoOrderContext>(json);
            }
            catch
            {
                return null;
            }
        }

        private static MomoOrderContext? TryParseOrderContext(string? extraData)
        {
            if (string.IsNullOrEmpty(extraData))
                return null;

            try
            {
                // First, unescape any URL encoding
                var normalized = Uri.UnescapeDataString(extraData);
                // Replace spaces with '+' (base64 padding)
                normalized = normalized.Replace(' ', '+');
                var json = Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
                return JsonConvert.DeserializeObject<MomoOrderContext>(json);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private async Task<bool> CompleteMomoOrderAsync(MomoOrderContext order)
        {
            var goiTap = await _context.GoiTaps.FirstOrDefaultAsync(g => g.MaGoiTap == order.MaGoiTap);
            var nguoiDung = await _context.NguoiDungs.FirstOrDefaultAsync(n => n.MaNguoiDung == order.MaNguoiDung);

            if (goiTap == null || nguoiDung == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy gói tập hoặc người dùng.";
                return false;
            }

            var thanhVienExisting = await _context.ThanhViens
                .FirstOrDefaultAsync(t => t.MaNguoiDung == order.MaNguoiDung);

            if (thanhVienExisting != null)
            {
                var daThanhToan = await _context.ThanhToans
                    .AnyAsync(t =>
                        t.MaThanhVien == thanhVienExisting.MaThanhVien &&
                        t.PhuongThucThanhToan == "MoMo" &&
                        t.TrangThai == "ThanhCong" &&
                        t.NgayThanhToan >= DateTime.Now.AddMinutes(-10) &&
                        _context.DangKyGoiTaps.Any(dk =>
                            dk.MaDangKy == t.MaDangKyGoiTap &&
                            dk.MaGoiTap == order.MaGoiTap));

                if (daThanhToan)
                    return true;
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var thanhVien = thanhVienExisting;

                if (!string.IsNullOrWhiteSpace(order.SoDienThoai))
                {
                    bool existPhone = await _context.ThanhViens
                        .AnyAsync(x => x.SoDienThoai == order.SoDienThoai &&
                                       (thanhVien == null || x.MaThanhVien != thanhVien.MaThanhVien));

                    if (existPhone)
                    {
                        TempData["ErrorMessage"] = "Số điện thoại đã được sử dụng!";
                        await transaction.RollbackAsync();
                        return false;
                    }
                }

                if (thanhVien == null)
                {
                    thanhVien = new ThanhVien
                    {
                        MaNguoiDung = order.MaNguoiDung,
                        GioiTinh = order.GioiTinh,
                        DiaChi = order.DiaChi,
                        NgaySinh = DateTime.TryParse(order.NgaySinh, out var ngs) ? ngs : null,
                        SoDienThoai = string.IsNullOrWhiteSpace(order.SoDienThoai) ? null : order.SoDienThoai
                    };
                    _context.ThanhViens.Add(thanhVien);
                    await _context.SaveChangesAsync();
                }
                else
                {
                    thanhVien.GioiTinh = order.GioiTinh;
                    thanhVien.DiaChi = order.DiaChi;
                    if (DateTime.TryParse(order.NgaySinh, out var ngs))
                        thanhVien.NgaySinh = ngs;
                    if (!string.IsNullOrWhiteSpace(order.SoDienThoai))
                        thanhVien.SoDienThoai = order.SoDienThoai;
                    _context.ThanhViens.Update(thanhVien);
                    await _context.SaveChangesAsync();
                }

                var ngayBatDau = DateTime.Today;
                var dk = new DangKyGoiTap
                {
                    MaThanhVien = thanhVien.MaThanhVien,
                    MaGoiTap = order.MaGoiTap,
                    NgayBatDau = ngayBatDau,
                    NgayKetThuc = ngayBatDau.AddDays(goiTap.ThoiHan),
                    TrangThai = "HoatDong",
                    MaHuanLuyenVien = order.MaHuanLuyenVien,
                    ThuTrongTuan = order.ThuTrongTuan,
                    MaCa = order.MaCa
                };

                _context.DangKyGoiTaps.Add(dk);
                await _context.SaveChangesAsync();

                if (await VipScheduleHelper.CreateVipScheduleAsync(_context, dk, dk.NgayBatDau, dk.NgayKetThuc))
                    await _context.SaveChangesAsync();

                var thanhToan = new ThanhToan
                {
                    MaThanhVien = thanhVien.MaThanhVien,
                    MaDangKyGoiTap = dk.MaDangKy,
                    SoTien = goiTap.GiaTien,
                    NgayThanhToan = DateTime.Now,
                    PhuongThucThanhToan = "MoMo",
                    TrangThai = "ThanhCong"
                };

                _context.ThanhToans.Add(thanhToan);
                await _context.SaveChangesAsync();

                _context.HoaDons.Add(new HoaDon
                {
                    MaThanhVien = thanhVien.MaThanhVien,
                    MaThanhToan = thanhToan.MaThanhToan,
                    NgayHoaDon = DateTime.Now,
                    TongSoTien = goiTap.GiaTien,
                    TrangThai = "DaThanhToan"
                });
                await _context.SaveChangesAsync();

                nguoiDung.TongChiTieu += goiTap.GiaTien;
                if (nguoiDung.TongChiTieu >= 3000000)
                {
                    nguoiDung.IsVip = true;
                    nguoiDung.VipSinceUtc ??= DateTime.UtcNow;
                }
                _context.NguoiDungs.Update(nguoiDung);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();
                return true;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Lỗi xử lý thanh toán MoMo: " + (ex.InnerException?.Message ?? ex.Message);
                return false;
            }
        }
    }
}
