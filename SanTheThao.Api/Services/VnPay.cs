using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Net;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Services;

public record VnPayOptions(string TmnCode, string HashSecret, string PayUrl, string ReturnUrl)
{
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(TmnCode) && !string.IsNullOrWhiteSpace(HashSecret);

    public static VnPayOptions From(IConfiguration c) => new(
        c["VnPay:TmnCode"] ?? "",
        c["VnPay:HashSecret"] ?? "",
        c["VnPay:PayUrl"] ?? "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html",
        (c["VnPay:ReturnBaseUrl"] ?? "http://10.0.2.2:5080").TrimEnd('/') + "/api/payments/vnpay/return");
}

public static class VnPayLib
{
    // Ký bằng HMAC-SHA512, kết quả viết thường
    public static string Sign(string secret, string data)
    {
        using var h = new HMACSHA512(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
    }

    // Sắp xếp theo tên tham số, mã hóa giá trị, bỏ tham số rỗng
    public static string BuildQuery(IEnumerable<KeyValuePair<string, string>> data) =>
        string.Join("&", data
            .Where(kv => !string.IsNullOrEmpty(kv.Value))
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => $"{WebUtility.UrlEncode(kv.Key)}={WebUtility.UrlEncode(kv.Value)}"));

    public static string CreatePayUrl(VnPayOptions opt, string txnRef, decimal amount, string orderInfo,
                                      string ip, DateTime expireVn)
    {
        var nowVn = DateTime.UtcNow.AddHours(7);   // VNPay dùng giờ Việt Nam
        var inv = CultureInfo.InvariantCulture;
        var p = new Dictionary<string, string>
        {
            ["vnp_Version"] = "2.1.0",
            ["vnp_Command"] = "pay",
            ["vnp_TmnCode"] = opt.TmnCode,
            ["vnp_Amount"] = ((long)(amount * 100)).ToString(inv),   // nhân 100 theo quy định của VNPay
            ["vnp_CreateDate"] = nowVn.ToString("yyyyMMddHHmmss", inv),
            ["vnp_CurrCode"] = "VND",
            ["vnp_IpAddr"] = ip,
            ["vnp_Locale"] = "vn",
            ["vnp_OrderInfo"] = orderInfo,
            ["vnp_OrderType"] = "other",
            ["vnp_ReturnUrl"] = opt.ReturnUrl,
            ["vnp_TxnRef"] = txnRef,
            ["vnp_ExpireDate"] = expireVn.ToString("yyyyMMddHHmmss", inv)
        };

        var query = BuildQuery(p);
        return $"{opt.PayUrl}?{query}&vnp_SecureHash={Sign(opt.HashSecret, query)}";
    }

    // Kiểm tra chữ ký của dữ liệu VNPay trả về (trang trả về và IPN)
    public static bool Verify(string secret, IEnumerable<KeyValuePair<string, string>> all)
    {
        var list = all.ToList();
        var received = list.FirstOrDefault(kv => kv.Key == "vnp_SecureHash").Value ?? "";
        var data = list.Where(kv => kv.Key.StartsWith("vnp_")
                                    && kv.Key != "vnp_SecureHash"
                                    && kv.Key != "vnp_SecureHashType");
        var expected = Sign(secret, BuildQuery(data));
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(received.ToLowerInvariant()));
    }
}

// Cứ 30 giây nhả giờ của các đơn chờ thanh toán đã quá hạn
public class PendingBookingCleaner(IServiceScopeFactory scopes, ILogger<PendingBookingCleaner> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try { await RunOnceAsync(stop); }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { log.LogError(ex, "Lỗi khi dọn đơn chờ thanh toán."); }

            try { await Task.Delay(TimeSpan.FromSeconds(30), stop); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task RunOnceAsync(CancellationToken stop)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Ân hạn 2 phút cho kết quả thanh toán về muộn
        var cutoff = DateTime.Now.AddMinutes(-2);

        var expired = await db.Bookings
            .Include(b => b.Slots)
            .Include(b => b.Venue)
            .Where(b => b.Status == "Chờ thanh toán" && b.HoldExpiresAt != null && b.HoldExpiresAt < cutoff)
            .OrderBy(b => b.Id)
            .Take(50)
            .ToListAsync(stop);

        if (expired.Count == 0) return;

        foreach (var b in expired)
        {
            b.Status = "Hết hạn";
            b.PaymentStatus = "Hết hạn thanh toán";
            db.BookingSlots.RemoveRange(b.Slots);   // nhả giờ cho người khác

            Notify.Add(db, b.UserId, "booking", "Đơn đặt sân đã hết hạn thanh toán",
                $"Đơn tại {b.Venue?.Name} ngày {b.Date:dd/MM/yyyy} chưa được thanh toán nên giờ đã được nhả. Bạn có thể đặt lại.");
        }

        await db.SaveChangesAsync(stop);

        // Trả lại lượt dùng mã giảm giá
        foreach (var code in expired.Where(b => !string.IsNullOrEmpty(b.PromoCode)).Select(b => b.PromoCode!))
        {
            await db.Promotions
                .Where(p => p.Code == code && p.UsedCount > 0)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.UsedCount, p => p.UsedCount - 1), stop);
        }
    }
}