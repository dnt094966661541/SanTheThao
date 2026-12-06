using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Endpoints;

public static class TournamentEndpoints
{
    public static void MapTournamentEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/tournaments").RequireAuthorization();

        g.MapGet("/", async (string? sport, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var q = db.Tournaments.AsNoTracking().Where(t => t.Status != "Đã hủy");
            if (!string.IsNullOrWhiteSpace(sport) && sport != "Tất cả") q = q.Where(t => t.Sport == sport);

            var list = await q.OrderBy(t => t.Status == "Đăng ký" ? 0 : t.Status == "Đang diễn ra" ? 1 : 2)
                .ThenByDescending(t => t.CreatedAt).Take(50).ToListAsync();
            return Results.Ok(await ToDtosAsync(db, list, uid));
        });

        g.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var t = await db.Tournaments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            return Results.Ok(await DetailAsync(db, t, UserIdOf(me)));
        });

        g.MapPost("/", async (CreateTournamentRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == req.OrganizerGroupId && x.OwnerId == uid);
            if (grp is null) return Results.BadRequest("Chỉ chủ nhóm mới tạo được giải cho nhóm của mình.");

            var name = (req.Name ?? "").Trim();
            if (name.Length < 3 || name.Length > 40) return Results.BadRequest("Tên giải từ 3 đến 40 ký tự.");
            if (req.MaxGroups < 3 || req.MaxGroups > 16) return Results.BadRequest("Số nhóm tối đa từ 3 đến 16.");
            if (req.StartDate.Date < DateTime.Today || req.StartDate.Date > DateTime.Today.AddDays(90))
                return Results.BadRequest("Ngày bắt đầu phải trong 90 ngày tới.");
            if (await db.Tournaments.CountAsync(x => x.CreatorId == uid && (x.Status == "Đăng ký" || x.Status == "Đang diễn ra")) >= 3)
                return Results.BadRequest("Bạn đang tổ chức 3 giải, hãy chờ kết thúc.");

            var desc = (req.Description ?? "").Trim();
            var t = new Tournament
            {
                Name = name,
                Sport = grp.Sport,
                OrganizerGroupId = grp.Id,
                CreatorId = uid,
                MaxGroups = req.MaxGroups,
                StartDate = req.StartDate.Date,
                Description = desc[..Math.Min(desc.Length, 200)]
            };
            db.Tournaments.Add(t);
            db.TournamentEntries.Add(new TournamentEntry { TournamentId = t.Id, GroupId = grp.Id });
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        g.MapPost("/{id:guid}/register", async (Guid id, RegisterTournamentRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var t = await db.Tournaments.FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            if (t.Status != "Đăng ký") return Results.BadRequest("Giải này đã đóng đăng ký.");

            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == req.GroupId && x.OwnerId == uid);
            if (grp is null) return Results.BadRequest("Chỉ chủ nhóm mới đăng ký được cho nhóm của mình.");
            if (grp.Sport != t.Sport) return Results.BadRequest($"Giải này dành cho môn {t.Sport}.");
            if (await db.TournamentEntries.AnyAsync(e => e.TournamentId == id && e.GroupId == grp.Id))
                return Results.BadRequest("Nhóm của bạn đã đăng ký rồi.");
            if (await db.TournamentEntries.CountAsync(e => e.TournamentId == id) >= t.MaxGroups)
                return Results.BadRequest("Giải đã đủ nhóm.");

            db.TournamentEntries.Add(new TournamentEntry { TournamentId = id, GroupId = grp.Id });
            Notify.Add(db, t.CreatorId, "tournament", "Có nhóm đăng ký giải", $"Nhóm {grp.Name} đã đăng ký giải {t.Name}.", $"TournamentDetail?id={id}");

            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { return Results.BadRequest("Nhóm của bạn đã đăng ký rồi."); }
            return Results.Ok();
        });

        g.MapDelete("/{id:guid}/entries/{groupId:guid}", async (Guid id, Guid groupId, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var t = await db.Tournaments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            if (t.Status != "Đăng ký") return Results.BadRequest("Giải đã bắt đầu nên không gỡ nhóm được.");
            if (groupId == t.OrganizerGroupId) return Results.BadRequest("Không gỡ được nhóm tổ chức. Bạn có thể hủy giải.");

            var grp = await db.PlayGroups.AsNoTracking().FirstOrDefaultAsync(x => x.Id == groupId);
            if (grp is null) return Results.NotFound();
            if (t.CreatorId != uid && grp.OwnerId != uid) return Results.StatusCode(403);

            await db.TournamentEntries.Where(e => e.TournamentId == id && e.GroupId == groupId).ExecuteDeleteAsync();
            if (grp.OwnerId != uid)
            {
                Notify.Add(db, grp.OwnerId, "tournament", "Nhóm bị gỡ khỏi giải", $"Người tạo giải {t.Name} đã gỡ nhóm {grp.Name}.");
                await db.SaveChangesAsync();
            }
            return Results.Ok();
        });

        g.MapPost("/{id:guid}/start", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var t = await db.Tournaments.FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            if (t.CreatorId != uid) return Results.StatusCode(403);
            if (t.Status != "Đăng ký") return Results.BadRequest("Giải này đã bắt đầu hoặc đã đóng.");

            var groupIds = await db.TournamentEntries.Where(e => e.TournamentId == id).Select(e => e.GroupId).ToListAsync();
            if (groupIds.Count < 3) return Results.BadRequest("Cần ít nhất 3 nhóm để bắt đầu giải.");

            if (t.StartDate.Date < DateTime.Today) t.StartDate = DateTime.Today;
            db.TournamentMatches.AddRange(RoundRobin(t, groupIds));
            t.Status = "Đang diễn ra";

            await NotifyMembersAsync(db, groupIds, uid, $"Giải {t.Name} bắt đầu",
                $"Có {groupIds.Count} nhóm thi đấu vòng tròn. Mở Giải đấu để xem lịch.", $"TournamentDetail?id={id}");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        g.MapPost("/{id:guid}/cancel", async (Guid id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var t = await db.Tournaments.FirstOrDefaultAsync(x => x.Id == id);
            if (t is null) return Results.NotFound();
            if (t.CreatorId != uid) return Results.StatusCode(403);
            if (t.Status != "Đăng ký" && t.Status != "Đang diễn ra") return Results.BadRequest("Giải này không hủy được.");

            t.Status = "Đã hủy";
            var groupIds = await db.TournamentEntries.Where(e => e.TournamentId == id).Select(e => e.GroupId).ToListAsync();
            await NotifyMembersAsync(db, groupIds, uid, $"Giải {t.Name} đã hủy", "Người tạo giải đã hủy giải đấu.", "Tournaments");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        // ----- Trận đấu -----
        var mg = app.MapGroup("/api/tournament-matches").RequireAuthorization();

        mg.MapPost("/{id:guid}/result", async (Guid id, TournamentResultRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            if (req.ScoreA is < 0 or > 99 || req.ScoreB is < 0 or > 99) return Results.BadRequest("Tỉ số từ 0 đến 99.");

            var m = await db.TournamentMatches.FirstOrDefaultAsync(x => x.Id == id);
            if (m is null) return Results.NotFound();
            var t = await db.Tournaments.FirstAsync(x => x.Id == m.TournamentId);
            if (t.Status != "Đang diễn ra") return Results.BadRequest("Giải này không nhận tỉ số.");
            if (DateTime.Today < m.Date.Date) return Results.BadRequest("Trận chưa đến ngày thi đấu.");
            if (m.Status == "Hoàn thành") return Results.BadRequest("Trận này đã có kết quả.");

            var gA = await db.PlayGroups.FirstAsync(x => x.Id == m.GroupAId);
            var gB = await db.PlayGroups.FirstAsync(x => x.Id == m.GroupBId);
            var isCreator = t.CreatorId == uid;
            Guid? mine = gA.OwnerId == uid ? gA.Id : gB.OwnerId == uid ? gB.Id : null;

            if (!isCreator && mine == null) return Results.StatusCode(403);
            if (!isCreator && m.Status != "Chưa đấu") return Results.BadRequest("Trận này đang chờ xác nhận.");

            m.ScoreA = req.ScoreA;
            m.ScoreB = req.ScoreB;

            if (isCreator)
            {
                await CompleteAsync(db, t, m, gA, gB);   // người tạo giải chốt thẳng
                return Results.Ok();
            }

            m.SubmittedByGroupId = mine;
            m.Status = "Chờ xác nhận";
            var other = mine == gA.Id ? gB : gA;
            Notify.Add(db, other.OwnerId, "tournament", "Cần xác nhận tỉ số",
                $"{gA.Name} {m.ScoreA} - {m.ScoreB} {gB.Name} (giải {t.Name}). Bạn hãy xác nhận hoặc báo sai.", $"TournamentDetail?id={t.Id}");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        mg.MapPost("/{id:guid}/confirm", async (Guid id, RespondRequest req, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var m = await db.TournamentMatches.FirstOrDefaultAsync(x => x.Id == id);
            if (m is null) return Results.NotFound();
            if (m.Status != "Chờ xác nhận" || m.SubmittedByGroupId == null) return Results.BadRequest("Trận này không chờ xác nhận.");

            var t = await db.Tournaments.FirstAsync(x => x.Id == m.TournamentId);
            var gA = await db.PlayGroups.FirstAsync(x => x.Id == m.GroupAId);
            var gB = await db.PlayGroups.FirstAsync(x => x.Id == m.GroupBId);
            var submitter = m.SubmittedByGroupId == gA.Id ? gA : gB;
            var confirmer = submitter.Id == gA.Id ? gB : gA;
            if (confirmer.OwnerId != uid) return Results.StatusCode(403);

            if (req.Accept)
            {
                await CompleteAsync(db, t, m, gA, gB);
                return Results.Ok();
            }

            m.Status = "Chưa đấu";
            m.ScoreA = null;
            m.ScoreB = null;
            m.SubmittedByGroupId = null;
            Notify.Add(db, submitter.OwnerId, "tournament", "Tỉ số bị báo sai",
                $"Nhóm {confirmer.Name} không đồng ý tỉ số. Hai bên hãy thống nhất rồi nhập lại.", $"TournamentDetail?id={t.Id}");
            await db.SaveChangesAsync();
            return Results.Ok();
        });
    }

    // Trận xong: báo kết quả, hết trận thì kết thúc giải
    private static async Task CompleteAsync(AppDbContext db, Tournament t, TournamentMatch m, PlayGroup a, PlayGroup b)
    {
        m.Status = "Hoàn thành";
        m.CompletedAt = DateTime.Now;
        await db.SaveChangesAsync();

        var route = $"TournamentDetail?id={t.Id}";
        await NotifyMembersAsync(db, new List<Guid> { a.Id, b.Id }, Guid.Empty, "Kết quả trận đấu",
            $"{a.Name} {m.ScoreA} - {m.ScoreB} {b.Name} (giải {t.Name}).", route);

        var remaining = await db.TournamentMatches.CountAsync(x => x.TournamentId == t.Id && x.Status != "Hoàn thành");
        if (remaining == 0)
        {
            t.Status = "Kết thúc";
            var groupIds = await db.TournamentEntries.Where(e => e.TournamentId == t.Id).Select(e => e.GroupId).ToListAsync();
            var champion = (await StandingsAsync(db, t.Id)).FirstOrDefault()?.Name ?? "";
            await NotifyMembersAsync(db, groupIds, Guid.Empty, $"Giải {t.Name} kết thúc", $"Nhóm vô địch: {champion}.", route);
        }
        await db.SaveChangesAsync();
    }

    // Lịch vòng tròn (phương pháp xoay vòng), mỗi vòng cách nhau 7 ngày
    private static List<TournamentMatch> RoundRobin(Tournament t, List<Guid> groupIds)
    {
        var list = groupIds.OrderBy(_ => Random.Shared.Next()).Select(x => (Guid?)x).ToList();
        if (list.Count % 2 == 1) list.Add(null);   // nhóm nghỉ ở vòng đó
        var n = list.Count;
        var matches = new List<TournamentMatch>();

        for (var r = 0; r < n - 1; r++)
        {
            for (var i = 0; i < n / 2; i++)
            {
                var a = list[i];
                var b = list[n - 1 - i];
                if (a == null || b == null) continue;
                matches.Add(new TournamentMatch
                {
                    TournamentId = t.Id,
                    Round = r + 1,
                    GroupAId = a.Value,
                    GroupBId = b.Value,
                    Date = t.StartDate.Date.AddDays(7 * r)
                });
            }
            var last = list[n - 1];
            list.RemoveAt(n - 1);
            list.Insert(1, last);
        }
        return matches;
    }

    private static async Task<List<StandingDto>> StandingsAsync(AppDbContext db, Guid tournamentId)
    {
        var entries = await db.TournamentEntries.AsNoTracking().Where(e => e.TournamentId == tournamentId)
            .Select(e => e.GroupId).ToListAsync();
        var names = await db.PlayGroups.AsNoTracking().Where(x => entries.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name);
        var done = await db.TournamentMatches.AsNoTracking()
            .Where(m => m.TournamentId == tournamentId && m.Status == "Hoàn thành").ToListAsync();

        var rows = entries.Select(id =>
        {
            int p = 0, w = 0, d = 0, l = 0, gf = 0, ga = 0;
            foreach (var m in done)
            {
                var isA = m.GroupAId == id;
                if (!isA && m.GroupBId != id) continue;
                var mine = (isA ? m.ScoreA : m.ScoreB) ?? 0;
                var theirs = (isA ? m.ScoreB : m.ScoreA) ?? 0;
                p++; gf += mine; ga += theirs;
                if (mine > theirs) w++; else if (mine == theirs) d++; else l++;
            }
            return (Id: id, P: p, W: w, D: d, L: l, GF: gf, GA: ga);
        })
        .OrderByDescending(x => x.W * 3 + x.D).ThenByDescending(x => x.GF - x.GA).ThenByDescending(x => x.GF)
        .ThenBy(x => names.GetValueOrDefault(x.Id, ""))
        .ToList();

        return rows.Select((x, i) => new StandingDto(i + 1, x.Id, names.GetValueOrDefault(x.Id, ""),
            x.P, x.W, x.D, x.L, x.GF, x.GA, x.W * 3 + x.D)).ToList();
    }

    private static async Task<TournamentDetailDto> DetailAsync(AppDbContext db, Tournament t, Guid uid)
    {
        var entries = await db.TournamentEntries.AsNoTracking().Where(e => e.TournamentId == t.Id).OrderBy(e => e.JoinedAt).ToListAsync();
        var groupIds = entries.Select(e => e.GroupId).ToList();
        var groups = await db.PlayGroups.AsNoTracking().Where(x => groupIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var userIds = groups.Values.Select(x => x.OwnerId).Append(t.CreatorId).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);

        var isCreator = t.CreatorId == uid;
        var open = t.Status == "Đăng ký";
        var running = t.Status == "Đang diễn ra";

        var entryDtos = entries.Select(e =>
        {
            var grp = groups.GetValueOrDefault(e.GroupId);
            return new TournamentEntryDto(e.GroupId, grp?.Name ?? "", grp == null ? "" : users.GetValueOrDefault(grp.OwnerId, ""),
                e.GroupId == t.OrganizerGroupId, open && e.GroupId != t.OrganizerGroupId && (isCreator || grp?.OwnerId == uid));
        }).ToList();

        var myOwned = groups.Values.Where(x => x.OwnerId == uid).Select(x => x.Id).ToHashSet();
        var matches = await db.TournamentMatches.AsNoTracking().Where(m => m.TournamentId == t.Id)
            .OrderBy(m => m.Round).ThenBy(m => m.Id).ToListAsync();

        var matchDtos = matches.Select(m =>
        {
            var capA = myOwned.Contains(m.GroupAId);
            var capB = myOwned.Contains(m.GroupBId);
            var started = DateTime.Today >= m.Date.Date;
            var canSubmit = running && m.Status == "Chưa đấu" && started && (capA || capB);
            var canConfirm = running && m.Status == "Chờ xác nhận"
                             && ((capA && m.SubmittedByGroupId != m.GroupAId) || (capB && m.SubmittedByGroupId != m.GroupBId));
            var canOverride = running && isCreator && m.Status != "Hoàn thành" && started;

            return new TournamentMatchDto(m.Id, m.Round, m.GroupAId, groups.GetValueOrDefault(m.GroupAId)?.Name ?? "",
                m.GroupBId, groups.GetValueOrDefault(m.GroupBId)?.Name ?? "", m.Date, m.ScoreA, m.ScoreB, m.Status,
                canSubmit, canConfirm, canOverride);
        }).ToList();

        var eligible = new List<EligibleGroupDto>();
        if (open && entries.Count < t.MaxGroups)
            eligible = await db.PlayGroups.AsNoTracking()
                .Where(x => x.OwnerId == uid && x.Sport == t.Sport && !groupIds.Contains(x.Id))
                .Select(x => new EligibleGroupDto(x.Id, x.Name)).ToListAsync();

        var standings = open ? new List<StandingDto>() : await StandingsAsync(db, t.Id);
        var champion = t.Status == "Kết thúc" ? standings.FirstOrDefault()?.Name : null;

        var dto = MakeDto(t, groups.GetValueOrDefault(t.OrganizerGroupId)?.Name ?? "",
            users.GetValueOrDefault(t.CreatorId, ""), entries.Count, uid, champion);
        return new TournamentDetailDto(dto, entryDtos, matchDtos, standings, eligible);
    }

    private static async Task<List<TournamentDto>> ToDtosAsync(AppDbContext db, List<Tournament> list, Guid uid)
    {
        var ids = list.Select(t => t.Id).ToList();
        var counts = await db.TournamentEntries.AsNoTracking().Where(e => ids.Contains(e.TournamentId))
            .GroupBy(e => e.TournamentId).Select(x => new { x.Key, N = x.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var gIds = list.Select(t => t.OrganizerGroupId).Distinct().ToList();
        var gNames = await db.PlayGroups.AsNoTracking().Where(x => gIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name);
        var uIds = list.Select(t => t.CreatorId).Distinct().ToList();
        var uNames = await db.Users.AsNoTracking().Where(u => uIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);

        var result = new List<TournamentDto>();
        foreach (var t in list)
        {
            string? champion = null;
            if (t.Status == "Kết thúc") champion = (await StandingsAsync(db, t.Id)).FirstOrDefault()?.Name;
            result.Add(MakeDto(t, gNames.GetValueOrDefault(t.OrganizerGroupId, ""), uNames.GetValueOrDefault(t.CreatorId, ""),
                counts.GetValueOrDefault(t.Id), uid, champion));
        }
        return result;
    }

    private static TournamentDto MakeDto(Tournament t, string groupName, string creatorName, int entryCount, Guid uid, string? champion) =>
        new(t.Id, t.Name, t.Sport, t.Description, groupName, creatorName, t.MaxGroups, entryCount, t.StartDate,
            t.Status, t.CreatorId == uid, champion);

    private static async Task NotifyMembersAsync(AppDbContext db, List<Guid> groupIds, Guid exceptUser,
                                                 string title, string body, string route)
    {
        var users = await db.GroupMembers.Where(m => groupIds.Contains(m.GroupId)).Select(m => m.UserId).Distinct().ToListAsync();
        foreach (var u in users.Where(u => u != exceptUser))
            Notify.Add(db, u, "tournament", title, body, route);
    }

    private static Guid UserIdOf(ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
}