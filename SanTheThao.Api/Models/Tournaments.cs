namespace SanTheThao.Api.Models;

public class Tournament
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Sport { get; set; } = "";
    public string Description { get; set; } = "";
    public Guid OrganizerGroupId { get; set; }
    public Guid CreatorId { get; set; }
    public int MaxGroups { get; set; } = 8;
    public DateTime StartDate { get; set; }
    public string Status { get; set; } = "Đăng ký";   // Đăng ký, Đang diễn ra, Kết thúc, Đã hủy
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class TournamentEntry
{
    public int Id { get; set; }
    public Guid TournamentId { get; set; }
    public Guid GroupId { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.Now;
}

public class TournamentMatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TournamentId { get; set; }
    public int Round { get; set; }
    public Guid GroupAId { get; set; }
    public Guid GroupBId { get; set; }
    public DateTime Date { get; set; }
    public int? ScoreA { get; set; }
    public int? ScoreB { get; set; }
    public Guid? SubmittedByGroupId { get; set; }
    public string Status { get; set; } = "Chưa đấu";   // Chưa đấu, Chờ xác nhận, Hoàn thành
    public DateTime? CompletedAt { get; set; }
}

public record CreateTournamentRequest(Guid OrganizerGroupId, string Name, string? Description, int MaxGroups, DateTime StartDate);
public record RegisterTournamentRequest(Guid GroupId);
public record TournamentResultRequest(int ScoreA, int ScoreB);

public record TournamentDto(Guid Id, string Name, string Sport, string Description, string OrganizerGroup, string CreatorName,
    int MaxGroups, int EntryCount, DateTime StartDate, string Status, bool IsCreator, string? Champion);
public record TournamentEntryDto(Guid GroupId, string GroupName, string OwnerName, bool IsOrganizer, bool CanRemove);
public record TournamentMatchDto(Guid Id, int Round, Guid GroupAId, string GroupAName, Guid GroupBId, string GroupBName,
    DateTime Date, int? ScoreA, int? ScoreB, string Status, bool CanSubmit, bool CanConfirm, bool CanOverride);
public record StandingDto(int Rank, Guid GroupId, string Name, int Played, int Wins, int Draws, int Losses,
    int GoalsFor, int GoalsAgainst, int Points);
public record EligibleGroupDto(Guid Id, string Name);
public record TournamentDetailDto(TournamentDto Tournament, List<TournamentEntryDto> Entries,
    List<TournamentMatchDto> Matches, List<StandingDto> Standings, List<EligibleGroupDto> EligibleGroups);