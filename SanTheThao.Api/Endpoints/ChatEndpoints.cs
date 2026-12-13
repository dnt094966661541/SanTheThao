using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Hubs;
using SanTheThao.Api.Models;
using SanTheThao.Api.Services;

namespace SanTheThao.Api.Endpoints;

public static class ChatEndpoints
{
    private const string Forbidden = "Chỉ thành viên nhóm mới vào được phòng trò chuyện.";
    private const string NoGroup = "Không tìm thấy nhóm này. Bạn hãy thoát ra và vào lại từ trang chi tiết nhóm.";
    private const int MaxImageBytes = 8 * 1024 * 1024;
    private const int MaxVideoBytes = 20 * 1024 * 1024;
    private const int MaxVoiceBytes = 5 * 1024 * 1024;

    // Đường dẫn giữ tên cũ để app không phải đổi. {id} là mã của nhóm.
    public static void MapChatEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/matches").RequireAuthorization();

        // ----- Đọc tin nhắn -----
        g.MapGet("/{id:guid}/chat", async (Guid id, int? after, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (role is null) return Results.Json(Forbidden, statusCode: 403);

            var blocked = await db.ChatBlocks.AsNoTracking().Where(b => b.UserId == uid)
                .Select(b => b.BlockedUserId).ToListAsync();
            var hidden = await db.MessageHides.AsNoTracking().Where(h => h.UserId == uid && h.GroupId == id)
                .Select(h => h.MessageId).ToListAsync();
            var starred = (await db.MessageStars.AsNoTracking().Where(s => s.UserId == uid && s.GroupId == id)
                .Select(s => s.MessageId).ToListAsync()).ToHashSet();

            IQueryable<MatchMessage> q = db.MatchMessages.AsNoTracking()
                .Where(x => x.MatchId == id && !blocked.Contains(x.UserId) && !hidden.Contains(x.Id));

            var afterId = after ?? 0;
            List<MatchMessage> list;
            if (afterId <= 0)
            {
                list = await q.OrderByDescending(x => x.Id).Take(100).ToListAsync();
                list.Reverse();
            }
            else
            {
                list = await q.Where(x => x.Id > afterId).OrderBy(x => x.Id).Take(100).ToListAsync();
            }

            var pinnedRaw = await db.MatchMessages.AsNoTracking()
                .Where(x => x.MatchId == id && x.IsPinned && x.RecalledAt == null && !blocked.Contains(x.UserId))
                .OrderByDescending(x => x.PinnedAt).Take(5).ToListAsync();

            var names = await NamesAsync(db, list.Concat(pinnedRaw));

            // Đang xem phòng chat thì coi như đã đọc thông báo tin nhắn của nhóm này
            var route = $"MatchChat?id={id}";
            await db.Notifications
                .Where(n => n.UserId == uid && n.Type == "chat" && n.Route == route && n.ReadAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, DateTime.Now));

            var count = await db.GroupMembers.CountAsync(m => m.GroupId == id);
            var manager = GroupRoles.IsManager(role);

            return Results.Ok(new ChatResponse(
                list.Select(x => ToDto(x, names, uid, manager, starred)).ToList(), true, count, grp.Name,
                pinnedRaw.Select(x => ToDto(x, names, uid, manager, starred)).ToList(), role, grp.AvatarUrl));
        });

        // ----- Các tin đã đánh dấu quan trọng của tôi -----
        g.MapGet("/{id:guid}/chat/starred", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (role is null) return Results.Json(Forbidden, statusCode: 403);

            var ids = await db.MessageStars.AsNoTracking().Where(s => s.UserId == uid && s.GroupId == id)
                .OrderByDescending(s => s.CreatedAt).Select(s => s.MessageId).Take(100).ToListAsync();
            var list = await db.MatchMessages.AsNoTracking().Where(x => ids.Contains(x.Id) && x.RecalledAt == null).ToListAsync();
            list = list.OrderBy(x => x.Id).ToList();

            var names = await NamesAsync(db, list);
            var manager = GroupRoles.IsManager(role);
            var all = ids.ToHashSet();
            return Results.Ok(list.Select(x => ToDto(x, names, uid, manager, all)).ToList());
        });

        // ----- Gửi tin chữ -----
        g.MapPost("/{id:guid}/chat", async (Guid id, SendChatRequest req, ClaimsPrincipal me,
                                            AppDbContext db, IHubContext<ChatHub> hub) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (role is null) return Results.Json(Forbidden, statusCode: 403);

            var text = (req.Text ?? "").Trim();
            if (text == "") return Results.BadRequest("Bạn chưa nhập nội dung.");
            if (text.Length > 1000) return Results.BadRequest("Tin nhắn tối đa 1000 ký tự.");
            if (await TooFastAsync(db, uid)) return Results.BadRequest("Bạn gửi quá nhanh, hãy chờ một chút.");

            var msg = new MatchMessage { MatchId = id, UserId = uid, Text = text };
            return await PostAsync(db, hub, grp, uid, msg, text.Length > 60 ? text[..60] + "…" : text);
        });

        // ----- Gửi ảnh -----
        g.MapPost("/{id:guid}/chat/image", async (Guid id, HttpRequest request, ClaimsPrincipal me,
                                                  AppDbContext db, IHubContext<ChatHub> hub, IWebHostEnvironment env) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (role is null) return Results.Json(Forbidden, statusCode: 403);
            if (await TooFastAsync(db, uid)) return Results.BadRequest("Bạn gửi quá nhanh, hãy chờ một chút.");

            var data = await ReadBodyAsync(request, MaxImageBytes);
            if (data is null) return Results.BadRequest("Ảnh quá lớn, tối đa 8 MB.");

            var ext = ImageExtension(data);
            if (ext is null) return Results.BadRequest("Chỉ nhận ảnh JPG, PNG hoặc WebP.");

            var url = await SaveAsync(env, data, "chat", ext);
            var msg = new MatchMessage { MatchId = id, UserId = uid, ImageUrl = url };
            return await PostAsync(db, hub, grp, uid, msg, "📷 Đã gửi một ảnh");
        });

        // ----- Gửi video -----
        g.MapPost("/{id:guid}/chat/video", async (Guid id, HttpRequest request, ClaimsPrincipal me,
                                                  AppDbContext db, IHubContext<ChatHub> hub, IWebHostEnvironment env) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (role is null) return Results.Json(Forbidden, statusCode: 403);
            if (await TooFastAsync(db, uid)) return Results.BadRequest("Bạn gửi quá nhanh, hãy chờ một chút.");

            var data = await ReadBodyAsync(request, MaxVideoBytes);
            if (data is null) return Results.BadRequest("Video quá lớn, tối đa 20 MB (khoảng 1 phút).");

            var ext = VideoExtension(data);
            if (ext is null) return Results.BadRequest("Chỉ nhận video MP4, MOV hoặc WebM.");

            var url = await SaveAsync(env, data, "chat", ext);
            var msg = new MatchMessage { MatchId = id, UserId = uid, Kind = "video", MediaUrl = url };
            return await PostAsync(db, hub, grp, uid, msg, "🎬 Đã gửi một video");
        });

        // ----- Gửi tin nhắn thoại -----
        g.MapPost("/{id:guid}/chat/voice", async (Guid id, int? seconds, HttpRequest request, ClaimsPrincipal me,
                                                  AppDbContext db, IHubContext<ChatHub> hub, IWebHostEnvironment env) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (role is null) return Results.Json(Forbidden, statusCode: 403);
            if (await TooFastAsync(db, uid)) return Results.BadRequest("Bạn gửi quá nhanh, hãy chờ một chút.");

            var data = await ReadBodyAsync(request, MaxVoiceBytes);
            if (data is null) return Results.BadRequest("Tin nhắn thoại quá lớn, tối đa 5 MB.");
            if (!IsMp4Container(data)) return Results.BadRequest("Định dạng ghi âm không hợp lệ.");

            var url = await SaveAsync(env, data, "chat", ".m4a");
            var msg = new MatchMessage
            {
                MatchId = id,
                UserId = uid,
                Kind = "voice",
                MediaUrl = url,
                DurationSec = Math.Clamp(seconds ?? 0, 1, 300)
            };
            return await PostAsync(db, hub, grp, uid, msg, "🎤 Tin nhắn thoại");
        });

        // ----- Gửi vị trí -----
        g.MapPost("/{id:guid}/chat/location", async (Guid id, SendLocationRequest req, ClaimsPrincipal me,
                                                     AppDbContext db, IHubContext<ChatHub> hub) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (role is null) return Results.Json(Forbidden, statusCode: 403);
            if (await TooFastAsync(db, uid)) return Results.BadRequest("Bạn gửi quá nhanh, hãy chờ một chút.");

            if (!double.IsFinite(req.Latitude) || !double.IsFinite(req.Longitude)
                || Math.Abs(req.Latitude) > 90 || Math.Abs(req.Longitude) > 180)
                return Results.BadRequest("Tọa độ không hợp lệ.");

            var note = (req.Note ?? "").Trim();
            if (note.Length > 100) note = note[..100];

            var msg = new MatchMessage
            {
                MatchId = id,
                UserId = uid,
                Kind = "location",
                Text = note,
                Latitude = Math.Round(req.Latitude, 6),
                Longitude = Math.Round(req.Longitude, 6)
            };
            return await PostAsync(db, hub, grp, uid, msg, "📍 Đã chia sẻ một vị trí");
        });

        // ----- Thu hồi -----
        g.MapPost("/{id:guid}/chat/{messageId:int}/recall", async (Guid id, int messageId, ClaimsPrincipal me,
                                                                    AppDbContext db, IHubContext<ChatHub> hub, IWebHostEnvironment env) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (role is null) return Results.Json(Forbidden, statusCode: 403);

            var m = await db.MatchMessages.FirstOrDefaultAsync(x => x.Id == messageId && x.MatchId == id);
            if (m is null) return Results.NotFound();
            if (m.RecalledAt != null) return Results.BadRequest("Tin nhắn này đã được thu hồi.");
            if (m.Kind is "session" or "system") return Results.BadRequest("Loại tin nhắn này không thu hồi được.");

            var manager = GroupRoles.IsManager(role);
            var own = m.UserId == uid;
            if (!own && !manager) return Results.Json("Bạn không có quyền thu hồi tin nhắn này.", statusCode: 403);
            if (own && !manager && m.CreatedAt < DateTime.Now.AddHours(-24))
                return Results.BadRequest("Chỉ thu hồi được tin nhắn trong vòng 24 giờ.");

            DeleteUpload(env, m.ImageUrl);
            DeleteUpload(env, m.MediaUrl);
            m.RecalledAt = DateTime.Now;
            m.Text = "";
            m.ImageUrl = null;
            m.MediaUrl = null;
            m.DurationSec = 0;
            m.Latitude = null;
            m.Longitude = null;
            m.IsPinned = false;
            await db.SaveChangesAsync();

            await hub.Clients.Group(ChatHub.Group(id)).SendAsync("MessageChanged", id);
            return Results.Ok();
        });

        // ----- Xóa với tôi -----
        g.MapPost("/{id:guid}/chat/{messageId:int}/hide", async (Guid id, int messageId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (role is null) return Results.Json(Forbidden, statusCode: 403);

            if (!await db.MatchMessages.AnyAsync(x => x.Id == messageId && x.MatchId == id)) return Results.NotFound();
            if (!await db.MessageHides.AnyAsync(h => h.UserId == uid && h.MessageId == messageId))
            {
                db.MessageHides.Add(new MessageHide { UserId = uid, GroupId = id, MessageId = messageId });
                try { await db.SaveChangesAsync(); } catch (DbUpdateException) { }
            }
            return Results.Ok();
        });

        // ----- Đánh dấu và bỏ đánh dấu quan trọng -----
        g.MapPost("/{id:guid}/chat/{messageId:int}/star", async (Guid id, int messageId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (role is null) return Results.Json(Forbidden, statusCode: 403);

            if (!await db.MatchMessages.AnyAsync(x => x.Id == messageId && x.MatchId == id && x.RecalledAt == null))
                return Results.NotFound();
            if (!await db.MessageStars.AnyAsync(s => s.UserId == uid && s.MessageId == messageId))
            {
                db.MessageStars.Add(new MessageStar { UserId = uid, GroupId = id, MessageId = messageId });
                try { await db.SaveChangesAsync(); } catch (DbUpdateException) { }
            }
            return Results.Ok();
        });

        g.MapDelete("/{id:guid}/chat/{messageId:int}/star", async (Guid id, int messageId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            await db.MessageStars.Where(s => s.UserId == uid && s.MessageId == messageId && s.GroupId == id).ExecuteDeleteAsync();
            return Results.Ok();
        });

        // ----- Ghim và bỏ ghim (trưởng nhóm, phó nhóm) -----
        g.MapPost("/{id:guid}/chat/{messageId:int}/pin", async (Guid id, int messageId, ClaimsPrincipal me,
                                                                 AppDbContext db, IHubContext<ChatHub> hub) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (!GroupRoles.IsManager(role)) return Results.Json("Chỉ trưởng nhóm và phó nhóm mới ghim được tin nhắn.", statusCode: 403);

            var m = await db.MatchMessages.FirstOrDefaultAsync(x => x.Id == messageId && x.MatchId == id && x.RecalledAt == null);
            if (m is null) return Results.NotFound();

            m.IsPinned = true;
            m.PinnedAt = DateTime.Now;
            await db.SaveChangesAsync();
            await GroupChat.TrimPinsAsync(db, id);

            await hub.Clients.Group(ChatHub.Group(id)).SendAsync("MessageChanged", id);
            return Results.Ok();
        });

        g.MapDelete("/{id:guid}/chat/{messageId:int}/pin", async (Guid id, int messageId, ClaimsPrincipal me,
                                                                   AppDbContext db, IHubContext<ChatHub> hub) =>
        {
            var uid = UserIdOf(me);
            var (grp, role) = await AccessAsync(db, id, uid);
            if (grp is null) return Results.Json(NoGroup, statusCode: 404);
            if (!GroupRoles.IsManager(role)) return Results.Json("Chỉ trưởng nhóm và phó nhóm mới bỏ ghim được.", statusCode: 403);

            await db.MatchMessages.Where(x => x.Id == messageId && x.MatchId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsPinned, false));

            await hub.Clients.Group(ChatHub.Group(id)).SendAsync("MessageChanged", id);
            return Results.Ok();
        });
    }

    // Lưu tin, báo cho các thành viên khác và phòng chat đang mở
    private static async Task<IResult> PostAsync(AppDbContext db, IHubContext<ChatHub> hub,
                                                 PlayGroup grp, Guid uid, MatchMessage msg, string preview)
    {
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

        foreach (var r in recipients)
            Notify.Add(db, r, "chat", $"Tin nhắn mới - nhóm {grp.Name}", $"{senderName}: {preview}", route);

        await db.SaveChangesAsync();

        // Báo cho những người đang mở phòng chat (chỉ tín hiệu, nội dung họ tự lấy lại)
        await hub.Clients.Group(ChatHub.Group(grp.Id)).SendAsync("NewMessage", grp.Id);

        return Results.Ok(ToDto(msg, new Dictionary<Guid, string> { [uid] = senderName }, uid, false, new HashSet<int>()));
    }

    // Chỉ tính tin do người dùng gửi (không tính thẻ lịch chơi và tin hệ thống)
    private static async Task<bool> TooFastAsync(AppDbContext db, Guid uid)
    {
        var since = DateTime.Now.AddMinutes(-1);
        return await db.MatchMessages.CountAsync(x => x.UserId == uid && x.Kind != "session" && x.Kind != "system"
                                                      && x.CreatedAt > since) >= 20;
    }

    // Trả về nhóm và vai trò của người dùng trong nhóm (null nếu không phải thành viên)
    private static async Task<(PlayGroup? Group, string? Role)> AccessAsync(AppDbContext db, Guid groupId, Guid uid)
    {
        var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == groupId);
        if (grp is null) return (null, null);
        return (grp, await GroupRoles.GetAsync(db, grp, uid));
    }

    private static async Task<Dictionary<Guid, string>> NamesAsync(AppDbContext db, IEnumerable<MatchMessage> messages)
    {
        var ids = messages.Select(x => x.UserId).Distinct().ToList();
        return await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
    }

    private static ChatMessageDto ToDto(MatchMessage m, Dictionary<Guid, string> names, Guid uid, bool manager, HashSet<int> starred)
    {
        var recalled = m.RecalledAt != null;
        var canRecall = !recalled && m.Kind is not ("session" or "system")
                        && ((m.UserId == uid && m.CreatedAt > DateTime.Now.AddHours(-24)) || manager);

        return new ChatMessageDto(m.Id, m.UserId, names.GetValueOrDefault(m.UserId, "Người dùng"), m.Kind, m.SessionId,
            recalled ? "" : m.Text, recalled ? null : m.ImageUrl, recalled ? null : m.MediaUrl,
            recalled ? 0 : m.DurationSec, recalled ? null : m.Latitude, recalled ? null : m.Longitude,
            m.CreatedAt, m.UserId == uid, recalled, m.IsPinned, starred.Contains(m.Id), canRecall);
    }

    // Đọc nội dung gửi lên, trả về null nếu vượt giới hạn
    private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, int maxBytes)
    {
        if (request.ContentLength > maxBytes) return null;

        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(buffer)) > 0)
        {
            ms.Write(buffer, 0, read);
            if (ms.Length > maxBytes) return null;
        }
        return ms.ToArray();
    }

    private static async Task<string> SaveAsync(IWebHostEnvironment env, byte[] data, string folder, string ext)
    {
        var dir = Path.Combine(env.ContentRootPath, "uploads", folder);
        Directory.CreateDirectory(dir);
        var fileName = $"{folder}-{Guid.NewGuid():N}{ext}";
        await File.WriteAllBytesAsync(Path.Combine(dir, fileName), data);
        return $"/uploads/{folder}/{fileName}";
    }

    private static void DeleteUpload(IWebHostEnvironment env, string? url)
    {
        if (string.IsNullOrEmpty(url)) return;
        var path = Path.Combine(env.ContentRootPath, "uploads", "chat", Path.GetFileName(url));
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    private static string? ImageExtension(byte[] d)
    {
        if (d.Length > 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF) return ".jpg";
        if (d.Length > 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47) return ".png";
        if (d.Length > 12 && d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F'
                          && d[8] == 'W' && d[9] == 'E' && d[10] == 'B' && d[11] == 'P') return ".webp";
        return null;
    }

    // MP4 và MOV đều có chữ "ftyp" ở byte 4 đến 7
    private static bool IsMp4Container(byte[] d) =>
        d.Length > 12 && d[4] == 'f' && d[5] == 't' && d[6] == 'y' && d[7] == 'p';

    private static string? VideoExtension(byte[] d)
    {
        if (IsMp4Container(d)) return d[8] == 'q' && d[9] == 't' ? ".mov" : ".mp4";
        if (d.Length > 4 && d[0] == 0x1A && d[1] == 0x45 && d[2] == 0xDF && d[3] == 0xA3) return ".webm";
        return null;
    }

    private static Guid UserIdOf(ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
}