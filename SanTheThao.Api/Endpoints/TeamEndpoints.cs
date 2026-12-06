using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Endpoints;

public static class TeamEndpoints
{
    private static readonly string[] Sports = { "Bóng đá", "Cầu lông", "Pickleball", "Tennis", "Bóng rổ" };
    private const int MaxMembers = 30;

    public static void MapTeamEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/teams").RequireAuthorization();

        g.MapGet("/mine", async (ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var ids = await db.TeamMembers.Where(m => m.UserId == uid).Select(m => m.TeamId).ToListAsync();
            var teams = await db.Teams.AsNoTracking().Where(t => ids.Contains(t.Id)).OrderBy(t => t.Name).ToListAsync();
            return Results.Ok(await ToDtosAsync(db, teams, uid, false));
        });

        // Tìm đội khác (không gồm các đội bạn đang ở) để thách đấu
        g.MapGet("/search", async (string? sport, string? q, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var mine = db.TeamMembers.Where(m => m.UserId == uid).Select(m => m.TeamId);
            var query = db.Teams.AsNoTracking().Where(t => !mine.Contains(t.Id));
            if (!string.IsNullOrWhiteSpace(sport)) query = query.Where(t => t.Sport == sport);
            var text = (q ?? "").Trim();
            if (text != "") query = query.Where(t => t.Name.Contains(text));

            var teams = await query.OrderBy(t => t.Name).Take(20).ToListAsync();
            return Results.Ok(await ToDtosAsync(db, teams, uid, false));
        });

        g.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var t = await db.Teams.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            return Results.Ok((await ToDtosAsync(db, new List<Team> { t }, uid, true))[0]);
        });

        g.MapPost("/", async (CreateTeamRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var name = (req.Name ?? "").Trim();
            if (name.Length < 3 || name.Length > 30) return Results.BadRequest("Tên đội từ 3 đến 30 ký tự.");
            if (!Sports.Contains(req.Sport)) return Results.BadRequest("Môn thể thao không hợp lệ.");
            if (await db.Teams.CountAsync(t => t.CaptainId == uid) >= 5)
                return Results.BadRequest("Mỗi người làm đội trưởng tối đa 5 đội.");
            if (await db.Teams.AnyAsync(t => t.Name == name))
                return Results.Conflict("Tên đội đã có người dùng, bạn hãy chọn tên khác.");

            string code;
            do { code = RandomCode(6); } while (await db.Teams.AnyAsync(t => t.Code == code));

            var team = new Team { Name = name, Sport = req.Sport, CaptainId = uid, Code = code };
            db.Teams.Add(team);
            db.TeamMembers.Add(new TeamMember { TeamId = team.Id, UserId = uid });
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { return Results.Conflict("Tên đội đã có người dùng, bạn hãy chọn tên khác."); }

            return Results.Ok((await ToDtosAsync(db, new List<Team> { team }, uid, true))[0]);
        });

        g.MapPost("/join", async (JoinTeamRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var code = (req.Code ?? "").Trim().ToUpperInvariant();
            var t = await db.Teams.FirstOrDefaultAsync(x => x.Code == code);
            if (t is null) return Results.NotFound("Không tìm thấy đội với mã này.");

            if (await db.TeamMembers.AnyAsync(m => m.TeamId == t.Id && m.UserId == uid))
                return Results.BadRequest("Bạn đã ở trong đội này rồi.");
            if (await db.TeamMembers.CountAsync(m => m.TeamId == t.Id) >= MaxMembers)
                return Results.BadRequest("Đội đã đủ thành viên.");

            db.TeamMembers.Add(new TeamMember { TeamId = t.Id, UserId = uid });

            var who = me.FindFirst("name")?.Value ?? "Một người chơi";
            Notify.Add(db, t.CaptainId, "team", "Có thành viên mới", $"{who} vừa vào đội {t.Name}.", $"TeamDetail?id={t.Id}");

            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { return Results.BadRequest("Bạn đã ở trong đội này rồi."); }

            return Results.Ok((await ToDtosAsync(db, new List<Team> { t }, uid, true))[0]);
        });

        g.MapPost("/{id:guid}/leave", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var t = await db.Teams.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            if (t.CaptainId == uid) return Results.BadRequest("Đội trưởng không rời đội được. Bạn có thể xóa đội nếu chưa có trận đấu nào.");

            await db.TeamMembers.Where(m => m.TeamId == id && m.UserId == uid).ExecuteDeleteAsync();
            return Results.Ok();
        });

        g.MapDelete("/{id:guid}/members/{userId:guid}", async (Guid id, Guid userId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var t = await db.Teams.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.CaptainId == uid);
            if (t is null) return Results.NotFound();
            if (userId == uid) return Results.BadRequest("Bạn là đội trưởng nên không tự xóa mình được.");

            var removed = await db.TeamMembers.Where(m => m.TeamId == id && m.UserId == userId).ExecuteDeleteAsync();
            if (removed > 0)
            {
                Notify.Add(db, userId, "team", "Bạn đã bị xóa khỏi đội", $"Đội trưởng đã xóa bạn khỏi đội {t.Name}.");
                await db.SaveChangesAsync();
            }
            return Results.Ok();
        });

        g.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var t = await db.Teams.FirstOrDefaultAsync(x => x.Id == id && x.CaptainId == uid);
            if (t is null) return Results.NotFound();
            if (await db.TeamMatches.AnyAsync(m => m.ChallengerId == id || m.OpponentId == id))
                return Results.BadRequest("Đội đã có trận đấu nên không xóa được.");

            await db.TeamMembers.Where(m => m.TeamId == id).ExecuteDeleteAsync();
            db.Teams.Remove(t);
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        // ----- Bảng xếp hạng theo môn -----
        app.MapGet("/api/leaderboard", async (string? sport, AppDbContext db) =>
        {
            var s = string.IsNullOrWhiteSpace(sport) ? "Cầu lông" : sport;
            var teams = await db.Teams.AsNoTracking().Where(t => t.Sport == s).ToListAsync();
            var ids = teams.Select(t => t.Id).ToList();
            var done = await db.TeamMatches.AsNoTracking()
                .Where(m => m.Status == "Hoàn thành" && ids.Contains(m.ChallengerId)).ToListAsync();

            var rows = teams.Select(t => (Team: t, S: StatsFor(t.Id, done)))
                .Where(x => x.S.P > 0)
                .OrderByDescending(x => x.S.W * 3 + x.S.D)
                .ThenByDescending(x => x.S.GF - x.S.GA)
                .ThenByDescending(x => x.S.GF)
                .ThenBy(x => x.Team.Name)
                .ToList();

            var result = new List<LeaderboardRow>();
            for (var i = 0; i < rows.Count; i++)
            {
                var (t, st) = rows[i];
                result.Add(new LeaderboardRow(i + 1, t.Id, t.Name, t.Sport, st.P, st.W, st.D, st.L, st.GF, st.GA, st.W * 3 + st.D));
            }
            return Results.Ok(result);
        }).RequireAuthorization();

        // ----- Thách đấu -----
        var mg = app.MapGroup("/api/team-matches").RequireAuthorization();

        mg.MapGet("/", async (ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var (member, captain) = await MyTeamsAsync(db, uid);

            var list = await db.TeamMatches.AsNoTracking()
                .Where(m => member.Contains(m.ChallengerId) || member.Contains(m.OpponentId))
                .OrderByDescending(m => m.Date).ThenByDescending(m => m.CreatedAt).Take(100).ToListAsync();

            var teamIds = list.SelectMany(m => new[] { m.ChallengerId, m.OpponentId }).Distinct().ToList();
            var names = await db.Teams.AsNoTracking().Where(t => teamIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Name);

            return Results.Ok(list.Select(m => ToDto(m, names, member, captain)).ToList());
        });

        mg.MapPost("/", async (ChallengeRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var a = await db.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == req.ChallengerTeamId && t.CaptainId == uid);
            if (a is null) return Results.BadRequest("Chỉ đội trưởng mới thách đấu được.");
            var b = await db.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == req.OpponentTeamId);
            if (b is null) return Results.NotFound("Không tìm thấy đội đối thủ.");

            if (a.Id == b.Id) return Results.BadRequest("Bạn không tự thách đấu đội của mình được.");
            if (a.Sport != b.Sport) return Results.BadRequest("Hai đội phải cùng môn thể thao.");

            var date = req.Date.Date;
            if (date > DateTime.Today.AddDays(60)) return Results.BadRequest("Chỉ hẹn trong vòng 60 ngày tới.");
            if (req.StartHour < 6 || req.StartHour > 21) return Results.BadRequest("Giờ thi đấu từ 6h đến 21h.");
            if (date.AddHours(req.StartHour) <= DateTime.Now) return Results.BadRequest("Giờ thi đấu đã qua.");

            if (await db.TeamMatches.AnyAsync(m => m.ChallengerId == a.Id && m.OpponentId == b.Id && m.Date == date
                                                   && (m.Status == "Chờ nhận" || m.Status == "Đã nhận")))
                return Results.BadRequest("Đã có lời thách đấu giữa hai đội trong ngày này.");
            if (await db.TeamMatches.CountAsync(m => m.ChallengerId == a.Id && m.Status == "Chờ nhận") >= 10)
                return Results.BadRequest("Bạn đang có quá nhiều lời thách đấu chờ trả lời.");

            var note = (req.Note ?? "").Trim();
            db.TeamMatches.Add(new TeamMatch
            {
                ChallengerId = a.Id,
                OpponentId = b.Id,
                Sport = a.Sport,
                Date = date,
                StartHour = req.StartHour,
                Note = note[..Math.Min(note.Length, 200)]
            });
            Notify.Add(db, b.CaptainId, "team", "Có đội thách đấu",
                $"Đội {a.Name} thách đấu {b.Name} ngày {date:dd/MM/yyyy} lúc {req.StartHour}h.", "Teams");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        mg.MapPost("/{id:guid}/respond", async (Guid id, RespondRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var (m, teams) = await LoadAsync(db, id);
            if (m is null) return Results.NotFound();
            if (teams[m.OpponentId].CaptainId != uid) return Results.StatusCode(403);
            if (m.Status != "Chờ nhận") return Results.BadRequest("Lời thách đấu này đã được xử lý.");

            var a = teams[m.ChallengerId];
            var b = teams[m.OpponentId];
            if (req.Accept)
            {
                if (m.Date.AddHours(m.StartHour) <= DateTime.Now) return Results.BadRequest("Giờ thi đấu đã qua.");
                m.Status = "Đã nhận";
                await NotifyMembersAsync(db, new List<Guid> { a.Id, b.Id }, uid, "Trận đấu đã chốt",
                    $"{a.Name} gặp {b.Name} ngày {m.Date:dd/MM/yyyy} lúc {m.StartHour}h.", "Teams");
            }
            else
            {
                m.Status = "Từ chối";
                Notify.Add(db, a.CaptainId, "team", "Lời thách đấu bị từ chối", $"Đội {b.Name} đã từ chối lời thách đấu.", "Teams");
            }
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        mg.MapPost("/{id:guid}/cancel", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var (m, teams) = await LoadAsync(db, id);
            if (m is null) return Results.NotFound();

            var a = teams[m.ChallengerId];
            var b = teams[m.OpponentId];
            var isA = a.CaptainId == uid;
            var isB = b.CaptainId == uid;
            if (!isA && !isB) return Results.StatusCode(403);

            var allowed = (m.Status == "Chờ nhận" && isA) || (m.Status == "Đã nhận" && (isA || isB));
            if (!allowed) return Results.BadRequest("Trận này không hủy được.");
            if (m.Date.AddHours(m.StartHour) <= DateTime.Now) return Results.BadRequest("Trận đã đến giờ thi đấu nên không hủy được.");

            m.Status = "Đã hủy";
            var other = isA ? b : a;
            Notify.Add(db, other.CaptainId, "team", "Trận đấu đã bị hủy",
                $"Trận {a.Name} gặp {b.Name} ngày {m.Date:dd/MM/yyyy} đã bị hủy.", "Teams");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        mg.MapPost("/{id:guid}/result", async (Guid id, ResultRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            if (req.MyScore is < 0 or > 99 || req.OpponentScore is < 0 or > 99)
                return Results.BadRequest("Tỉ số từ 0 đến 99.");

            var (m, teams) = await LoadAsync(db, id);
            if (m is null) return Results.NotFound();
            if (m.Status != "Đã nhận") return Results.BadRequest("Trận này chưa thể nhập tỉ số.");
            if (DateTime.Now < m.Date.AddHours(m.StartHour)) return Results.BadRequest("Trận chưa diễn ra.");

            Guid mine;
            if (teams[m.ChallengerId].CaptainId == uid) mine = m.ChallengerId;
            else if (teams[m.OpponentId].CaptainId == uid) mine = m.OpponentId;
            else return Results.StatusCode(403);

            if (mine == m.ChallengerId) { m.ScoreA = req.MyScore; m.ScoreB = req.OpponentScore; }
            else { m.ScoreB = req.MyScore; m.ScoreA = req.OpponentScore; }
            m.ResultByTeamId = mine;
            m.Status = "Chờ xác nhận";

            var a = teams[m.ChallengerId];
            var b = teams[m.OpponentId];
            var other = mine == a.Id ? b : a;
            Notify.Add(db, other.CaptainId, "team", "Cần xác nhận tỉ số",
                $"{a.Name} {m.ScoreA} - {m.ScoreB} {b.Name}. Bạn hãy xác nhận hoặc báo sai.", "Teams");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        mg.MapPost("/{id:guid}/confirm", async (Guid id, RespondRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var (m, teams) = await LoadAsync(db, id);
            if (m is null) return Results.NotFound();
            if (m.Status != "Chờ xác nhận" || m.ResultByTeamId == null) return Results.BadRequest("Trận này không chờ xác nhận.");

            var a = teams[m.ChallengerId];
            var b = teams[m.OpponentId];
            var submitter = teams[m.ResultByTeamId.Value];
            var confirmer = submitter.Id == a.Id ? b : a;
            if (confirmer.CaptainId != uid) return Results.StatusCode(403);

            if (req.Accept)
            {
                m.Status = "Hoàn thành";
                m.CompletedAt = DateTime.Now;
                await NotifyMembersAsync(db, new List<Guid> { a.Id, b.Id }, uid, "Kết quả trận đấu",
                    $"{a.Name} {m.ScoreA} - {m.ScoreB} {b.Name}. Bảng xếp hạng đã được cập nhật.", "Teams");
            }
            else
            {
                m.Status = "Đã nhận";
                m.ScoreA = null;
                m.ScoreB = null;
                m.ResultByTeamId = null;
                Notify.Add(db, submitter.CaptainId, "team", "Tỉ số bị báo sai",
                    $"Đội {confirmer.Name} không đồng ý tỉ số. Hai bên hãy thống nhất rồi nhập lại.", "Teams");
            }
            await db.SaveChangesAsync();
            return Results.Ok();
        });
    }

    private static async Task<(TeamMatch? Match, Dictionary<Guid, Team> Teams)> LoadAsync(AppDbContext db, Guid id)
    {
        var m = await db.TeamMatches.FirstOrDefaultAsync(x => x.Id == id);
        if (m is null) return (null, new());
        var teams = await db.Teams.Where(t => t.Id == m.ChallengerId || t.Id == m.OpponentId).ToDictionaryAsync(t => t.Id);
        return teams.Count == 2 ? (m, teams) : (null, teams);
    }

    private static async Task<(HashSet<Guid> Member, HashSet<Guid> Captain)> MyTeamsAsync(AppDbContext db, Guid uid)
    {
        var member = (await db.TeamMembers.Where(m => m.UserId == uid).Select(m => m.TeamId).ToListAsync()).ToHashSet();
        var captain = (await db.Teams.Where(t => t.CaptainId == uid).Select(t => t.Id).ToListAsync()).ToHashSet();
        return (member, captain);
    }

    private static TeamMatchDto ToDto(TeamMatch m, Dictionary<Guid, string> names, HashSet<Guid> member, HashSet<Guid> captain)
    {
        var capA = captain.Contains(m.ChallengerId);
        var capB = captain.Contains(m.OpponentId);
        var started = DateTime.Now >= m.Date.AddHours(m.StartHour);

        var canRespond = m.Status == "Chờ nhận" && capB;
        var canCancel = !started && ((m.Status == "Chờ nhận" && capA) || (m.Status == "Đã nhận" && (capA || capB)));
        var canSubmit = m.Status == "Đã nhận" && started && (capA || capB);
        var canConfirm = m.Status == "Chờ xác nhận"
                         && ((capA && m.ResultByTeamId != m.ChallengerId) || (capB && m.ResultByTeamId != m.OpponentId));

        return new TeamMatchDto(m.Id, m.ChallengerId, names.GetValueOrDefault(m.ChallengerId, ""),
            m.OpponentId, names.GetValueOrDefault(m.OpponentId, ""), m.Sport, m.Date, m.StartHour, m.Note, m.Status,
            m.ScoreA, m.ScoreB, canRespond, canCancel, canSubmit, canConfirm,
            member.Contains(m.ChallengerId) ? m.ChallengerId : m.OpponentId);
    }

    private static (int P, int W, int D, int L, int GF, int GA) StatsFor(Guid teamId, IEnumerable<TeamMatch> done)
    {
        int p = 0, w = 0, d = 0, l = 0, gf = 0, ga = 0;
        foreach (var m in done)
        {
            var isA = m.ChallengerId == teamId;
            if (!isA && m.OpponentId != teamId) continue;

            var mine = (isA ? m.ScoreA : m.ScoreB) ?? 0;
            var theirs = (isA ? m.ScoreB : m.ScoreA) ?? 0;
            p++; gf += mine; ga += theirs;
            if (mine > theirs) w++; else if (mine == theirs) d++; else l++;
        }
        return (p, w, d, l, gf, ga);
    }

    private static async Task<List<TeamDto>> ToDtosAsync(AppDbContext db, List<Team> teams, Guid uid, bool withMembers)
    {
        var ids = teams.Select(t => t.Id).ToList();
        var members = await db.TeamMembers.AsNoTracking().Where(m => ids.Contains(m.TeamId)).ToListAsync();
        var userIds = members.Select(m => m.UserId).Concat(teams.Select(t => t.CaptainId)).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
        var done = await db.TeamMatches.AsNoTracking()
            .Where(m => m.Status == "Hoàn thành" && (ids.Contains(m.ChallengerId) || ids.Contains(m.OpponentId))).ToListAsync();

        return teams.Select(t =>
        {
            var mine = members.Where(m => m.TeamId == t.Id).ToList();
            var isMember = mine.Any(m => m.UserId == uid);
            var st = StatsFor(t.Id, done);

            var list = withMembers
                ? mine.OrderBy(m => m.JoinedAt)
                    .Select(m => new TeamMemberDto(m.UserId, names.GetValueOrDefault(m.UserId, "Người dùng"), m.UserId == t.CaptainId))
                    .ToList()
                : new List<TeamMemberDto>();

            return new TeamDto(t.Id, t.Name, t.Sport, isMember ? t.Code : null, t.CaptainId == uid, isMember, mine.Count,
                names.GetValueOrDefault(t.CaptainId, ""), st.P, st.W, st.D, st.L, st.W * 3 + st.D, list);
        }).ToList();
    }

    private static async Task NotifyMembersAsync(AppDbContext db, List<Guid> teamIds, Guid exceptUser,
                                                 string title, string body, string route)
    {
        var users = await db.TeamMembers.Where(m => teamIds.Contains(m.TeamId)).Select(m => m.UserId).Distinct().ToListAsync();
        foreach (var u in users.Where(u => u != exceptUser))
            Notify.Add(db, u, "team", title, body, route);
    }

    private static string RandomCode(int length)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return new string(Enumerable.Range(0, length).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)]).ToArray());
    }

    private static Guid UserIdOf(ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
}