using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Hubs;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Endpoints;

public static class ChatEndpoints
{
    private const string Forbidden = "Chỉ thành viên nhóm mới vào được phòng trò chuyện.";
    private const int MaxImageBytes = 8 * 1024 * 1024;

    // Đường dẫn giữ tên cũ để app không phải đổi. Bây giờ {id} là mã của nhóm.
    public static void MapChatEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/matches").RequireAuthorization();

        g.MapGet("/{id:guid}/chat", async (Guid id, int? after, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me)!.Value;
            var (grp, allowed) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.NotFound();
            if (!allowed) return Results.Json(Forbidden, statusCode: 403);

            var blocked = await db.ChatBlocks.AsNoTracking()
                .Where(b => b.UserId == uid).Select(b => b.BlockedUserId).ToListAsync();

            var afterId = after ?? 0;
            List<MatchMessage> list;
            if (afterId <= 0)
            {
                list = await db.MatchMessages.AsNoTracking()
                    .Where(x => x.MatchId == id && !blocked.Contains(x.UserId))
                    .OrderByDescending(x => x.Id).Take(100).ToListAsync();
                list.Reverse();
            }
            else
            {
                list = await db.MatchMessages.AsNoTracking()
                    .Where(x => x.MatchId == id && x.Id > afterId && !blocked.Contains(x.UserId))
                    .OrderBy(x => x.Id).Take(100).ToListAsync();
            }

            var userIds = list.Select(x => x.UserId).Distinct().ToList();
            var names = await db.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);

            // Đang xem phòng chat thì coi như đã đọc thông báo tin nhắn của nhóm này
            var route = $"MatchChat?id={id}";
            await db.Notifications
                .Where(n => n.UserId == uid && n.Type == "chat" && n.Route == route && n.ReadAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, DateTime.Now));

            var count = await db.GroupMembers.CountAsync(m => m.GroupId == id);

            return Results.Ok(new ChatResponse(list.Select(x => ToDto(x, names, uid)).ToList(), true, count, grp.Name));
        });

        g.MapPost("/{id:guid}/chat", async (Guid id, SendChatRequest req, ClaimsPrincipal me,
                                            AppDbContext db, IHubContext<ChatHub> hub) =>
        {
            var uid = UserIdOf(me)!.Value;
            var (grp, allowed) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.NotFound();
            if (!allowed) return Results.Json(Forbidden, statusCode: 403);

            var text = (req.Text ?? "").Trim();
            if (text == "") return Results.BadRequest("Bạn chưa nhập nội dung.");
            if (text.Length > 1000) return Results.BadRequest("Tin nhắn tối đa 1000 ký tự.");
            if (await TooFastAsync(db, uid)) return Results.BadRequest("Bạn gửi quá nhanh, hãy chờ một chút.");

            return await PostAsync(db, hub, grp, uid, text, null);
        });

        g.MapPost("/{id:guid}/chat/image", async (Guid id, HttpRequest request, ClaimsPrincipal me,
                                                  AppDbContext db, IHubContext<ChatHub> hub, IWebHostEnvironment env) =>
        {
            var uid = UserIdOf(me)!.Value;
            var (grp, allowed) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.NotFound();
            if (!allowed) return Results.Json(Forbidden, statusCode: 403);
            if (await TooFastAsync(db, uid)) return Results.BadRequest("Bạn gửi quá nhanh, hãy chờ một chút.");

            if (request.ContentLength > MaxImageBytes) return Results.BadRequest("Ảnh quá lớn, tối đa 8 MB.");

            using var ms = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await request.Body.ReadAsync(buffer)) > 0)
            {
                ms.Write(buffer, 0, read);
                if (ms.Length > MaxImageBytes) return Results.BadRequest("Ảnh quá lớn, tối đa 8 MB.");
            }
            var data = ms.ToArray();

            var ext = ImageExtension(data);
            if (ext is null) return Results.BadRequest("Chỉ nhận ảnh JPG, PNG hoặc WebP.");

            var dir = Path.Combine(env.ContentRootPath, "uploads", "chat");
            Directory.CreateDirectory(dir);
            var fileName = $"chat-{Guid.NewGuid():N}{ext}";
            await File.WriteAllBytesAsync(Path.Combine(dir, fileName), data);

            return await PostAsync(db, hub, grp, uid, "", "/uploads/chat/" + fileName);
        });
    }

    private static async Task<IResult> PostAsync(AppDbContext db, IHubContext<ChatHub> hub,
                                                 PlayGroup grp, Guid uid, string text, string? imageUrl)
    {
        var msg = new MatchMessage { MatchId = grp.Id, UserId = uid, Text = text, ImageUrl = imageUrl };
        db.MatchMessages.Add(msg);

        var senderName = await db.Users.AsNoTracking()
            .Where(u => u.Id == uid).Select(u => u.FullName).FirstOrDefaultAsync() ?? "Người dùng";

        // Báo cho các thành viên còn lại, trừ người đã chặn người gửi
        var recipients = await db.GroupMembers.Where(m => m.GroupId == grp.Id && m.UserId != uid)
            .Select(m => m.UserId).ToListAsync();

        var blockers = await db.ChatBlocks
            .Where(b => b.BlockedUserId == uid && recipients.Contains(b.UserId))
            .Select(b => b.UserId).ToListAsync();
        recipients = recipients.Where(r => !blockers.Contains(r)).ToList();

        // Mỗi người chỉ giữ một thông báo chưa đọc cho mỗi nhóm
        var route = $"MatchChat?id={grp.Id}";
        var olds = await db.Notifications
            .Where(n => recipients.Contains(n.UserId) && n.Type == "chat" && n.Route == route && n.ReadAt == null)
            .ToListAsync();
        db.Notifications.RemoveRange(olds);

        var preview = text == "" ? "📷 Đã gửi một ảnh" : (text.Length > 60 ? text[..60] + "…" : text);
        foreach (var r in recipients)
            Notify.Add(db, r, "chat", $"Tin nhắn mới - nhóm {grp.Name}", $"{senderName}: {preview}", route);

        await db.SaveChangesAsync();

        // Báo cho những người đang mở phòng chat (chỉ tín hiệu, nội dung họ tự lấy lại)
        await hub.Clients.Group(ChatHub.Group(grp.Id)).SendAsync("NewMessage", grp.Id);

        return Results.Ok(ToDto(msg, new Dictionary<Guid, string> { [uid] = senderName }, uid));
    }

    private static async Task<bool> TooFastAsync(AppDbContext db, Guid uid)
    {
        var since = DateTime.Now.AddMinutes(-1);
        return await db.MatchMessages.CountAsync(x => x.UserId == uid && x.CreatedAt > since) >= 20;
    }

    private static async Task<(PlayGroup? Group, bool Allowed)> AccessAsync(AppDbContext db, Guid groupId, Guid uid)
    {
        var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == groupId);
        if (grp is null) return (null, false);

        var ok = await db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == uid);
        return (grp, ok);
    }

    private static ChatMessageDto ToDto(MatchMessage x, Dictionary<Guid, string> names, Guid uid) =>
        new(x.Id, x.UserId, names.GetValueOrDefault(x.UserId, "Người dùng"), x.Text, x.ImageUrl, x.CreatedAt, x.UserId == uid);

    private static string? ImageExtension(byte[] d)
    {
        if (d.Length > 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF) return ".jpg";
        if (d.Length > 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47) return ".png";
        if (d.Length > 12 && d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F'
                          && d[8] == 'W' && d[9] == 'E' && d[10] == 'B' && d[11] == 'P') return ".webp";
        return null;
    }

    private static Guid? UserIdOf(ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirst("sub")?.Value, out var id) ? id : null;
}