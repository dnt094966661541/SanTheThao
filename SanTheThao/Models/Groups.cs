namespace SanTheThao.Models;

public class GroupSportItem
{
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "";
    public int MinPlayers { get; set; }
    public int MaxPlayers { get; set; }
    public int GroupLimit { get; set; }
    public string VenueSport { get; set; } = "";

    public string Display => $"{Icon} {Name}";
    public string Hint => $"Nhóm tối đa {GroupLimit} người · mỗi buổi chơi {MinPlayers}–{MaxPlayers} người";
}

public class GroupMemberItem
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public bool IsOwner { get; set; }
    public string Role { get; set; } = "Member";
    public bool CanRemove { get; set; }
    public bool CanPromote { get; set; }
    public bool CanDemote { get; set; }

    public string Badge => Role switch { "Owner" => "👑 Trưởng nhóm", "Deputy" => "🛡️ Phó nhóm", _ => "" };
    public bool HasBadge => Role is "Owner" or "Deputy";
}

public class GroupRequestItem
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    public bool HasMessage => !string.IsNullOrWhiteSpace(Message);
}

public class GroupItem
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Sport { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsPublic { get; set; }
    public int MemberCount { get; set; }
    public int Limit { get; set; }
    public int MinPlayers { get; set; }
    public int MaxPlayers { get; set; }
    public bool IsMember { get; set; }
    public bool IsOwner { get; set; }
    public string OwnerName { get; set; } = "";
    public string? MyRequestStatus { get; set; }
    public string? Code { get; set; }
    public string? AvatarUrl { get; set; }
    public string MyRole { get; set; } = "";
    public List<GroupMemberItem> Members { get; set; } = new();
    public List<GroupRequestItem> Requests { get; set; } = new();

    public string? FullAvatarUrl => string.IsNullOrWhiteSpace(AvatarUrl) ? null : SanTheThao.Services.ApiConfig.BaseUrl + AvatarUrl;
    public bool IsManager => MyRole is "Owner" or "Deputy";
    public string Title => $"{Icon} {Name}";
    public string Sub => $"{Sport} · {MemberCount}/{Limit} thành viên";
    public string RoleText => MyRole switch
    {
        "Owner" => "Bạn là trưởng nhóm",
        "Deputy" => "Bạn là phó nhóm",
        "Member" => "Bạn là thành viên",
        _ => $"Trưởng nhóm: {OwnerName}"
    };
    public string PublicText => IsPublic ? "Nhóm công khai" : "Nhóm riêng tư";
    public string CodeText => $"Mã vào nhóm: {Code}";
    public string SessionText => $"Mỗi buổi chơi {MinPlayers}–{MaxPlayers} người";
    public bool HasCode => !string.IsNullOrEmpty(Code);
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public bool IsFull => MemberCount >= Limit;
    public bool CanRequest => !IsMember && IsPublic && MyRequestStatus == null && !IsFull;
    public bool IsWaiting => !IsMember && MyRequestStatus != null;
    public string ActionHint => IsFull ? "Nhóm đã đủ người" : IsWaiting ? "Đang chờ trưởng nhóm duyệt" : "";
    public bool HasActionHint => ActionHint != "";
}