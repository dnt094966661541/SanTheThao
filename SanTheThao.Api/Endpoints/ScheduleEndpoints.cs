using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Endpoints;

public static class ScheduleEndpoints
{
    private static readonly string[] DayModes = { "all", "weekday", "weekend" };

    public static void MapScheduleEndpoints(this WebApplication app)
    {
        // Giá (đã áp quy tắc), giờ đã đặt và giờ đóng cửa của một sân trong một ngày
        app.MapGet("/api/venues/{id:int}/hours", async (int id, DateTime date, AppDbContext db) =>
        {
            var v = await db.Venues.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
            if (v is null) return Results.NotFound();

            var d = date.Date;
            var rules = await db.PriceRules.AsNoTracking().Where(r => r.VenueId == id && r.IsActive).ToListAsync();
            var taken = (await db.BookingSlots.AsNoTracking().Where(s => s.VenueId == id && s.Date == d)
                .Select(s => s.Hour).ToListAsync()).ToHashSet();
            var closures = await db.VenueClosures.AsNoTracking().Where(c => c.VenueId == id && c.Date == d).ToListAsync();

            var list = Enumerable.Range(6, 16).Select(h =>
            {
                var (price, note) = Pricing.Adjusted(v, d, h, rules);
                return new HourInfoDto(h, price, note, taken.Contains(h), closures.Any(c => h >= c.FromHour && h < c.ToHour));
            }).ToList();

            return Results.Ok(list);
        });

        // ----- Chủ sân: quy tắc giá -----
        var g = app.MapGroup("/api/owner/venues").RequireAuthorization(p => p.RequireRole("Owner", "Admin"));

        g.MapGet("/{id:int}/rules", async (int id, ClaimsPrincipal me, AppDbContext db) =>
        {
            if (await OwnedAsync(me, db, id) is null) return Results.NotFound();
            return Results.Ok(await db.PriceRules.AsNoTracking().Where(r => r.VenueId == id).OrderBy(r => r.Id).ToListAsync());
        });

        g.MapPost("/{id:int}/rules", async (int id, PriceRuleRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            if (await OwnedAsync(me, db, id) is null) return Results.NotFound();

            var name = (req.Name ?? "").Trim();
            if (name == "" || name.Length > 40) return Results.BadRequest("Tên quy tắc từ 1 đến 40 ký tự.");
            if (req.Percent == 0 || req.Percent < -70 || req.Percent > 100)
                return Results.BadRequest("Phần trăm giảm tối đa 70, tăng tối đa 100.");
            if (!DayModes.Contains(req.Days)) return Results.BadRequest("Ngày áp dụng không hợp lệ.");
            if (req.FromHour < 6 || req.ToHour > 22 || req.FromHour >= req.ToHour)
                return Results.BadRequest("Khung giờ từ 6 đến 22, giờ bắt đầu nhỏ hơn giờ kết thúc.");
            if (req.DateFrom != null && req.DateTo != null && req.DateTo < req.DateFrom)
                return Results.BadRequest("Ngày kết thúc phải sau ngày bắt đầu.");
            if (await db.PriceRules.CountAsync(r => r.VenueId == id) >= 20)
                return Results.BadRequest("Mỗi sân tối đa 20 quy tắc.");

            db.PriceRules.Add(new PriceRule
            {
                VenueId = id,
                Name = name,
                Percent = req.Percent,
                Days = req.Days,
                FromHour = req.FromHour,
                ToHour = req.ToHour,
                DateFrom = req.DateFrom?.Date,
                DateTo = req.DateTo?.Date
            });
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        g.MapPost("/{id:int}/rules/{ruleId:int}/toggle", async (int id, int ruleId, ClaimsPrincipal me, AppDbContext db) =>
        {
            if (await OwnedAsync(me, db, id) is null) return Results.NotFound();
            var r = await db.PriceRules.FirstOrDefaultAsync(x => x.Id == ruleId && x.VenueId == id);
            if (r is null) return Results.NotFound();
            r.IsActive = !r.IsActive;
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        g.MapDelete("/{id:int}/rules/{ruleId:int}", async (int id, int ruleId, ClaimsPrincipal me, AppDbContext db) =>
        {
            if (await OwnedAsync(me, db, id) is null) return Results.NotFound();
            await db.PriceRules.Where(x => x.Id == ruleId && x.VenueId == id).ExecuteDeleteAsync();
            return Results.Ok();
        });

        // ----- Chủ sân: đóng sân -----
        g.MapGet("/{id:int}/closures", async (int id, ClaimsPrincipal me, AppDbContext db) =>
        {
            if (await OwnedAsync(me, db, id) is null) return Results.NotFound();
            return Results.Ok(await db.VenueClosures.AsNoTracking()
                .Where(c => c.VenueId == id && c.Date >= DateTime.Today)
                .OrderBy(c => c.Date).ThenBy(c => c.FromHour).ToListAsync());
        });

        g.MapPost("/{id:int}/closures", async (int id, ClosureRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var v = await OwnedAsync(me, db, id);
            if (v is null) return Results.NotFound();

            var date = req.Date.Date;
            if (date < DateTime.Today) return Results.BadRequest("Không đóng được ngày đã qua.");
            if (req.FromHour < 6 || req.ToHour > 22 || req.FromHour >= req.ToHour)
                return Results.BadRequest("Khung giờ từ 6 đến 22, giờ bắt đầu nhỏ hơn giờ kết thúc.");

            var reason = req.Reason is "Mưa" or "Bảo trì" ? req.Reason : "Khác";
            var note = (req.Note ?? "").Trim();

            var closure = new VenueClosure
            {
                VenueId = id,
                Date = date,
                FromHour = req.FromHour,
                ToHour = req.ToHour,
                Reason = reason,
                Note = note[..Math.Min(note.Length, 200)]
            };
            db.VenueClosures.Add(closure);
            await db.SaveChangesAsync();

            // Khách đã đặt trong khung giờ này: báo và cho đổi lịch miễn phí
            var affected = (await db.Bookings.Include(b => b.Slots)
                    .Where(b => b.VenueId == id && b.Date == date && b.CheckedInAt == null
                                && (b.Status == "Đã đặt" || b.Status == "Chờ thanh toán"))
                    .ToListAsync())
                .Where(b => b.Slots.Any(s => s.Hour >= req.FromHour && s.Hour < req.ToHour)).ToList();

            foreach (var b in affected)
            {
                b.RescheduleReason = $"Sân đóng cửa vì {reason.ToLower()} ngày {date:dd/MM/yyyy} ({req.FromHour}h-{req.ToHour}h)";
                b.ClosureId = closure.Id;
                Notify.Add(db, b.UserId, "booking", $"Sân {v.Name} đóng cửa vì {reason.ToLower()}",
                    $"Đơn ngày {date:dd/MM/yyyy} bị ảnh hưởng. Bạn được đổi lịch miễn phí hoặc hủy đơn (hoàn tiền). Mở Lịch sử để chọn.",
                    "//HistoryPage");
            }
            await db.SaveChangesAsync();

            return Results.Ok(new ClosureResult(affected.Count));
        });

        g.MapDelete("/{id:int}/closures/{closureId:int}", async (int id, int closureId, ClaimsPrincipal me, AppDbContext db) =>
        {
            if (await OwnedAsync(me, db, id) is null) return Results.NotFound();

            // Mở lại: gỡ cảnh báo đổi lịch của các đơn bị ảnh hưởng bởi lần đóng sân này
            await db.Bookings.Where(b => b.ClosureId == closureId)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.RescheduleReason, (string?)null)
                                          .SetProperty(b => b.ClosureId, (int?)null));
            await db.VenueClosures.Where(c => c.Id == closureId && c.VenueId == id).ExecuteDeleteAsync();
            return Results.Ok();
        });

        // ----- Khách: đổi lịch miễn phí cho đơn bị ảnh hưởng -----
        app.MapPost("/api/bookings/{id:guid}/reschedule", async (Guid id, RescheduleRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = Guid.TryParse(me.FindFirst("sub")?.Value, out var u) ? u : Guid.Empty;
            var b = await db.Bookings.Include(x => x.Slots).Include(x => x.Venue)
                .FirstOrDefaultAsync(x => x.Id == id && x.UserId == uid);
            if (b is null) return Results.NotFound();

            if (b.RescheduleReason == null) return Results.BadRequest("Đơn này không thuộc diện đổi lịch miễn phí.");
            if (b.Status != "Đã đặt" && b.Status != "Chờ thanh toán") return Results.BadRequest("Đơn này không đổi lịch được.");

            var hours = req.Hours.Distinct().OrderBy(h => h).ToList();
            var need = b.HoursCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;
            if (hours.Count != need) return Results.BadRequest($"Bạn cần chọn đúng {need} khung giờ.");
            if (hours.Any(h => h < 6 || h > 21)) return Results.BadRequest("Khung giờ không hợp lệ.");

            var date = req.Date.Date;
            if (hours.Any(h => date.AddHours(h + 1) <= DateTime.Now)) return Results.BadRequest("Có khung giờ đã qua.");

            var taken = await db.BookingSlots.Where(s => s.VenueId == b.VenueId && s.Date == date && s.BookingId != b.Id)
                .Select(s => s.Hour).ToListAsync();
            if (hours.Any(taken.Contains)) return Results.Conflict("Có khung giờ đã có người đặt. Bạn hãy chọn giờ khác.");

            var closed = await db.VenueClosures.Where(c => c.VenueId == b.VenueId && c.Date == date).ToListAsync();
            if (hours.Any(h => closed.Any(c => h >= c.FromHour && h < c.ToHour)))
                return Results.BadRequest("Sân đóng cửa ở khung giờ này.");

            await using var tx = await db.Database.BeginTransactionAsync();
            try
            {
                db.BookingSlots.RemoveRange(b.Slots);
                await db.SaveChangesAsync();

                db.BookingSlots.AddRange(hours.Select(h => new BookingSlot
                { BookingId = b.Id, VenueId = b.VenueId, Date = date, Hour = h }));
                b.Date = date;
                b.HoursCsv = string.Join(",", hours);
                b.RescheduleReason = null;
                b.ClosureId = null;

                if (b.Venue?.OwnerId != null)
                    Notify.Add(db, b.Venue.OwnerId.Value, "booking", "Khách đã đổi lịch",
                        $"Một đơn tại {b.Venue.Name} đã chuyển sang ngày {date:dd/MM/yyyy}, {string.Join(", ", hours.Select(h => $"{h}h"))}.");

                await db.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch (DbUpdateException)
            {
                return Results.Conflict("Có khung giờ vừa bị người khác đặt. Bạn hãy thử lại.");
            }
            return Results.Ok();
        }).RequireAuthorization();
    }

    // Chủ sân chỉ sửa được sân của mình, Admin sửa được mọi sân
    private static async Task<Venue?> OwnedAsync(ClaimsPrincipal me, AppDbContext db, int id)
    {
        var v = await db.Venues.FirstOrDefaultAsync(x => x.Id == id);
        if (v is null) return null;
        if (me.IsInRole("Admin")) return v;

        Guid? uid = Guid.TryParse(me.FindFirst("sub")?.Value, out var g) ? g : null;
        return v.OwnerId == uid ? v : null;
    }
}