using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Endpoints;

public record InsightDto(string Kind, string Title, string Detail, int? VenueId, string? VenueName,
    int Percent, string? Days, int FromHour, int ToHour, int Priority);

public static class InsightEndpoints
{
    private static readonly (int From, int To)[] Blocks = { (6, 9), (9, 12), (12, 15), (15, 18), (18, 21), (21, 22) };

    public static void MapInsightEndpoints(this WebApplication app)
    {
        app.MapGet("/api/owner/insights", async (ClaimsPrincipal me, AppDbContext db) =>
        {
            var today = DateTime.Today;
            var from = today.AddDays(-28);
            Guid? uid = Guid.TryParse(me.FindFirst("sub")?.Value, out var g) ? g : null;

            IQueryable<Venue> q = db.Venues.AsNoTracking().Where(v => v.IsActive);
            if (!me.IsInRole("Admin")) q = q.Where(v => v.OwnerId == uid);
            var venues = await q.ToListAsync();
            var ids = venues.Select(v => v.Id).ToList();
            if (ids.Count == 0) return Results.Ok(new List<InsightDto>());

            var result = new List<InsightDto>();

            // Số ngày thường và cuối tuần trong 4 tuần qua
            int weekdays = 0, weekends = 0;
            for (var d = from; d < today; d = d.AddDays(1))
            {
                if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) weekends++; else weekdays++;
            }

            var slots = await db.BookingSlots.AsNoTracking()
                .Where(s => ids.Contains(s.VenueId) && s.Date >= from && s.Date < today)
                .Select(s => new { s.VenueId, s.Date, s.Hour }).ToListAsync();
            var rules = await db.PriceRules.AsNoTracking()
                .Where(r => ids.Contains(r.VenueId) && r.IsActive).ToListAsync();

            // ----- Giờ vắng và giờ đông của từng sân -----
            foreach (var v in venues)
            {
                var vs = slots.Where(s => s.VenueId == v.Id).ToList();
                if (vs.Count < 8) continue;   // chưa đủ dữ liệu

                var low = new List<(double Occ, InsightDto Dto)>();
                var high = new List<(double Occ, InsightDto Dto)>();

                foreach (var weekend in new[] { false, true })
                {
                    var days = weekend ? weekends : weekdays;
                    if (days == 0) continue;
                    var dayName = weekend ? "cuối tuần" : "ngày thường";
                    var dayKey = weekend ? "weekend" : "weekday";

                    foreach (var (f, t) in Blocks)
                    {
                        // Đã có quy tắc phủ khung giờ này thì không gợi ý nữa
                        if (rules.Any(r => r.VenueId == v.Id && (r.Days == "all" || r.Days == dayKey)
                                           && r.FromHour <= f && r.ToHour >= t)) continue;

                        var booked = vs.Count(s => (s.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) == weekend
                                                   && s.Hour >= f && s.Hour < t);
                        var occ = booked / (double)(days * (t - f));
                        var pct = (int)Math.Round(occ * 100);

                        if (occ < 0.2)
                            low.Add((occ, new InsightDto("rule", $"{v.Name}: {dayName} {f}h-{t}h chỉ lấp {pct}% trong 4 tuần qua",
                                "Gợi ý giảm 20% khung giờ này để thu hút khách.", v.Id, v.Name, -20, dayKey, f, t, 70)));
                        else if (occ >= 0.85)
                            high.Add((occ, new InsightDto("rule", $"{v.Name}: {dayName} {f}h-{t}h gần như kín ({pct}%)",
                                "Bạn có thể tăng nhẹ 10% khung giờ này.", v.Id, v.Name, 10, dayKey, f, t, 50)));
                    }
                }

                result.AddRange(low.OrderBy(x => x.Occ).Take(3).Select(x => x.Dto));
                result.AddRange(high.OrderByDescending(x => x.Occ).Take(1).Select(x => x.Dto));
            }

            // ----- Khách quen chưa quay lại -----
            var recent = await db.Bookings.AsNoTracking()
                .Where(b => ids.Contains(b.VenueId) && b.Status == "Đã đặt" && b.Date >= today.AddDays(-60) && b.Date <= today)
                .Select(b => new { b.UserId, b.Date }).ToListAsync();
            var regulars = recent.Where(b => b.Date < today.AddDays(-21)).GroupBy(b => b.UserId)
                .Where(x => x.Count() >= 3).Select(x => x.Key).ToHashSet();
            var back = recent.Where(b => b.Date >= today.AddDays(-21)).Select(b => b.UserId).ToHashSet();
            var lapsed = regulars.Count(u => !back.Contains(u));
            if (lapsed > 0)
                result.Add(new InsightDto("promo", $"{lapsed} khách quen chưa quay lại hơn 3 tuần",
                    "Gợi ý tạo mã giảm 15% (hạn 14 ngày) để mời họ quay lại. Mã áp dụng cho mọi sân của bạn.",
                    null, null, 15, null, 0, 0, 60));

            // ----- Doanh thu 7 ngày qua so với 7 ngày trước -----
            var rev = await db.Bookings.AsNoTracking()
                .Where(b => ids.Contains(b.VenueId) && b.Status == "Đã đặt" && b.Date >= today.AddDays(-14) && b.Date < today)
                .Select(b => new { b.Date, b.TotalPrice }).ToListAsync();
            var thisWeek = rev.Where(b => b.Date >= today.AddDays(-7)).Sum(b => b.TotalPrice);
            var lastWeek = rev.Where(b => b.Date < today.AddDays(-7)).Sum(b => b.TotalPrice);
            if (lastWeek > 0)
            {
                var change = (double)((thisWeek - lastWeek) / lastWeek * 100);
                result.Add(new InsightDto("info",
                    $"Doanh thu 7 ngày qua {(change >= 0 ? "tăng" : "giảm")} {Math.Abs(Math.Round(change))}% so với 7 ngày trước",
                    $"{thisWeek:N0} đ so với {lastWeek:N0} đ.", null, null, 0, null, 0, 0, 10));
            }

            if (result.Count == 0)
                result.Add(new InsightDto("info", "Chưa đủ dữ liệu để gợi ý",
                    "Cần vài tuần có đơn đặt thì trợ lý mới tìm ra giờ vắng, giờ đông và khách quen.", null, null, 0, null, 0, 0, 0));

            return Results.Ok(result.OrderByDescending(i => i.Priority).Take(12).ToList());
        }).RequireAuthorization(p => p.RequireRole("Owner", "Admin"));
    }
}