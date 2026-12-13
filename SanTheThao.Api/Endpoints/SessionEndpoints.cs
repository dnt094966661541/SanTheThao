using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Hubs;
using SanTheThao.Api.Models;
using SanTheThao.Api.Services;

namespace SanTheThao.Api.Endpoints;

public static class SessionEndpoints
{
    public static void MapSessionEndpoints(this WebApplication app)
    {
        // Các sân đúng môn của nhóm
        app.MapGet("/api/groups/{id:guid}/venues", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();
            if (!await IsMemberAsync(db, id, uid)) return Results.StatusCode(403);

            var sport = GroupSports.Find(grp.Sport)?.VenueSport;
            var list = await db.Venues.AsNoTracking().Where(v => v.IsActive && v.Sport == sport)
                .OrderBy(v => v.Name)
                .Select(v => new GroupVenueDto(v.Id, v.Name, v.District, v.PricePerHour)).ToListAsync();
            return Results.Ok(list);
        }).RequireAuthorization();

        // Danh sách lịch chơi của nhóm
        app.MapGet("/api/groups/{id:guid}/sessions", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();
            if (!await IsMemberAsync(db, id, uid)) return Results.StatusCode(403);

            var sessions = await db.GroupSessions.AsNoTracking()
                .Where(x => x.GroupId == id && (x.Status == "Mở" || x.Date >= DateTime.Today.AddDays(-7)))
                .OrderBy(x => x.Status == "Mở" ? 0 : 1).ThenBy(x => x.Date).ThenBy(x => x.StartHour)
                .Take(30).ToListAsync();

            var ids = sessions.Select(x => x.Id).ToList();
            var members = await db.SessionMembers.AsNoTracking().Where(m => ids.Contains(m.SessionId)).ToListAsync();
            var venueIds = sessions.Select(x => x.VenueId).Distinct().ToList();
            var venues = await db.Venues.AsNoTracking().Where(v => venueIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, v => v.Name);
            var userIds = members.Select(m => m.UserId).Concat(sessions.Select(x => x.CreatorId)).Distinct().ToList();
            var names = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName);
            var now = DateTime.Now;

            var result = sessions.Select(s =>
            {
                var ms = members.Where(m => m.SessionId == s.Id).ToList();
                var paid = ms.Where(m => m.Status == "Đã đóng").ToList();
                var pending = ms.Count(m => m.Status == "Chờ thanh toán" && m.HoldExpiresAt > now);

                var mine = ms.Where(m => m.UserId == uid).OrderByDescending(m => m.CreatedAt).ToList();
                var my = mine.FirstOrDefault(m => m.Status == "Đã đóng")
                         ?? mine.FirstOrDefault(m => m.Status == "Chờ thanh toán" && m.HoldExpiresAt > now)
                         ?? mine.FirstOrDefault(m => m.Status == "Cần hoàn tiền")
                         ?? mine.FirstOrDefault(m => m.Status == "Đã hoàn tiền");

                var open = s.Status == "Mở" && s.Deadline > now;
                var canJoin = open
                              && (my == null || my.Status == "Cần hoàn tiền" || my.Status == "Đã hoàn tiền")
                              && paid.Count + pending < s.PlayersNeeded;

                var start = s.Date.AddHours(s.StartHour);
                var canCancel = (s.CreatorId == uid || grp.OwnerId == uid)
                                && (s.Status == "Mở" || (s.Status == "Đã đặt" && start > now));

                return new SessionDto(s.Id, s.GroupId, s.VenueId, venues.GetValueOrDefault(s.VenueId, ""), s.Date,
                    s.StartHour, s.DurationHours, s.PlayersNeeded, paid.Count, s.PricePerPerson, s.TotalPrice, s.Deadline,
                    s.Status, names.GetValueOrDefault(s.CreatorId, ""), s.CreatorId == uid, my?.Status, my?.Id,
                    my != null && my.Status == "Chờ thanh toán" ? (int)(my.HoldExpiresAt - now).TotalSeconds : 0,
                    s.CancelReason, canJoin, canCancel,
                    paid.Select(p => new SessionMemberDto(names.GetValueOrDefault(p.UserId, "Người dùng"), p.Status)).ToList());
            }).ToList();

            return Results.Ok(result);
        }).RequireAuthorization();

        // Tạo lịch chơi
        app.MapPost("/api/groups/{id:guid}/sessions", async (Guid id, CreateSessionRequest req, ClaimsPrincipal me, AppDbContext db, IHubContext<ChatHub> hub) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();
            if (!await IsMemberAsync(db, id, uid)) return Results.StatusCode(403);

            var info = GroupSports.Find(grp.Sport);
            if (info is null) return Results.BadRequest("Môn thể thao của nhóm không hợp lệ.");
            if (req.PlayersNeeded < info.MinPlayers || req.PlayersNeeded > info.MaxPlayers)
                return Results.BadRequest($"Số người mỗi buổi chơi từ {info.MinPlayers} đến {info.MaxPlayers}.");
            if (req.DurationHours is < 1 or > 3 || req.StartHour < 6 || req.StartHour + req.DurationHours > 22)
                return Results.BadRequest("Khung giờ từ 6h đến 22h, tối đa 3 giờ liền nhau.");

            var date = req.Date.Date;
            if (date > DateTime.Today.AddDays(30)) return Results.BadRequest("Chỉ tạo lịch trong 30 ngày tới.");

            var before = req.DeadlineHoursBefore is 2 or 6 or 24 or 48 ? req.DeadlineHoursBefore : 24;
            var deadline = date.AddHours(req.StartHour).AddHours(-before);
            if (deadline <= DateTime.Now.AddMinutes(30))
                return Results.BadRequest("Giờ chơi quá gần so với hạn đóng tiền. Hãy chọn hạn ngắn hơn hoặc ngày xa hơn.");

            var venue = await db.Venues.AsNoTracking().FirstOrDefaultAsync(v => v.Id == req.VenueId && v.IsActive);
            if (venue is null || venue.Sport != info.VenueSport) return Results.BadRequest("Sân này không đúng môn của nhóm.");

            var hours = Enumerable.Range(req.StartHour, req.DurationHours).ToList();
            var slotError = await SessionService.SlotsErrorAsync(db, venue.Id, date, hours);
            if (slotError != null) return Results.BadRequest(slotError);

            if (await db.GroupSessions.CountAsync(x => x.GroupId == id && x.Status == "Mở") >= 5)
                return Results.BadRequest("Nhóm đang có quá nhiều lịch chơi mở (tối đa 5).");
            if (await db.GroupSessions.CountAsync(x => x.CreatorId == uid && x.Status == "Mở") >= 3)
                return Results.BadRequest("Bạn đang có 3 lịch chơi mở, hãy chờ hoặc hủy bớt.");

            var rules = await db.PriceRules.AsNoTracking().Where(r => r.VenueId == venue.Id && r.IsActive).ToListAsync();
            var total = hours.Sum(h => Pricing.Adjusted(venue, date, h, rules).Price);
            var perPerson = Math.Ceiling(total / req.PlayersNeeded / 1000m) * 1000m;
            if (perPerson < 5000) return Results.BadRequest("Mỗi người cần đóng từ 5.000 đ trở lên. Hãy giảm số người hoặc chọn thêm giờ.");

            var session = new GroupSession
            {
                GroupId = id,
                CreatorId = uid,
                VenueId = venue.Id,
                Date = date,
                StartHour = req.StartHour,
                DurationHours = req.DurationHours,
                PlayersNeeded = req.PlayersNeeded,
                TotalPrice = total,
                PricePerPerson = perPerson,
                Deadline = deadline
            };
            db.GroupSessions.Add(session);

            var who = me.FindFirst("name")?.Value ?? "Một thành viên";
            var others = await db.GroupMembers.Where(m => m.GroupId == id && m.UserId != uid).Select(m => m.UserId).ToListAsync();
            foreach (var o in others)
                Notify.Add(db, o, "group", $"Lịch chơi mới - nhóm {grp.Name}",
                    $"{who} tạo lịch {venue.Name} ngày {date:dd/MM/yyyy} lúc {req.StartHour}h, cần {req.PlayersNeeded} người, mỗi người {perPerson:N0} đ. Hạn đóng tiền {deadline:HH:mm dd/MM}.",
                    $"GroupDetail?id={id}");

            await db.SaveChangesAsync();

            var summary = $"📅 Lịch chơi mới: {venue.Name}\n🗓 {date:dd/MM/yyyy} · {req.StartHour:00}h-{req.StartHour + req.DurationHours:00}h\n" +
                          $"👥 Cần {req.PlayersNeeded} người · 💰 {perPerson:N0} đ/người\n⏰ Hạn đóng tiền: {deadline:HH:mm dd/MM}";
            await GroupChat.PostSystemAsync(db, id, uid, summary, session.Id, pin: true);
            await hub.Clients.Group(ChatHub.Group(id)).SendAsync("NewMessage", id);

            return Results.Ok();
        }).RequireAuthorization();

        // Tham gia: giữ chỗ 10 phút để đóng tiền
        app.MapPost("/api/sessions/{sid:guid}/join", async (Guid sid, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var s = await db.GroupSessions.FirstOrDefaultAsync(x => x.Id == sid);
            if (s is null) return Results.NotFound();
            if (!await IsMemberAsync(db, s.GroupId, uid)) return Results.StatusCode(403);

            var now = DateTime.Now;
            if (s.Status != "Mở" || s.Deadline <= now) return Results.BadRequest("Lịch chơi này không còn nhận đăng ký.");

            var existing = await db.SessionMembers.FirstOrDefaultAsync(m => m.SessionId == sid && m.UserId == uid
                && (m.Status == "Đã đóng" || (m.Status == "Chờ thanh toán" && m.HoldExpiresAt > now)));
            if (existing != null)
            {
                if (existing.Status == "Đã đóng") return Results.BadRequest("Bạn đã đóng tiền cho lịch chơi này rồi.");
                return Results.Ok(new JoinSessionResult(existing.Id, existing.Amount, (int)(existing.HoldExpiresAt - now).TotalSeconds));
            }

            var hours = Enumerable.Range(s.StartHour, s.DurationHours).ToList();
            var slotError = await SessionService.SlotsErrorAsync(db, s.VenueId, s.Date, hours);
            if (slotError != null)
            {
                await SessionService.CancelAsync(db, s, "Giờ sân không còn trống: " + slotError, false);
                return Results.BadRequest("Giờ sân không còn trống nên lịch chơi đã bị hủy.");
            }

            var (paid, pending) = await SessionService.CountsAsync(db, sid);
            if (paid + pending >= s.PlayersNeeded)
                return Results.BadRequest("Lịch chơi đã đủ người (có người đang thanh toán dở, bạn thử lại sau ít phút).");

            var m = new SessionMember { SessionId = sid, UserId = uid, Amount = s.PricePerPerson, HoldExpiresAt = now.AddMinutes(10) };
            db.SessionMembers.Add(m);
            await db.SaveChangesAsync();
            return Results.Ok(new JoinSessionResult(m.Id, m.Amount, 600));
        }).RequireAuthorization();

        // Rút lui
        app.MapPost("/api/sessions/{sid:guid}/withdraw", async (Guid sid, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var s = await db.GroupSessions.FirstOrDefaultAsync(x => x.Id == sid);
            if (s is null) return Results.NotFound();
            if (s.Status == "Đã đặt") return Results.BadRequest("Sân đã được đặt nên bạn không rút lui được. Hãy liên hệ người tạo lịch.");
            if (s.Status != "Mở") return Results.BadRequest("Lịch chơi này đã đóng.");

            var mine = await db.SessionMembers.Where(m => m.SessionId == sid && m.UserId == uid
                && (m.Status == "Đã đóng" || m.Status == "Chờ thanh toán")).ToListAsync();
            if (mine.Count == 0) return Results.BadRequest("Bạn chưa tham gia lịch chơi này.");

            var refunds = 0;
            foreach (var m in mine)
            {
                if (m.Status == "Đã đóng") { m.Status = "Cần hoàn tiền"; refunds++; }
                else m.Status = "Đã rút";
            }
            if (refunds > 0)
            {
                Notify.Add(db, uid, "group", "Đã rút khỏi lịch chơi", "Khoản đã đóng của bạn sẽ được hoàn lại.", $"GroupDetail?id={s.GroupId}");
                await SessionService.NotifyAdminsAsync(db, refunds);
            }
            await db.SaveChangesAsync();
            return Results.Ok();
        }).RequireAuthorization();

        // Hủy lịch (người tạo lịch hoặc chủ nhóm)
        app.MapPost("/api/sessions/{sid:guid}/cancel", async (Guid sid, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var s = await db.GroupSessions.FirstOrDefaultAsync(x => x.Id == sid);
            if (s is null) return Results.NotFound();

            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == s.GroupId);
            if (s.CreatorId != uid && grp?.OwnerId != uid) return Results.StatusCode(403);
            if (s.Status == "Đã hủy") return Results.BadRequest("Lịch chơi này đã hủy rồi.");

            if (s.Status == "Đã đặt")
            {
                if (s.Date.AddHours(s.StartHour) <= DateTime.Now)
                    return Results.BadRequest("Buổi chơi đã đến giờ nên không hủy được.");
                var b = s.BookingId == null ? null : await db.Bookings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == s.BookingId);
                if (b?.CheckedInAt != null) return Results.BadRequest("Đơn đã check-in nên không hủy được.");
            }

            await SessionService.CancelAsync(db, s, "Người tạo lịch đã hủy buổi chơi");
            return Results.Ok();
        }).RequireAuthorization();

        // App hỏi kết quả đóng tiền
        app.MapGet("/api/sessions/members/{mid:guid}/state", async (Guid mid, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var m = await db.SessionMembers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == mid && x.UserId == uid);
            if (m is null) return Results.NotFound();
            var s = await db.GroupSessions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == m.SessionId);
            if (s is null) return Results.NotFound();

            var venue = await db.Venues.AsNoTracking().Where(v => v.Id == s.VenueId).Select(v => v.Name).FirstOrDefaultAsync();
            var left = m.Status == "Chờ thanh toán" ? (int)Math.Max(0, (m.HoldExpiresAt - DateTime.Now).TotalSeconds) : 0;
            return Results.Ok(new SessionMemberStateDto(m.Status, s.Status, left, m.Amount, $"{venue} · {s.Date:dd/MM} {s.StartHour}h"));
        }).RequireAuthorization();

        // Địa chỉ thanh toán VNPay cho một lượt giữ chỗ
        app.MapPost("/api/payments/vnpay/create-session",
            async (CreateSessionPaymentRequest req, HttpContext http, ClaimsPrincipal me, AppDbContext db, IConfiguration config) =>
            {
                var uid = UserIdOf(me);
                var opt = VnPayOptions.From(config);
                if (!opt.IsConfigured) return Results.Json("Thanh toán VNPay chưa được cấu hình trên máy chủ.", statusCode: 503);

                var m = await db.SessionMembers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == req.SessionMemberId && x.UserId == uid);
                if (m is null) return Results.NotFound();
                var s = await db.GroupSessions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == m.SessionId);
                if (s is null || s.Status != "Mở") return Results.BadRequest("Lịch chơi này không còn nhận đăng ký.");
                if (m.Status == "Đã đóng") return Results.BadRequest("Bạn đã đóng tiền rồi.");
                if (m.Status != "Chờ thanh toán" || m.HoldExpiresAt <= DateTime.Now)
                    return Results.BadRequest("Hết thời gian giữ chỗ. Bạn hãy bấm Tham gia lại.");

                var remaining = m.HoldExpiresAt - DateTime.Now;
                var tx = new PaymentTransaction
                {
                    BookingId = m.Id,
                    UserId = uid,
                    Kind = "session",
                    Amount = m.Amount,
                    TxnRef = Guid.NewGuid().ToString("N")[..20].ToUpperInvariant()
                };
                db.PaymentTransactions.Add(tx);
                await db.SaveChangesAsync();

                var url = VnPayLib.CreatePayUrl(opt, tx.TxnRef, tx.Amount,
                    $"Thanh toan lich choi nhom {s.Id.ToString("N")[..8].ToUpperInvariant()}",
                    ClientIp(http), DateTime.UtcNow.AddHours(7).Add(remaining));
                return Results.Ok(new PaymentUrlDto(url, tx.TxnRef, (int)remaining.TotalSeconds));
            }).RequireAuthorization();

        // ----- Quản trị viên: hoàn tiền cho lịch chơi nhóm -----
        app.MapGet("/api/admin/refunds", async (AppDbContext db) =>
        {
            var list = await db.SessionMembers.AsNoTracking().Where(m => m.Status == "Cần hoàn tiền")
                .OrderBy(m => m.PaidAt).Take(100).ToListAsync();

            var sIds = list.Select(m => m.SessionId).Distinct().ToList();
            var sessions = await db.GroupSessions.AsNoTracking().Where(x => sIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
            var gIds = sessions.Values.Select(x => x.GroupId).Distinct().ToList();
            var groups = await db.PlayGroups.AsNoTracking().Where(g => gIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.Name);
            var vIds = sessions.Values.Select(x => x.VenueId).Distinct().ToList();
            var venues = await db.Venues.AsNoTracking().Where(v => vIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, v => v.Name);
            var uIds = list.Select(m => m.UserId).Distinct().ToList();
            var users = await db.Users.AsNoTracking().Where(u => uIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);

            return Results.Ok(list.Where(m => sessions.ContainsKey(m.SessionId)).Select(m =>
            {
                var s = sessions[m.SessionId];
                return new RefundItemDto(m.Id, users.GetValueOrDefault(m.UserId, "Người dùng"), m.Amount,
                    groups.GetValueOrDefault(s.GroupId, ""), venues.GetValueOrDefault(s.VenueId, ""), s.Date,
                    s.CancelReason ?? "Rút lui khỏi lịch chơi");
            }).ToList());
        }).RequireAuthorization(p => p.RequireRole("Admin"));

        app.MapPost("/api/admin/refunds/{mid:guid}/done", async (Guid mid, AppDbContext db) =>
        {
            var m = await db.SessionMembers.FirstOrDefaultAsync(x => x.Id == mid && x.Status == "Cần hoàn tiền");
            if (m is null) return Results.NotFound();

            m.Status = "Đã hoàn tiền";
            Notify.Add(db, m.UserId, "group", "Bạn đã được hoàn tiền", $"Khoản {m.Amount:N0} đ đã được hoàn lại cho bạn.");
            await db.SaveChangesAsync();
            return Results.Ok();
        }).RequireAuthorization(p => p.RequireRole("Admin"));
    }

    private static Task<bool> IsMemberAsync(AppDbContext db, Guid groupId, Guid uid) =>
        db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == uid);

    private static string ClientIp(HttpContext http)
    {
        var ip = http.Connection.RemoteIpAddress;
        if (ip is null || System.Net.IPAddress.IsLoopback(ip)) return "127.0.0.1";
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? ip.ToString() : "127.0.0.1";
    }

    private static Guid UserIdOf(ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
}
