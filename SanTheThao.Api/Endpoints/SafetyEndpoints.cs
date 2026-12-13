using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Endpoints;

public static class SafetyEndpoints
{
    public static void MapSafetyEndpoints(this WebApplication app)
    {
        // ----- Báo cáo một tin nhắn trong phòng chat của nhóm -----
        app.MapPost("/api/matches/{id:guid}/chat/{messageId:int}/report",
            async (Guid id, int messageId, ReportMessageRequest req, ClaimsPrincipal me, AppDbContext db) =>
            {
                var uid = UserIdOf(me)!.Value;
                if (!await InMatchAsync(db, id, uid))
                    return Results.Json("Bạn không ở trong phòng trò chuyện này.", statusCode: 403);

                var msg = await db.MatchMessages.AsNoTracking().FirstOrDefaultAsync(x => x.Id == messageId && x.MatchId == id);
                if (msg is null) return Results.NotFound();
                if (msg.UserId == uid) return Results.BadRequest("Bạn không báo cáo được tin nhắn của chính mình.");

                var reason = (req.Reason ?? "").Trim();
                if (reason.Length < 3) return Results.BadRequest("Bạn hãy ghi lý do (ít nhất 3 ký tự).");
                if (reason.Length > 300) reason = reason[..300];

                if (await db.ChatReports.AnyAsync(r => r.ReporterId == uid && r.MessageId == messageId))
                    return Results.BadRequest("Bạn đã báo cáo tin nhắn này rồi.");

                var snapshot = msg.Kind switch
                {
                    "video" => "[Video] " + msg.MediaUrl,
                    "voice" => "[Tin nhắn thoại] " + msg.MediaUrl,
                    "location" => $"[Vị trí] {msg.Latitude}, {msg.Longitude}",
                    _ => msg.Text
                };

                db.ChatReports.Add(new ChatReport
                {
                    ReporterId = uid,
                    ReportedUserId = msg.UserId,
                    MatchId = id,                                   // mã nhóm
                    MessageId = messageId,
                    MessageText = snapshot.Length > 1000 ? snapshot[..1000] : snapshot,
                    ImageUrl = msg.ImageUrl,
                    Reason = reason
                });

                var adminIds = await db.Users.Where(u => u.Role == "Admin").Select(u => u.Id).ToListAsync();
                foreach (var adminId in adminIds)
                    Notify.Add(db, adminId, "admin", "Có báo cáo vi phạm",
                        $"Một tin nhắn trong nhóm bị báo cáo: {reason}", "AdminReports");

                await db.SaveChangesAsync();
                return Results.Ok();
            }).RequireAuthorization();

        // ----- Chặn người dùng -----
        app.MapPost("/api/blocks/{userId:guid}", async (Guid userId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me)!.Value;
            if (userId == uid) return Results.BadRequest("Bạn không chặn được chính mình.");
            if (!await db.Users.AnyAsync(u => u.Id == userId)) return Results.NotFound();

            if (!await db.ChatBlocks.AnyAsync(b => b.UserId == uid && b.BlockedUserId == userId))
            {
                db.ChatBlocks.Add(new ChatBlock { UserId = uid, BlockedUserId = userId });
                try { await db.SaveChangesAsync(); } catch (DbUpdateException) { }   // bấm hai lần cùng lúc thì bỏ qua
            }
            return Results.Ok();
        }).RequireAuthorization();

        app.MapDelete("/api/blocks/{userId:guid}", async (Guid userId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me)!.Value;
            await db.ChatBlocks.Where(b => b.UserId == uid && b.BlockedUserId == userId).ExecuteDeleteAsync();
            return Results.Ok();
        }).RequireAuthorization();

        app.MapGet("/api/blocks", async (ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me)!.Value;
            var query =
                from b in db.ChatBlocks.AsNoTracking()
                join u in db.Users.AsNoTracking() on b.BlockedUserId equals u.Id
                where b.UserId == uid
                orderby b.CreatedAt descending
                select new BlockedUserDto(u.Id, u.FullName, b.CreatedAt);
            return await query.ToListAsync();
        }).RequireAuthorization();

        // ----- Đăng ký thiết bị nhận thông báo đẩy -----
        app.MapPost("/api/devices", async (RegisterDeviceRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me)!.Value;
            var token = (req.Token ?? "").Trim();
            if (token.Length < 20 || token.Length > 400) return Results.BadRequest("Mã thiết bị không hợp lệ.");

            var d = await db.DeviceTokens.FirstOrDefaultAsync(x => x.Token == token);
            if (d == null) db.DeviceTokens.Add(new DeviceToken { UserId = uid, Token = token });
            else { d.UserId = uid; d.UpdatedAt = DateTime.Now; }   // máy đổi tài khoản thì gán lại

            await db.SaveChangesAsync();

            // Mỗi người giữ tối đa 5 thiết bị mới nhất
            var extra = await db.DeviceTokens.Where(x => x.UserId == uid)
                .OrderByDescending(x => x.UpdatedAt).Skip(5).ToListAsync();
            if (extra.Count > 0)
            {
                db.DeviceTokens.RemoveRange(extra);
                await db.SaveChangesAsync();
            }
            return Results.Ok();
        }).RequireAuthorization();

        app.MapDelete("/api/devices", async (string token, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me)!.Value;
            await db.DeviceTokens.Where(x => x.Token == token && x.UserId == uid).ExecuteDeleteAsync();
            return Results.Ok();
        }).RequireAuthorization();

        // ----- Quản trị viên xử lý báo cáo -----
        var admin = app.MapGroup("/api/admin/reports").RequireAuthorization(p => p.RequireRole("Admin"));

        admin.MapGet("/", async (AppDbContext db) =>
        {
            var query =
                from r in db.ChatReports.AsNoTracking()
                join a in db.Users.AsNoTracking() on r.ReporterId equals a.Id
                join b in db.Users.AsNoTracking() on r.ReportedUserId equals b.Id
                orderby r.Status == "Mới" descending, r.CreatedAt descending
                select new ReportDto(r.Id, a.FullName, b.FullName, b.Id, r.MessageText, r.ImageUrl,
                    r.Reason, r.Status, r.AdminNote, r.CreatedAt, b.IsLocked);
            return await query.Take(100).ToListAsync();
        });

        admin.MapPost("/{id:int}/resolve", async (int id, ResolveReportRequest req, AppDbContext db) =>
        {
            var r = await db.ChatReports.FirstOrDefaultAsync(x => x.Id == id);
            if (r is null) return Results.NotFound();
            if (r.Status != "Mới") return Results.BadRequest("Báo cáo này đã được xử lý.");

            var note = (req.Note ?? "").Trim();
            r.Status = "Đã xử lý";
            r.AdminNote = note == "" ? null : note[..Math.Min(note.Length, 300)];
            r.HandledAt = DateTime.Now;

            if (req.LockUser)
            {
                var u = await db.Users.FirstOrDefaultAsync(x => x.Id == r.ReportedUserId);
                if (u != null && u.Role != "Admin") u.IsLocked = true;   // không khóa được quản trị viên
            }

            Notify.Add(db, r.ReporterId, "admin", "Báo cáo của bạn đã được xử lý",
                req.LockUser
                    ? "Quản trị viên đã khóa tài khoản vi phạm. Cảm ơn bạn đã báo cáo."
                    : "Quản trị viên đã xem và xử lý báo cáo của bạn. Cảm ơn bạn.");

            await db.SaveChangesAsync();
            return Results.Ok();
        });
    }

    // Chỉ thành viên của nhóm mới ở trong phòng chat (id phòng chính là mã nhóm)
    private static async Task<bool> InMatchAsync(AppDbContext db, Guid groupId, Guid uid) =>
        await db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == uid);

    private static Guid? UserIdOf(ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirst("sub")?.Value, out var id) ? id : null;
}
