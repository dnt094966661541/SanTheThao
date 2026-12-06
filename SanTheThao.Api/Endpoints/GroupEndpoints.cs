using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Endpoints;

public static class GroupEndpoints
{
    private const int MaxOwned = 5;
    private const int MaxJoined = 20;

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
                return Results.BadRequest($"Mỗi người làm chủ nhóm tối đa {MaxOwned} nhóm.");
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
                return Results.BadRequest("Bạn đã gửi yêu cầu, hãy chờ chủ nhóm duyệt.");

            var msg = (req.Message ?? "").Trim();
            db.GroupJoinRequests.Add(new GroupJoinRequest { GroupId = id, UserId = uid, Message = msg[..Math.Min(msg.Length, 200)] });

            var who = me.FindFirst("name")?.Value ?? "Một người chơi";
            Notify.Add(db, grp.OwnerId, "group", "Có người xin vào nhóm", $"{who} xin vào nhóm {grp.Name}.", $"GroupDetail?id={id}");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        g.MapPost("/{id:guid}/requests/{requestId:int}/approve", async (Guid id, int requestId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == uid);
            if (grp is null) return Results.NotFound();

            var r = await db.GroupJoinRequests.FirstOrDefaultAsync(x => x.Id == requestId && x.GroupId == id);
            if (r is null) return Results.NotFound();
            if (r.Status != "Chờ duyệt") return Results.BadRequest("Yêu cầu này đã được xử lý.");

            var error = await CanJoinAsync(db, grp, r.UserId);
            if (error != null && !error.Contains("đã ở trong")) return Results.BadRequest(error);

            r.Status = "Được nhận";
            if (error == null) db.GroupMembers.Add(new GroupMember { GroupId = id, UserId = r.UserId });
            Notify.Add(db, r.UserId, "group", "Bạn được nhận vào nhóm", $"Chủ nhóm đã nhận bạn vào nhóm {grp.Name}.", $"GroupDetail?id={id}");

            await db.SaveChangesAsync();
            return Results.Ok();
        });

        g.MapPost("/{id:guid}/requests/{requestId:int}/reject", async (Guid id, int requestId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == uid);
            if (grp is null) return Results.NotFound();

            var r = await db.GroupJoinRequests.FirstOrDefaultAsync(x => x.Id == requestId && x.GroupId == id);
            if (r is null) return Results.NotFound();
            if (r.Status != "Chờ duyệt") return Results.BadRequest("Yêu cầu này đã được xử lý.");

            r.Status = "Từ chối";
            Notify.Add(db, r.UserId, "group", "Yêu cầu vào nhóm chưa được nhận", $"Chủ nhóm {grp.Name} chưa nhận yêu cầu của bạn.");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        g.MapPost("/{id:guid}/leave", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (grp is null) return Results.NotFound();
            if (grp.OwnerId == uid) return Results.BadRequest("Chủ nhóm không rời nhóm được. Bạn có thể xóa nhóm.");

            var hasPaid = await db.SessionMembers.AnyAsync(m => m.UserId == uid && m.Status == "Đã đóng"
                && db.GroupSessions.Any(s => s.Id == m.SessionId && s.GroupId == id && s.Status == "Mở"));
            if (hasPaid) return Results.BadRequest("Bạn đã đóng tiền cho một lịch chơi đang mở, hãy liên hệ chủ nhóm trước khi rời.");

            await db.GroupMembers.Where(m => m.GroupId == id && m.UserId == uid).ExecuteDeleteAsync();
            return Results.Ok();
        });

        g.MapDelete("/{id:guid}/members/{userId:guid}", async (Guid id, Guid userId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == uid);
            if (grp is null) return Results.NotFound();
            if (userId == uid) return Results.BadRequest("Bạn là chủ nhóm nên không tự xóa mình được.");

            var removed = await db.GroupMembers.Where(m => m.GroupId == id && m.UserId == userId).ExecuteDeleteAsync();
            if (removed > 0)
            {
                Notify.Add(db, userId, "group", "Bạn đã bị xóa khỏi nhóm", $"Chủ nhóm đã xóa bạn khỏi nhóm {grp.Name}.");
                await db.SaveChangesAsync();
            }
            return Results.Ok();
        });

        g.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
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

            await db.MatchMessages.Where(m => m.MatchId == id).ExecuteDeleteAsync();
            await db.GroupJoinRequests.Where(r => r.GroupId == id).ExecuteDeleteAsync();
            await db.GroupMembers.Where(m => m.GroupId == id).ExecuteDeleteAsync();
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
            var isMember = mine.Any(m => m.UserId == uid);
            var isOwner = x.OwnerId == uid;

            var memberList = detail && isMember
                ? mine.OrderBy(m => m.JoinedAt)
                    .Select(m => new GroupMemberDto(m.UserId, names.GetValueOrDefault(m.UserId, "Người dùng"), m.UserId == x.OwnerId)).ToList()
                : new List<GroupMemberDto>();

            var requestList = detail && isOwner
                ? pending.Where(r => r.GroupId == x.Id).OrderBy(r => r.CreatedAt)
                    .Select(r => new GroupRequestDto(r.Id, r.UserId, names.GetValueOrDefault(r.UserId, "Người dùng"), r.Message, r.CreatedAt)).ToList()
                : new List<GroupRequestDto>();

            var myRequest = !isMember && pending.Any(r => r.GroupId == x.Id && r.UserId == uid) ? "Chờ duyệt" : null;

            return new GroupDto(x.Id, x.Name, x.Sport, info?.Icon ?? "🏟️", x.Description, x.IsPublic,
                mine.Count, info?.GroupLimit ?? 12, info?.MinPlayers ?? 2, info?.MaxPlayers ?? 10,
                isMember, isOwner, names.GetValueOrDefault(x.OwnerId, ""), myRequest,
                isMember ? x.Code : null, memberList, requestList);
        }).ToList();
    }

    private static string RandomCode(int length)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return new string(Enumerable.Range(0, length).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)]).ToArray());
    }

    private static Guid UserIdOf(ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
}