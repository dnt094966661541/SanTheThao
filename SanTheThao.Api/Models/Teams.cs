namespace SanTheThao.Api.Models;

public class Team
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Sport { get; set; } = "";
    public Guid CaptainId { get; set; }
    public string Code { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class TeamMember
{
    public int Id { get; set; }
    public Guid TeamId { get; set; }
    public Guid UserId { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.Now;
}

public class TeamMatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChallengerId { get; set; }
    public Guid OpponentId { get; set; }
    public string Sport { get; set; } = "";
    public DateTime Date { get; set; }
    public int StartHour { get; set; }
    public string Note { get; set; } = "";
    public string Status { get; set; } = "Chờ nhận";   // Chờ nhận, Đã nhận, Từ chối, Đã hủy, Chờ xác nhận, Hoàn thành
    public int? ScoreA { get; set; }                    // tỉ số của đội thách đấu
    public int? ScoreB { get; set; }                    // tỉ số của đội bị thách
    public Guid? ResultByTeamId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }
}

public record CreateTeamRequest(string Name, string Sport);
public record JoinTeamRequest(string Code);
public record ChallengeRequest(Guid ChallengerTeamId, Guid OpponentTeamId, DateTime Date, int StartHour, string? Note);
public record RespondRequest(bool Accept);
public record ResultRequest(int MyScore, int OpponentScore);

public record TeamMemberDto(Guid UserId, string Name, bool IsCaptain);
public record TeamDto(Guid Id, string Name, string Sport, string? Code, bool IsCaptain, bool IsMember, int MemberCount,
    string CaptainName, int Played, int Wins, int Draws, int Losses, int Points, List<TeamMemberDto> Members);
public record TeamMatchDto(Guid Id, Guid ChallengerId, string ChallengerName, Guid OpponentId, string OpponentName,
    string Sport, DateTime Date, int StartHour, string Note, string Status, int? ScoreA, int? ScoreB,
    bool CanRespond, bool CanCancel, bool CanSubmit, bool CanConfirm, Guid MyTeamId);
public record LeaderboardRow(int Rank, Guid TeamId, string Name, string Sport, int Played, int Wins, int Draws,
    int Losses, int GoalsFor, int GoalsAgainst, int Points);