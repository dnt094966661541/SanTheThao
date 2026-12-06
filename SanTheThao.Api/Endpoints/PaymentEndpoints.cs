using System.Net;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;
using SanTheThao.Api.Services;

namespace SanTheThao.Api.Endpoints;

public static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this WebApplication app)
    {
        // ----- Tạo địa chỉ thanh toán VNPay cho một đơn đang chờ thanh toán -----
        app.MapPost("/api/payments/vnpay/create",
            async (CreateVnPayRequest req, HttpContext http, ClaimsPrincipal me, AppDbContext db, IConfiguration config) =>
            {
                var uid = UserIdOf(me)!.Value;

                var opt = VnPayOptions.From(config);
                if (!opt.IsConfigured)
                    return Results.Json("Thanh toán VNPay chưa được cấu hình trên máy chủ.", statusCode: 503);

                var b = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == req.BookingId && x.UserId == uid);
                if (b is null) return Results.NotFound();
                if (b.PaymentMethod != "vnpay") return Results.BadRequest("Đơn này không thanh toán qua VNPay.");
                if (b.Status == "Đã đặt") return Results.BadRequest("Đơn này đã được thanh toán.");
                if (b.Status != "Chờ thanh toán") return Results.BadRequest("Đơn này không còn chờ thanh toán.");
                if (b.HoldExpiresAt == null || b.HoldExpiresAt <= DateTime.Now)
                    return Results.BadRequest("Đã hết thời gian giữ chỗ. Bạn hãy đặt lại.");

                var remaining = b.HoldExpiresAt.Value - DateTime.Now;

                var tx = new PaymentTransaction
                {
                    BookingId = b.Id,
                    UserId = uid,
                    TxnRef = Guid.NewGuid().ToString("N")[..20].ToUpperInvariant(),
                    Amount = b.TotalPrice
                };
                db.PaymentTransactions.Add(tx);
                await db.SaveChangesAsync();

                var code = b.Id.ToString("N")[..8].ToUpperInvariant();
                var url = VnPayLib.CreatePayUrl(opt, tx.TxnRef, tx.Amount, $"Thanh toan don dat san {code}",
                    ClientIp(http), DateTime.UtcNow.AddHours(7).Add(remaining));

                return Results.Ok(new PaymentUrlDto(url, tx.TxnRef, (int)remaining.TotalSeconds));
            }).RequireAuthorization();

        // ----- App hỏi kết quả thanh toán của một đơn -----
        app.MapGet("/api/bookings/{id:guid}/payment", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var b = await db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.UserId == uid);
            if (b is null) return Results.NotFound();

            var left = b.HoldExpiresAt == null ? 0 : (int)Math.Max(0, (b.HoldExpiresAt.Value - DateTime.Now).TotalSeconds);
            return Results.Ok(new PaymentStateDto(b.Status, b.PaymentStatus, left));
        }).RequireAuthorization();

        // ----- Trang VNPay chuyển trình duyệt về đây sau khi thanh toán -----
        app.MapGet("/api/payments/vnpay/return", async (HttpRequest request, AppDbContext db, IConfiguration config) =>
        {
            var q = request.Query.ToDictionary(k => k.Key, v => v.Value.ToString());
            var (rspCode, _, tx) = await ApplyAsync(db, config, q);

            string html;
            if (rspCode == "97")
                html = Page(false, "Dữ liệu không hợp lệ", "Không xác thực được kết quả thanh toán.");
            else if (tx?.Status == "Thành công")
                html = Page(true, "Thanh toán thành công", tx.Kind == "session"
    ? $"Đã nhận {tx.Amount:N0} đ cho lịch chơi nhóm."
    : $"Đã nhận {tx.Amount:N0} đ. Đơn đặt sân của bạn đã được xác nhận.");
            else
                html = Page(false, "Thanh toán chưa thành công",
                    "Giao dịch bị hủy hoặc không thành công. Đơn của bạn vẫn được giữ chỗ trong thời gian còn lại, bạn có thể thử thanh toán lại.");

            return Results.Content(html, "text/html; charset=utf-8");
        });

        // ----- VNPay gọi ngược về máy chủ (IPN). Cần địa chỉ công khai, đăng ký trong trang quản trị VNPay. -----
        app.MapGet("/api/payments/vnpay/ipn", async (HttpRequest request, AppDbContext db, IConfiguration config) =>
        {
            var q = request.Query.ToDictionary(k => k.Key, v => v.Value.ToString());
            var (rspCode, message, _) = await ApplyAsync(db, config, q);

            // VNPay yêu cầu đúng tên RspCode và Message (viết hoa chữ đầu), nên không dùng Results.Json
            return Results.Text($"{{\"RspCode\":\"{rspCode}\",\"Message\":\"{message}\"}}", "application/json");
        });
    }

    // Xử lý kết quả VNPay. Gọi nhiều lần (trang trả về và IPN) vẫn chỉ tính một lần.
    private static async Task<(string Code, string Message, PaymentTransaction? Tx)> ApplyAsync(
        AppDbContext db, IConfiguration config, Dictionary<string, string> q)
    {
        var opt = VnPayOptions.From(config);
        if (!opt.IsConfigured) return ("99", "Not configured", null);

        if (!VnPayLib.Verify(opt.HashSecret, q))
            return ("97", "Invalid signature", null);

        var txnRef = q.GetValueOrDefault("vnp_TxnRef") ?? "";
        var tx = await db.PaymentTransactions.FirstOrDefaultAsync(t => t.TxnRef == txnRef);
        if (tx is null) return ("01", "Order not found", null);

        if (!long.TryParse(q.GetValueOrDefault("vnp_Amount"), out var amount) || amount != (long)(tx.Amount * 100))
            return ("04", "Invalid amount", tx);

        var ok = q.GetValueOrDefault("vnp_ResponseCode") == "00"
                 && q.GetValueOrDefault("vnp_TransactionStatus") == "00";

        // Giành quyền xử lý: chỉ một yêu cầu được xử lý, yêu cầu còn lại bị bỏ qua
        var claimed = await db.PaymentTransactions
            .Where(t => t.Id == tx.Id && t.Status == "Chờ")
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, ok ? "Thành công" : "Thất bại"));
        if (claimed == 0) return ("02", "Order already confirmed", tx);

        tx.Status = ok ? "Thành công" : "Thất bại";
        tx.ResponseCode = q.GetValueOrDefault("vnp_ResponseCode");
        tx.TransactionNo = q.GetValueOrDefault("vnp_TransactionNo");
        tx.BankCode = q.GetValueOrDefault("vnp_BankCode");
        if (ok) tx.PaidAt = DateTime.Now;
        // Tiền đóng cho lịch chơi nhóm: xử lý riêng
        if (tx.Kind == "session")
        {
            await db.SaveChangesAsync();
            await SessionService.OnPaymentAsync(db, tx, ok);
            return ("00", "Confirm Success", tx);
        }

        if (ok)
        {
            var b = await db.Bookings.Include(x => x.Venue).FirstOrDefaultAsync(x => x.Id == tx.BookingId);
            if (b != null)
            {
                var code = b.Id.ToString("N")[..8].ToUpperInvariant();

                if (b.Status == "Chờ thanh toán")
                {
                    b.Status = "Đã đặt";
                    b.PaymentStatus = "Đã thanh toán";
                    b.PaidAt = DateTime.Now;
                    b.HoldExpiresAt = null;

                    Notify.Add(db, b.UserId, "booking", "Thanh toán thành công",
                        $"Đơn {code} tại {b.Venue?.Name} đã được thanh toán {tx.Amount:N0} đ.");
                    if (b.Venue?.OwnerId != null)
                        Notify.Add(db, b.Venue.OwnerId.Value, "booking", "Có đơn đặt mới (đã thanh toán)",
                            $"Đơn {code} tại {b.Venue.Name} ngày {b.Date:dd/MM/yyyy} đã thanh toán qua VNPay.");
                }
                else
                {
                    // Tiền về sau khi đơn đã hết hạn hoặc bị hủy: phải hoàn lại cho khách
                    b.PaymentStatus = "Cần hoàn tiền";

                    var admins = await db.Users.Where(u => u.Role == "Admin").Select(u => u.Id).ToListAsync();
                    foreach (var adminId in admins)
                        Notify.Add(db, adminId, "admin", "Có khoản thanh toán cần hoàn tiền",
                            $"Đơn {code} đã nhận {tx.Amount:N0} đ nhưng đơn không còn hiệu lực.");
                    Notify.Add(db, b.UserId, "booking", "Cần hoàn tiền cho bạn",
                        $"Đơn {code} đã hết hạn trước khi nhận được tiền. Khoản {tx.Amount:N0} đ sẽ được hoàn lại.");
                }
            }
        }

        await db.SaveChangesAsync();
        return ("00", "Confirm Success", tx);
    }

    private static string ClientIp(HttpContext http)
    {
        var ip = http.Connection.RemoteIpAddress;
        if (ip is null || IPAddress.IsLoopback(ip)) return "127.0.0.1";
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? ip.ToString() : "127.0.0.1";
    }

    private static string Page(bool ok, string title, string detail) => $@"<!DOCTYPE html>
<html lang='vi'><head><meta charset='utf-8'>
<meta name='viewport' content='width=device-width, initial-scale=1'>
<title>SânThểThao</title>
<style>
body{{font-family:Arial,sans-serif;background:#F5F7F5;display:flex;align-items:center;justify-content:center;min-height:100vh;margin:0}}
.card{{background:#fff;border-radius:16px;padding:32px 24px;max-width:360px;text-align:center;border:1px solid #E5E7EB}}
h1{{color:{(ok ? "#1B8A3A" : "#D32F2F")};font-size:22px}}
p{{color:#374151;line-height:1.5}}
</style></head>
<body><div class='card'>
<div style='font-size:54px'>{(ok ? "✅" : "⚠️")}</div>
<h1>{title}</h1><p>{detail}</p>
<p>Bạn hãy quay lại ứng dụng <b>SânThểThao</b>.</p>
</div></body></html>";

    private static Guid? UserIdOf(ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirst("sub")?.Value, out var id) ? id : null;
}