using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Services;

public static class WalletService
{
    public static decimal FeePercent(IConfiguration c) =>
        decimal.TryParse(c["Wallet:FeePercent"], NumberStyles.Any, CultureInfo.InvariantCulture, out var p) && p is >= 0 and <= 50 ? p : 5m;

    public static decimal MinWithdraw(IConfiguration c) =>
        decimal.TryParse(c["Wallet:MinWithdraw"], NumberStyles.Any, CultureInfo.InvariantCulture, out var m) && m >= 1000 ? m : 100000m;

    public static decimal Fee(decimal total, decimal percent) =>
        Math.Round(total * percent / 100m, 0, MidpointRounding.AwayFromZero);

    private static DateTime EndOf(Booking b)
    {
        var hours = b.HoursCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
        return b.Date.Date.AddHours((hours.Count == 0 ? 0 : hours.Max()) + 1);
    }

    private static string Code(Booking b) => b.Id.ToString("N")[..8].ToUpperInvariant();

    // Ghi sổ các đơn đã chơi xong mà chưa được tính. Gọi nhiều lần vẫn an toàn.
    public static async Task SettleAsync(AppDbContext db, Guid ownerId, decimal percent)
    {
        var now = DateTime.Now;
        var venueIds = await db.Venues.AsNoTracking().Where(v => v.OwnerId == ownerId).Select(v => v.Id).ToListAsync();
        if (venueIds.Count == 0) return;

        var done = db.WalletEntries.Where(e => e.OwnerId == ownerId && e.Type == "Phí nền tảng" && e.BookingId != null)
            .Select(e => e.BookingId!.Value);

        var candidates = await db.Bookings.AsNoTracking()
            .Where(b => venueIds.Contains(b.VenueId) && b.Status == "Đã đặt" && b.Date <= now.Date && !done.Contains(b.Id))
            .ToListAsync();

        var due = candidates.Where(b => EndOf(b) <= now).ToList();
        if (due.Count == 0) return;

        foreach (var b in due)
        {
            var online = b.PaymentMethod == "vnpay" && b.PaymentStatus == "Đã thanh toán";
            var fee = Fee(b.TotalPrice, percent);

            if (online)
                db.WalletEntries.Add(new WalletEntry
                {
                    OwnerId = ownerId,
                    Type = "Thu online",
                    Amount = b.TotalPrice,
                    BookingId = b.Id,
                    Note = $"Đơn {Code(b)} ngày {b.Date:dd/MM/yyyy}"
                });

            db.WalletEntries.Add(new WalletEntry
            {
                OwnerId = ownerId,
                Type = "Phí nền tảng",
                Amount = -fee,
                BookingId = b.Id,
                Note = $"Phí {percent:0.##}% đơn {Code(b)}" + (online ? "" : " (thu tiền mặt)")
            });
        }

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); }   // hai yêu cầu cùng lúc: bên kia đã ghi trước
    }

    // Tiền ròng của các đơn online đã thanh toán nhưng chưa chơi, chờ đối soát
    public static async Task<decimal> PendingOnlineAsync(AppDbContext db, Guid ownerId, decimal percent)
    {
        var now = DateTime.Now;
        var venueIds = await db.Venues.AsNoTracking().Where(v => v.OwnerId == ownerId).Select(v => v.Id).ToListAsync();
        if (venueIds.Count == 0) return 0;

        var list = await db.Bookings.AsNoTracking()
            .Where(b => venueIds.Contains(b.VenueId) && b.Status == "Đã đặt" && b.PaymentMethod == "vnpay"
                        && b.PaymentStatus == "Đã thanh toán" && b.Date >= now.Date)
            .ToListAsync();

        return list.Where(b => EndOf(b) > now).Sum(b => b.TotalPrice - Fee(b.TotalPrice, percent));
    }
}