using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Services;

public static class SessionService
{
    // Trả về lý do nếu giờ sân không còn đặt được, null nếu còn trống
    public static async Task<string?> SlotsErrorAsync(AppDbContext db, int venueId, DateTime date, List<int> hours)
    {
        var d = date.Date;
        if (hours.Any(h => d.AddHours(h + 1) <= DateTime.Now)) return "Khung giờ đã qua.";

        if (await db.BookingSlots.AnyAsync(x => x.VenueId == venueId && x.Date == d && hours.Contains(x.Hour)))
            return "Giờ này đã có người đặt sân.";

        var closures = await db.VenueClosures.AsNoTracking().Where(c => c.VenueId == venueId && c.Date == d).ToListAsync();
        if (hours.Any(h => closures.Any(c => h >= c.FromHour && h < c.ToHour)))
            return "Sân đóng cửa ở khung giờ này.";

        return null;
    }

    // Số người đã đóng tiền và số người đang giữ chỗ (còn hạn)
    public static async Task<(int Paid, int Pending)> CountsAsync(AppDbContext db, Guid sessionId)
    {
        var now = DateTime.Now;
        var rows = await db.SessionMembers.AsNoTracking().Where(m => m.SessionId == sessionId)
            .Select(m => new { m.Status, m.HoldExpiresAt }).ToListAsync();
        return (rows.Count(r => r.Status == "Đã đóng"),
                rows.Count(r => r.Status == "Chờ thanh toán" && r.HoldExpiresAt > now));
    }

    // Gọi khi VNPay báo một khoản đóng tiền cho lịch chơi
    public static async Task OnPaymentAsync(AppDbContext db, PaymentTransaction tx, bool ok)
    {
        if (!ok) return;   // thất bại: giữ chỗ đến hết hạn để thử lại

        var m = await db.SessionMembers.FirstOrDefaultAsync(x => x.Id == tx.BookingId);
        if (m is null) return;
        var s = await db.GroupSessions.FirstOrDefaultAsync(x => x.Id == m.SessionId);
        if (s is null) return;

        var paid = await db.SessionMembers.CountAsync(x => x.SessionId == s.Id && x.Status == "Đã đóng");
        var accept = s.Status == "Mở" && (m.Status == "Chờ thanh toán" || m.Status == "Hết hạn") && paid < s.PlayersNeeded;

        m.Amount = tx.Amount;
        m.PaidAt = DateTime.Now;

        if (accept)
        {
            m.Status = "Đã đóng";
            Notify.Add(db, m.UserId, "group", "Đã đóng tiền",
                $"Bạn đã đóng {tx.Amount:N0} đ cho lịch chơi ngày {s.Date:dd/MM/yyyy}. Đủ người thì sân được đặt, chưa đủ thì bạn được hoàn tiền.",
                $"GroupDetail?id={s.GroupId}");
            await db.SaveChangesAsync();

            if (paid + 1 >= s.PlayersNeeded) await ConfirmAsync(db, s);
            return;
        }

        // Tiền về nhưng lịch không còn nhận người: phải hoàn lại
        m.Status = "Cần hoàn tiền";
        Notify.Add(db, m.UserId, "group", "Cần hoàn tiền cho bạn",
            $"Lịch chơi không còn nhận người nên khoản {tx.Amount:N0} đ sẽ được hoàn lại.", $"GroupDetail?id={s.GroupId}");
        await NotifyAdminsAsync(db, 1);
        await db.SaveChangesAsync();
    }

    // Đủ người: đặt sân. Nếu giờ vừa bị người khác đặt thì hủy lịch và chờ hoàn tiền.
    public static async Task ConfirmAsync(AppDbContext db, GroupSession s)
    {
        var venue = await db.Venues.AsNoTracking().FirstOrDefaultAsync(v => v.Id == s.VenueId);
        var hours = Enumerable.Range(s.StartHour, s.DurationHours).ToList();

        var error = await SlotsErrorAsync(db, s.VenueId, s.Date, hours);
        if (error == null && venue != null)
        {
            var booking = new Booking
            {
                UserId = s.CreatorId,
                VenueId = s.VenueId,
                Date = s.Date.Date,
                HoursCsv = string.Join(",", hours),
                TotalPrice = s.TotalPrice,
                PaymentMethod = "vnpay",
                PaymentStatus = "Đã thanh toán",
                PaidAt = DateTime.Now,
                Status = "Đã đặt",
                SessionId = s.Id,
                Slots = hours.Select(h => new BookingSlot { VenueId = s.VenueId, Date = s.Date.Date, Hour = h }).ToList()
            };
            db.Bookings.Add(booking);
            s.Status = "Đã đặt";
            s.BookingId = booking.Id;

            try
            {
                await db.SaveChangesAsync();

                var ids = await db.SessionMembers.Where(m => m.SessionId == s.Id && m.Status == "Đã đóng")
                    .Select(m => m.UserId).Distinct().ToListAsync();
                if (!ids.Contains(s.CreatorId)) ids.Add(s.CreatorId);

                foreach (var uid in ids)
                    Notify.Add(db, uid, "group", "Đã đặt sân cho lịch chơi",
                        $"Đủ {s.PlayersNeeded} người! Sân {venue.Name} ngày {s.Date:dd/MM/yyyy} lúc {s.StartHour}h đã được đặt.",
                        $"GroupDetail?id={s.GroupId}");
                if (venue.OwnerId != null)
                    Notify.Add(db, venue.OwnerId.Value, "booking", "Có đơn đặt mới (đã thanh toán)",
                        $"Lịch chơi nhóm tại {venue.Name} ngày {s.Date:dd/MM/yyyy} lúc {s.StartHour}h đã thanh toán.");
                await db.SaveChangesAsync();

                await GroupChat.UnpinSessionAsync(db, s.Id);
                await GroupChat.PostSystemAsync(db, s.GroupId, s.CreatorId,
                    $"✅ Đủ {s.PlayersNeeded} người! Sân {venue.Name} ngày {s.Date:dd/MM/yyyy} lúc {s.StartHour}h đã được đặt.");
                return;
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                error = "Giờ sân vừa có người khác đặt trước.";
            }
        }

        var fresh = await db.GroupSessions.FirstAsync(x => x.Id == s.Id);
        await CancelAsync(db, fresh, error ?? "Không đặt được sân.", cancelBooking: false);
    }

    // Hủy lịch: ai đã đóng tiền chuyển sang "Cần hoàn tiền", đơn đặt sân (nếu có) bị hủy
    public static async Task CancelAsync(AppDbContext db, GroupSession s, string reason, bool cancelBooking = true)
    {
        if (s.Status == "Đã hủy") return;
        s.Status = "Đã hủy";
        s.CancelReason = reason;

        var members = await db.SessionMembers.Where(m => m.SessionId == s.Id).ToListAsync();
        var refunds = 0;
        foreach (var m in members)
        {
            if (m.Status == "Đã đóng")
            {
                m.Status = "Cần hoàn tiền";
                refunds++;
                Notify.Add(db, m.UserId, "group", "Lịch chơi đã hủy",
                    $"{reason}. Khoản {m.Amount:N0} đ của bạn sẽ được hoàn lại.", $"GroupDetail?id={s.GroupId}");
            }
            else if (m.Status == "Chờ thanh toán")
            {
                m.Status = "Hết hạn";
            }
        }

        if (!members.Any(m => m.UserId == s.CreatorId && m.Status == "Cần hoàn tiền"))
            Notify.Add(db, s.CreatorId, "group", "Lịch chơi đã hủy", reason + ".", $"GroupDetail?id={s.GroupId}");

        if (cancelBooking && s.BookingId != null)
        {
            var b = await db.Bookings.Include(x => x.Slots).Include(x => x.Venue)
                .FirstOrDefaultAsync(x => x.Id == s.BookingId);
            if (b != null && b.Status == "Đã đặt")
            {
                b.Status = "Đã hủy";
                b.PaymentStatus = "Đã hủy";
                db.BookingSlots.RemoveRange(b.Slots);
                if (b.Venue?.OwnerId != null)
                    Notify.Add(db, b.Venue.OwnerId.Value, "booking", "Lịch chơi nhóm đã hủy",
                        $"Đơn ngày {b.Date:dd/MM/yyyy} tại {b.Venue.Name} đã bị hủy.");
            }
        }

        await GroupChat.UnpinSessionAsync(db, s.Id);
        await GroupChat.PostSystemAsync(db, s.GroupId, s.CreatorId, $"❌ Lịch chơi ngày {s.Date:dd/MM/yyyy} đã hủy: {reason}.");

        if (refunds > 0) await NotifyAdminsAsync(db, refunds);
        await db.SaveChangesAsync();
    }

    public static async Task NotifyAdminsAsync(AppDbContext db, int count)
    {
        var admins = await db.Users.Where(u => u.Role == "Admin").Select(u => u.Id).ToListAsync();
        foreach (var id in admins)
            Notify.Add(db, id, "admin", "Có khoản cần hoàn tiền (lịch chơi nhóm)",
                $"{count} khoản cần hoàn tiền. Mở Quản trị, mục Hoàn tiền nhóm.", "AdminRefunds");
    }
}

// Mỗi phút: nhả chỗ giữ quá hạn và hủy các lịch hết hạn đăng ký mà chưa đủ người
public class GroupSessionWorker(IServiceScopeFactory scopes, ILogger<GroupSessionWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try { await RunOnceAsync(stop); }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { log.LogError(ex, "Lỗi khi xử lý lịch chơi nhóm."); }

            try { await Task.Delay(TimeSpan.FromSeconds(60), stop); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task RunOnceAsync(CancellationToken stop)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.Now;

        // Giữ chỗ chưa đóng tiền quá hạn (cộng 2 phút ân hạn)
        await db.SessionMembers
            .Where(m => m.Status == "Chờ thanh toán" && m.HoldExpiresAt < now.AddMinutes(-2))
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, "Hết hạn"), stop);

        // Lịch hết hạn đăng ký mà chưa đủ người
        var expired = await db.GroupSessions.Where(x => x.Status == "Mở" && x.Deadline < now)
            .OrderBy(x => x.Deadline).Take(20).ToListAsync(stop);

        foreach (var s in expired)
        {
            // Còn người đang thanh toán dở thì chờ thêm tối đa 12 phút
            var pending = await db.SessionMembers.AnyAsync(m => m.SessionId == s.Id && m.Status == "Chờ thanh toán", stop);
            if (pending && s.Deadline > now.AddMinutes(-12)) continue;

            await SessionService.CancelAsync(db, s, "Hết hạn đăng ký mà chưa đủ người", false);
        }
    }
}
