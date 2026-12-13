namespace SanTheThao.Api.Models;

public class PlayGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Sport { get; set; } = "";
    public string Description { get; set; } = "";
    public Guid OwnerId { get; set; }                 // trưởng nhóm
    public string Code { get; set; } = "";
    public bool IsPublic { get; set; } = true;
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class GroupMember
{
    public int Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid UserId { get; set; }
    public string Role { get; set; } = "Member";      // Member hoặc Deputy (phó nhóm). Trưởng nhóm là PlayGroup.OwnerId
    public DateTime JoinedAt { get; set; } = DateTime.Now;
}

public class GroupJoinRequest
{
    public int Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid UserId { get; set; }
    public string Message { get; set; } = "";
    public string Status { get; set; } = "Chờ duyệt";   // Chờ duyệt, Được nhận, Từ chối
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public static class GroupSports
{
    // MinPlayers, MaxPlayers: số người phù hợp cho mỗi buổi chơi. GroupLimit: số thành viên tối đa của nhóm.
    public record Info(string Name, string Icon, int MinPlayers, int MaxPlayers, int GroupLimit, string VenueSport);

    public static readonly List<Info> All = new()
    {
        new("Cầu lông", "🏸", 4, 8, 12, "Cầu lông"),
        new("Bóng đá 5 người", "⚽", 10, 12, 15, "Bóng đá"),
        new("Bóng đá 7 người", "⚽", 14, 18, 20, "Bóng đá"),
        new("Bóng đá 11 người", "⚽", 22, 26, 30, "Bóng đá"),
        new("Bóng chuyền", "🏐", 6, 12, 15, "Bóng chuyền"),
        new("Bóng rổ", "🏀", 5, 10, 12, "Bóng rổ"),
        new("Tennis", "🎾", 2, 4, 8, "Tennis"),
        new("Pickleball", "🏓", 4, 8, 12, "Pickleball"),
    };

    public static Info? Find(string? name) => All.FirstOrDefault(s => s.Name == name);
}

public record CreateGroupRequest(string Name, string Sport, string? Description, bool IsPublic);
public record JoinByCodeRequest(string Code);
public record JoinRequestBody(string? Message);
public record RenameGroupRequest(string Name);
public record SetGroupRoleRequest(string Role);
public record GroupMemberDto(Guid UserId, string Name, bool IsOwner, string Role);
public record GroupRequestDto(int Id, Guid UserId, string Name, string Message, DateTime CreatedAt);
public record GroupDto(Guid Id, string Name, string Sport, string Icon, string Description, bool IsPublic,
    int MemberCount, int Limit, int MinPlayers, int MaxPlayers, bool IsMember, bool IsOwner, string OwnerName,
    string? MyRequestStatus, string? Code, List<GroupMemberDto> Members, List<GroupRequestDto> Requests,
    string? AvatarUrl, string MyRole);