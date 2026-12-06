namespace SanTheThao.Api.Models;

public class GroupSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public Guid CreatorId { get; set; }
    public int VenueId { get; set; }
    public DateTime Date { get; set; }
    public int StartHour { get; set; }
    public int DurationHours { get; set; } = 1;
    public int PlayersNeeded { get; set; }
    public decimal TotalPrice { get; set; }
    public decimal PricePerPerson { get; set; }
    public DateTime Deadline { get; set; }
    public string Status { get; set; } = "Mở";   // Mở, Đã đặt, Đã hủy
    public Guid? BookingId { get; set; }
    public string? CancelReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class SessionMember
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SessionId { get; set; }
    public Guid UserId { get; set; }
    // Chờ thanh toán, Đã đóng, Hết hạn, Đã rút, Cần hoàn tiền, Đã hoàn tiền
    public string Status { get; set; } = "Chờ thanh toán";
    public decimal Amount { get; set; }
    public DateTime HoldExpiresAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public record CreateSessionRequest(int VenueId, DateTime Date, int StartHour, int DurationHours,
                                   int PlayersNeeded, int DeadlineHoursBefore);
public record CreateSessionPaymentRequest(Guid SessionMemberId);
public record SessionMemberDto(string Name, string Status);
public record SessionDto(Guid Id, Guid GroupId, int VenueId, string VenueName, DateTime Date, int StartHour,
    int DurationHours, int PlayersNeeded, int PaidCount, decimal PricePerPerson, decimal TotalPrice, DateTime Deadline,
    string Status, string CreatorName, bool IsCreator, string? MyStatus, Guid? MyMemberId, int MyHoldSeconds,
    string? CancelReason, bool CanJoin, bool CanCancel, List<SessionMemberDto> Members);
public record JoinSessionResult(Guid MemberId, decimal Amount, int HoldSeconds);
public record SessionMemberStateDto(string Status, string SessionStatus, int SecondsLeft, decimal Amount, string Title);
public record GroupVenueDto(int Id, string Name, string District, decimal PricePerHour);
public record RefundItemDto(Guid MemberId, string UserName, decimal Amount, string GroupName, string VenueName,
                            DateTime Date, string Reason);