using Microsoft.Maui.Graphics;

namespace SanTheThao.Models;

public class TournamentItem
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Sport { get; set; } = "";
    public string Description { get; set; } = "";
    public string OrganizerGroup { get; set; } = "";
    public string CreatorName { get; set; } = "";
    public int MaxGroups { get; set; }
    public int EntryCount { get; set; }
    public DateTime StartDate { get; set; }
    public string Status { get; set; } = "";
    public bool IsCreator { get; set; }
    public string? Champion { get; set; }

    public string Icon => Sport.StartsWith("Bóng đá") ? "⚽" : SportInfo.Icon(Sport);
    public string Title => $"{Icon} {Name}";
    public string Sub => $"{Sport} · {EntryCount}/{MaxGroups} nhóm · bắt đầu {StartDate:dd/MM/yyyy}";
    public string Organizer => $"Nhóm tổ chức: {OrganizerGroup} · người tạo: {CreatorName}";
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public string ChampionText => string.IsNullOrEmpty(Champion) ? "" : $"🏆 Vô địch: {Champion}";
    public bool HasChampion => !string.IsNullOrEmpty(Champion);

    public Color StatusColor => Color.FromArgb(Status switch { "Đăng ký" => "#B7791F", "Đang diễn ra" => "#1B8A3A", _ => "#6B7280" });
    public Color StatusBackColor => Color.FromArgb(Status switch { "Đăng ký" => "#FEF3D7", "Đang diễn ra" => "#E8F5EC", _ => "#F0F1F0" });
}

public class TournamentEntryItem
{
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public bool IsOrganizer { get; set; }
    public bool CanRemove { get; set; }

    public string Text => IsOrganizer ? $"{GroupName} (nhóm tổ chức)" : GroupName;
    public string Sub => $"Chủ nhóm: {OwnerName}";
}

public class TournamentMatchItem
{
    public Guid Id { get; set; }
    public int Round { get; set; }
    public Guid GroupAId { get; set; }
    public string GroupAName { get; set; } = "";
    public Guid GroupBId { get; set; }
    public string GroupBName { get; set; } = "";
    public DateTime Date { get; set; }
    public int? ScoreA { get; set; }
    public int? ScoreB { get; set; }
    public string Status { get; set; } = "";
    public bool CanSubmit { get; set; }
    public bool CanConfirm { get; set; }
    public bool CanOverride { get; set; }

    public string Title => $"{GroupAName}  vs  {GroupBName}";
    public string RoundText => $"Vòng {Round} · {Date:dd/MM/yyyy}";
    public bool HasScore => ScoreA != null && ScoreB != null;
    public string ScoreText => HasScore ? $"{ScoreA}  -  {ScoreB}" : "";
    public bool CanEnter => CanSubmit || CanOverride;
    public string EnterText => CanOverride ? "Chốt tỉ số" : "Nhập tỉ số";
    public bool HasActions => CanEnter || CanConfirm;

    public Color StatusColor => Color.FromArgb(Status switch { "Hoàn thành" => "#1B8A3A", "Chờ xác nhận" => "#B7791F", _ => "#6B7280" });
    public Color StatusBackColor => Color.FromArgb(Status switch { "Hoàn thành" => "#E8F5EC", "Chờ xác nhận" => "#FEF3D7", _ => "#F0F1F0" });
}

public class StandingRow
{
    public int Rank { get; set; }
    public Guid GroupId { get; set; }
    public string Name { get; set; } = "";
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

public class EligibleGroupItem
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
}

public class TournamentDetail
{
    public TournamentItem Tournament { get; set; } = new();
    public List<TournamentEntryItem> Entries { get; set; } = new();
    public List<TournamentMatchItem> Matches { get; set; } = new();
    public List<StandingRow> Standings { get; set; } = new();
    public List<EligibleGroupItem> EligibleGroups { get; set; } = new();
}