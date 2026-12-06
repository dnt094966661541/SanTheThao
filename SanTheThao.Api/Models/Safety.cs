namespace SanTheThao.Api.Models;

public class ChatBlock
{
    public int Id { get; set; }
    public Guid UserId { get; set; }          // người chặn
    public Guid BlockedUserId { get; set; }   // người bị chặn
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class ChatReport
{
    public int Id { get; set; }
    public Guid ReporterId { get; set; }
    public Guid ReportedUserId { get; set; }
    public Guid MatchId { get; set; }          // mã nhóm
    public int? MessageId { get; set; }
    public string MessageText { get; set; } = "";   // chụp lại nội dung lúc báo cáo
    public string? ImageUrl { get; set; }
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "Mới";     // Mới, Đã xử lý
    public string? AdminNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? HandledAt { get; set; }
}

public class DeviceToken
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public string Token { get; set; } = "";
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public record ReportMessageRequest(string Reason);
public record BlockedUserDto(Guid UserId, string Name, DateTime CreatedAt);
public record ReportDto(int Id, string ReporterName, string ReportedName, Guid ReportedUserId, string MessageText,
    string? ImageUrl, string Reason, string Status, string? AdminNote, DateTime CreatedAt, bool ReportedLocked);
public record ResolveReportRequest(string? Note, bool LockUser);
public record RegisterDeviceRequest(string Token);