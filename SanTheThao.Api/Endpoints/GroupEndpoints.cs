using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;
using SanTheThao.Api.Services;

namespace SanTheThao.Api.Endpoints;

public static class GroupEndpoints
{
    private const int MaxOwned = 5;
    private const int MaxJoined = 20;
    private const int MaxDeputies = 3;
    private const int MaxAvatarBytes = 8 * 1024 * 1024;

    public static void MapGroupEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/groups").RequireAuthorization();

        g.MapGet("/sports", () => Results.Ok(GroupSports.All));

        g.MapGet("/mine", async (ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var ids = await db.GroupMembers.Where(m => m.UserId == uid).Select(m => m.GroupId).ToListAsync();
            var groups = await db.PlayGroups.AsNoTracking().Where(x => ids.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
            return Results.Ok(await ToDtosAsync(db, groups, uid, false));
        });

        // Nhóm công khai mà bạn chưa vào
        g.MapGet("/discover", async (string? sport, string? q, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var mine = db.GroupMembers.Where(m => m.UserId == uid).Select(m => m.GroupId);
            var query = db.PlayGroups.AsNoTracking().Where(x => x.IsPublic && !mine.Contains(x.Id));
            if (!string.IsNullOrWhiteSpace(sport) && sport != "Tất cả") query = query.Where(x => x.Sport == sport);
            var text = (q ?? "").Trim();
            if (text != "") query = query.Where(x => x.Name.Contains(text));

            var groups = await query.OrderByDescending(x => x.CreatedAt).Take(30).ToListAsync();
            return Results.Ok(await ToDtosAsync(db, groups, uid, false));
        });

        g.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();

            // Nhóm riêng tư chỉ thành viên mới xem được
            var isMember = await db.GroupMembers.AnyAsync(m => m.GroupId == id && m.UserId == uid);
            if (!grp.IsPublic && !isMember) return Results.NotFound();

            return Results.Ok((await ToDtosAsync(db, new List<PlayGroup> { grp }, uid, true))[0]);
        });

        g.MapPost("/", async (CreateGroupRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var name = (req.Name ?? "").Trim();
            if (name.Length < 3 || name.Length > 40) return Results.BadRequest("Tên nhóm từ 3 đến 40 ký tự.");
            if (GroupSports.Find(req.Sport) is null) return Results.BadRequest("Môn thể thao không hợp lệ.");
            if (await db.PlayGroups.CountAsync(x => x.OwnerId == uid) >= MaxOwned)
                return Results.BadRequest($"Mỗi người làm trưởng nhóm tối đa {MaxOwned} nhóm.");
            if (await db.GroupMembers.CountAsync(m => m.UserId == uid) >= MaxJoined)
                return Results.BadRequest($"Bạn đã ở trong {MaxJoined} nhóm, hãy rời bớt nhóm trước.");

            string code;
            do { code = RandomCode(6); } while (await db.PlayGroups.AnyAsync(x => x.Code == code));

            var desc = (req.Description ?? "").Trim();
            var grp = new PlayGroup
            {
                Name = name,
                Sport = req.Sport,
                OwnerId = uid,
                Code = code,
                IsPublic = req.IsPublic,
                Description = desc[..Math.Min(desc.Length, 200)]
            };
            db.PlayGroups.Add(grp);
            db.GroupMembers.Add(new GroupMember { GroupId = grp.Id, UserId = uid });
            await db.SaveChangesAsync();

            return Results.Ok((await ToDtosAsync(db, new List<PlayGroup> { grp }, uid, true))[0]);
        });

        g.MapPost("/join-code", async (JoinByCodeRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var code = (req.Code ?? "").Trim().ToUpperInvariant();
            var grp = await db.PlayGroups.FirstOrDefaultAsync(x => x.Code == code);
            if (grp is null) return Results.NotFound("Không tìm thấy nhóm với mã này.");

            var error = await CanJoinAsync(db, grp, uid);
            if (error != null) return Results.BadRequest(error);

            db.GroupMembers.Add(new GroupMember { GroupId = grp.Id, UserId = uid });
            var who = me.FindFirst("name")?.Value ?? "Một người chơi";
            Notify.Add(db, grp.OwnerId, "group", "Có thành viên mới", $"{who} vừa vào nhóm {grp.Name}.", $"GroupDetail?id={grp.Id}");

            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { return Results.BadRequest("Bạn đã ở trong nhóm này rồi."); }

            return Results.Ok((await ToDtosAsync(db, new List<PlayGroup> { grp }, uid, true))[0]);
        });

        g.MapPost("/{id:guid}/request", async (Guid id, JoinRequestBody req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null || !grp.IsPublic) return Results.NotFound();

            var error = await CanJoinAsync(db, grp, uid);
            if (error != null) return Results.BadRequest(error);
            if (await db.GroupJoinRequests.AnyAsync(r => r.GroupId == id && r.UserId == uid && r.Status == "Chờ duyệt"))
                return Results.BadRequest("Bạn đã gửi yêu cầu, hãy chờ trưởng nhóm duyệt.");

            var msg = (req.Message ?? "").Trim();
            db.GroupJoinRequests.Add(new GroupJoinRequest { GroupId = id, UserId = uid, Message = msg[..Math.Min(msg.Length, 200)] });

            var who = me.FindFirst("name")?.Value ?? "Một người chơi";
            Notify.Add(db, grp.OwnerId, "group", "Có người xin vào nhóm", $"{who} xin vào nhóm {grp.Name}.", $"GroupDetail?id={id}");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        // Duyệt hoặc từ chối: trưởng nhóm và phó nhóm
        g.MapPost("/{id:guid}/requests/{requestId:int}/approve", async (Guid id, int requestId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();
            if (!GroupRoles.IsManager(await GroupRoles.GetAsync(db, grp, uid))) return Results.StatusCode(403);

            var r = await db.GroupJoinRequests.FirstOrDefaultAsync(x => x.Id == requestId && x.GroupId == id);
            if (r is null) return Results.NotFound();
            if (r.Status != "Chờ duyệt") return Results.BadRequest("Yêu cầu này đã được xử lý.");

            var error = await CanJoinAsync(db, grp, r.UserId);
            if (error != null && !error.Contains("đã ở trong")) return Results.BadRequest(error);

            r.Status = "Được nhận";
            if (error == null) db.GroupMembers.Add(new GroupMember { GroupId = id, UserId = r.UserId });
            Notify.Add(db, r.UserId, "group", "Bạn được nhận vào nhóm", $"Bạn đã được nhận vào nhóm {grp.Name}.", $"GroupDetail?id={id}");

            await db.SaveChangesAsync();
            return Results.Ok();
        });

        g.MapPost("/{id:guid}/requests/{requestId:int}/reject", async (Guid id, int requestId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();
            if (!GroupRoles.IsManager(await GroupRoles.GetAsync(db, grp, uid))) return Results.StatusCode(403);

            var r = await db.GroupJoinRequests.FirstOrDefaultAsync(x => x.Id == requestId && x.GroupId == id);
            if (r is null) return Results.NotFound();
            if (r.Status != "Chờ duyệt") return Results.BadRequest("Yêu cầu này đã được xử lý.");

            r.Status = "Từ chối";
            Notify.Add(db, r.UserId, "group", "Yêu cầu vào nhóm chưa được nhận", $"Nhóm {grp.Name} chưa nhận yêu cầu của bạn.");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        g.MapPost("/{id:guid}/leave", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();
            if (grp.OwnerId == uid) return Results.BadRequest("Trưởng nhóm không rời nhóm được. Bạn có thể xóa nhóm.");

            var hasPaid = await db.SessionMembers.AnyAsync(m => m.UserId == uid && m.Status == "Đã đóng"
                && db.GroupSessions.Any(s => s.Id == m.SessionId && s.GroupId == id && s.Status == "Mở"));
            if (hasPaid) return Results.BadRequest("Bạn đã đóng tiền cho một lịch chơi đang mở. Hãy rút lui khỏi lịch đó trước khi rời nhóm.");

            await db.GroupMembers.Where(m => m.GroupId == id && m.UserId == uid).ExecuteDeleteAsync();
            return Results.Ok();
        });

        // Xóa thành viên: trưởng nhóm xóa được mọi thành viên, phó nhóm chỉ xóa được thành viên thường
        g.MapDelete("/{id:guid}/members/{userId:guid}", async (Guid id, Guid userId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();

            var role = await GroupRoles.GetAsync(db, grp, uid);
            if (!GroupRoles.IsManager(role)) return Results.StatusCode(403);
            if (userId == uid) return Results.BadRequest("Bạn không tự xóa mình được. Hãy dùng Rời nhóm.");
            if (userId == grp.OwnerId) return Results.BadRequest("Không xóa được trưởng nhóm.");

            var target = await db.GroupMembers.FirstOrDefaultAsync(m => m.GroupId == id && m.UserId == userId);
            if (target is null) return Results.NotFound();
            if (role == "Deputy" && target.Role == "Deputy") return Results.BadRequest("Phó nhóm không xóa được phó nhóm khác.");

            db.GroupMembers.Remove(target);
            Notify.Add(db, userId, "group", "Bạn đã bị xóa khỏi nhóm", $"Bạn đã bị xóa khỏi nhóm {grp.Name}.");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        // Chọn hoặc bỏ phó nhóm: chỉ trưởng nhóm
        g.MapPost("/{id:guid}/members/{userId:guid}/role", async (Guid id, Guid userId, SetGroupRoleRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();
            if (grp.OwnerId != uid) return Results.Json("Chỉ trưởng nhóm mới phân quyền được.", statusCode: 403);
            if (userId == grp.OwnerId) return Results.BadRequest("Trưởng nhóm không đổi vai trò được.");

            var target = await db.GroupMembers.FirstOrDefaultAsync(m => m.GroupId == id && m.UserId == userId);
            if (target is null) return Results.NotFound();

            var newRole = req.Role == "Deputy" ? "Deputy" : "Member";
            if (newRole == target.Role) return Results.Ok();
            if (newRole == "Deputy" && await db.GroupMembers.CountAsync(m => m.GroupId == id && m.Role == "Deputy") >= MaxDeputies)
                return Results.BadRequest($"Mỗi nhóm có tối đa {MaxDeputies} phó nhóm.");

            target.Role = newRole;
            var name = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.FullName).FirstOrDefaultAsync() ?? "Thành viên";
            Notify.Add(db, userId, "group", newRole == "Deputy" ? "Bạn là phó nhóm" : "Bạn không còn là phó nhóm",
                $"Trưởng nhóm {grp.Name} đã {(newRole == "Deputy" ? "chọn bạn làm phó nhóm" : "bỏ quyền phó nhóm của bạn")}.", $"GroupDetail?id={id}");
            await db.SaveChangesAsync();

            await GroupChat.PostSystemAsync(db, id, uid, newRole == "Deputy"
                ? $"🛡️ {name} đã được chọn làm phó nhóm."
                : $"{name} không còn là phó nhóm.");
            return Results.Ok();
        });

        // Đổi tên nhóm: trưởng nhóm và phó nhóm
        g.MapPost("/{id:guid}/rename", async (Guid id, RenameGroupRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();
            if (!GroupRoles.IsManager(await GroupRoles.GetAsync(db, grp, uid)))
                return Results.Json("Chỉ trưởng nhóm và phó nhóm mới đổi tên nhóm được.", statusCode: 403);

            var name = (req.Name ?? "").Trim();
            if (name.Length < 3 || name.Length > 40) return Results.BadRequest("Tên nhóm từ 3 đến 40 ký tự.");
            if (name == grp.Name) return Results.Ok();

            var old = grp.Name;
            grp.Name = name;
            await db.SaveChangesAsync();

            var who = me.FindFirst("name")?.Value ?? "Quản lý nhóm";
            await GroupChat.PostSystemAsync(db, id, uid, $"✏️ {who} đã đổi tên nhóm từ \"{old}\" thành \"{name}\".");
            return Results.Ok();
        });

        // Đổi ảnh nhóm: gửi thẳng nội dung ảnh
        g.MapPost("/{id:guid}/avatar", async (Guid id, HttpRequest request, ClaimsPrincipal me, AppDbContext db, IWebHostEnvironment env) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();
            if (!GroupRoles.IsManager(await GroupRoles.GetAsync(db, grp, uid)))
                return Results.Json("Chỉ trưởng nhóm và phó nhóm mới đổi ảnh nhóm được.", statusCode: 403);

            if (request.ContentLength > MaxAvatarBytes) return Results.BadRequest("Ảnh quá lớn, tối đa 8 MB.");

            using var ms = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await request.Body.ReadAsync(buffer)) > 0)
            {
                ms.Write(buffer, 0, read);
                if (ms.Length > MaxAvatarBytes) return Results.BadRequest("Ảnh quá lớn, tối đa 8 MB.");
            }
            var data = ms.ToArray();

            var ext = ImageExtension(data);
            if (ext is null) return Results.BadRequest("Chỉ nhận ảnh JPG, PNG hoặc WebP.");

            var dir = Path.Combine(env.ContentRootPath, "uploads", "groups");
            Directory.CreateDirectory(dir);
            var fileName = $"group-{id:N}-{Guid.NewGuid():N}{ext}";
            await File.WriteAllBytesAsync(Path.Combine(dir, fileName), data);

            DeleteAvatar(env, grp.AvatarUrl);
            grp.AvatarUrl = "/uploads/groups/" + fileName;
            await db.SaveChangesAsync();

            var who = me.FindFirst("name")?.Value ?? "Quản lý nhóm";
            await GroupChat.PostSystemAsync(db, id, uid, $"🖼️ {who} đã đổi ảnh nhóm.");
            return Results.Ok(new { AvatarUrl = grp.AvatarUrl });
        });

        g.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal me, AppDbContext db, IWebHostEnvironment env) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == uid);
            if (grp is null) return Results.NotFound();

            if (await db.GroupSessions.AnyAsync(x => x.GroupId == id
                    && (x.Status == "Mở" || (x.Status == "Đã đặt" && x.Date >= DateTime.Today))))
                return Results.BadRequest("Nhóm còn lịch chơi chưa kết thúc, bạn hãy hủy các lịch đó trước.");
            if (await db.TournamentEntries.AnyAsync(e => e.GroupId == id
                    && db.Tournaments.Any(t => t.Id == e.TournamentId && (t.Status == "Đăng ký" || t.Status == "Đang diễn ra"))))
                return Results.BadRequest("Nhóm đang tham gia một giải đấu chưa kết thúc.");

            await db.MessageHides.Where(h => h.GroupId == id).ExecuteDeleteAsync();
            await db.MessageStars.Where(s => s.GroupId == id).ExecuteDeleteAsync();
            await db.MatchMessages.Where(m => m.MatchId == id).ExecuteDeleteAsync();
            await db.GroupJoinRequests.Where(r => r.GroupId == id).ExecuteDeleteAsync();
            await db.GroupMembers.Where(m => m.GroupId == id).ExecuteDeleteAsync();
            DeleteAvatar(env, grp.AvatarUrl);
            db.PlayGroups.Remove(grp);
            await db.SaveChangesAsync();
            return Results.Ok();
        });
    }

    // Trả về null nếu vào nhóm được, ngược lại là lý do
    private static async Task<string?> CanJoinAsync(AppDbContext db, PlayGroup grp, Guid uid)
    {
        if (await db.GroupMembers.AnyAsync(m => m.GroupId == grp.Id && m.UserId == uid))
            return "Bạn đã ở trong nhóm này rồi.";

        var limit = GroupSports.Find(grp.Sport)?.GroupLimit ?? 12;
        if (await db.GroupMembers.CountAsync(m => m.GroupId == grp.Id) >= limit)
            return $"Nhóm đã đủ thành viên (tối đa {limit} người).";

        if (await db.GroupMembers.CountAsync(m => m.UserId == uid) >= MaxJoined)
            return $"Bạn đã ở trong {MaxJoined} nhóm, hãy rời bớt nhóm trước.";

        return null;
    }

    private static async Task<List<GroupDto>> ToDtosAsync(AppDbContext db, List<PlayGroup> groups, Guid uid, bool detail)
    {
        var ids = groups.Select(x => x.Id).ToList();
        var members = await db.GroupMembers.AsNoTracking().Where(m => ids.Contains(m.GroupId)).ToListAsync();
        var pending = await db.GroupJoinRequests.AsNoTracking()
            .Where(r => ids.Contains(r.GroupId) && r.Status == "Chờ duyệt").ToListAsync();

        var userIds = members.Select(m => m.UserId).Concat(groups.Select(x => x.OwnerId))
            .Concat(pending.Select(r => r.UserId)).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);

        return groups.Select(x =>
        {
            var info = GroupSports.Find(x.Sport);
            var mine = members.Where(m => m.GroupId == x.Id).ToList();
            var me = mine.FirstOrDefault(m => m.UserId == uid);
            var isMember = me != null;
            var isOwner = x.OwnerId == uid;
            var myRole = !isMember ? "" : isOwner ? "Owner" : me!.Role == "Deputy" ? "Deputy" : "Member";
            var manager = myRole is "Owner" or "Deputy";

            string RoleOf(GroupMember m) => m.UserId == x.OwnerId ? "Owner" : m.Role == "Deputy" ? "Deputy" : "Member";

            var memberList = detail && isMember
                ? mine.OrderBy(m => RoleOf(m) == "Owner" ? 0 : RoleOf(m) == "Deputy" ? 1 : 2).ThenBy(m => m.JoinedAt)
                    .Select(m => new GroupMemberDto(m.UserId, names.GetValueOrDefault(m.UserId, "Người dùng"), m.UserId == x.OwnerId, RoleOf(m))).ToList()
                : new List<GroupMemberDto>();

            var requestList = detail && manager
                ? pending.Where(r => r.GroupId == x.Id).OrderBy(r => r.CreatedAt)
                    .Select(r => new GroupRequestDto(r.Id, r.UserId, names.GetValueOrDefault(r.UserId, "Người dùng"), r.Message, r.CreatedAt)).ToList()
                : new List<GroupRequestDto>();

            var myRequest = !isMember && pending.Any(r => r.GroupId == x.Id && r.UserId == uid) ? "Chờ duyệt" : null;

            return new GroupDto(x.Id, x.Name, x.Sport, info?.Icon ?? "🏟️", x.Description, x.IsPublic,
                mine.Count, info?.GroupLimit ?? 12, info?.MinPlayers ?? 2, info?.MaxPlayers ?? 10,
                isMember, isOwner, names.GetValueOrDefault(x.OwnerId, ""), myRequest,
                isMember ? x.Code : null, memberList, requestList, x.AvatarUrl, myRole);
        }).ToList();
    }

    private static void DeleteAvatar(IWebHostEnvironment env, string? url)
    {
        if (string.IsNullOrEmpty(url)) return;
        var path = Path.Combine(env.ContentRootPath, "uploads", "groups", Path.GetFileName(url));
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

    private static string RandomCode(int length)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return new string(Enumerable.Range(0, length).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)]).ToArray());
    }

    private static Guid UserIdOf(ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
}