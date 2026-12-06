using Microsoft.Maui.Graphics;

namespace SanTheThao.Models;

public static class SportInfo
{
    public static string Icon(string sport) => sport switch
    {
        "Bóng đá" => "⚽",
        "Cầu lông" => "🏸",
        "Pickleball" => "🏓",
        "Tennis" => "🎾",
        "Bóng rổ" => "🏀",
        "Bóng chuyền" => "🏐",
        _ => "🏟️"
    };
}

public class TeamMemberItem
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public bool IsCaptain { get; set; }

    public string Text => IsCaptain ? $"{Name} (đội trưởng)" : Name;
    public bool CanRemove { get; set; }
}

public class TeamItem
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Sport { get; set; } = "";
    public string? Code { get; set; }
    public bool IsCaptain { get; set; }
    public bool IsMember { get; set; }
    public int MemberCount { get; set; }
    public string CaptainName { get; set; } = "";
    public int Played { get; set; }
    public int Wins { get; set; }
    public int Draws { get; set; }
    public int Losses { get; set; }
    public int Points { get; set; }
    public List<TeamMemberItem> Members { get; set; } = new();

    public string Title => $"{SportInfo.Icon(Sport)} {Name}";
    public string Sub => $"{Sport} · {MemberCount} thành viên";
    public string Record => $"Thắng {Wins} · Hòa {Draws} · Thua {Losses} · {Points} điểm";
    public string RoleText => IsCaptain ? "Bạn là đội trưởng" : IsMember ? "Bạn là thành viên" : $"Đội trưởng: {CaptainName}";
    public string CodeText => $"Mã vào đội: {Code}";
    public bool HasCode => !string.IsNullOrEmpty(Code);
}

public class TeamMatchItem
{
    public Guid Id { get; set; }
    public Guid ChallengerId { get; set; }
    public string ChallengerName { get; set; } = "";
    public Guid OpponentId { get; set; }
    public string OpponentName { get; set; } = "";
    public string Sport { get; set; } = "";
    public DateTime Date { get; set; }
    public int StartHour { get; set; }
    public string Note { get; set; } = "";
    public string Status { get; set; } = "";
    public int? ScoreA { get; set; }
    public int? ScoreB { get; set; }
    public bool CanRespond { get; set; }
    public bool CanCancel { get; set; }
    public bool CanSubmit { get; set; }
    public bool CanConfirm { get; set; }
    public Guid MyTeamId { get; set; }

    public string MyName => MyTeamId == ChallengerId ? ChallengerName : OpponentName;
    public string OtherName => MyTeamId == ChallengerId ? OpponentName : ChallengerName;

    public string Title => $"{SportInfo.Icon(Sport)} {ChallengerName}  vs  {OpponentName}";
    public string TimeText => $"🕒 {Date:dd/MM/yyyy} · {StartHour:00}h";
    public bool HasScore => ScoreA != null && ScoreB != null;
    public string ScoreText => HasScore ? $"{ScoreA}  -  {ScoreB}" : "";
    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
    public bool HasActions => CanRespond || CanCancel || CanSubmit || CanConfirm;

    public Color StatusColor => Color.FromArgb(Status switch
    {
        "Hoàn thành" => "#1B8A3A",
        "Đã nhận" => "#1B8A3A",
        "Từ chối" or "Đã hủy" => "#6B7280",
        _ => "#B7791F"
    });

    public Color StatusBackColor => Color.FromArgb(Status switch
    {
        "Hoàn thành" or "Đã nhận" => "#E8F5EC",
        "Từ chối" or "Đã hủy" => "#F0F1F0",
        _ => "#FEF3D7"
    });
}

public class LeaderRow
{
    public int Rank { get; set; }
    public Guid TeamId { get; set; }
    public string Name { get; set; } = "";
    public string Sport { get; set; } = "";
    public int Played { get; set; }
    public int Wins { get; set; }
    public int Draws { get; set; }
    public int Losses { get; set; }
    public int GoalsFor { get; set; }
    public int GoalsAgainst { get; set; }
    public int Points { get; set; }

    public string RankText => Rank switch { 1 => "🥇", 2 => "🥈", 3 => "🥉", _ => Rank.ToString() };
    public string Detail => $"{Played} trận · T{Wins} H{Draws} B{Losses} · hiệu số {GoalsFor - GoalsAgainst}";
    public string PointsText => $"{Points} đ";
}