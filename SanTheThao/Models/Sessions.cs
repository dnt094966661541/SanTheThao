using Microsoft.Maui.Graphics;

namespace SanTheThao.Models;

public class SessionMemberItem
{
    public string Name { get; set; } = "";
    public string Status { get; set; } = "";
}

public class SessionItem
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public int VenueId { get; set; }
    public string VenueName { get; set; } = "";
    public DateTime Date { get; set; }
    public int StartHour { get; set; }
    public int DurationHours { get; set; }
    public int PlayersNeeded { get; set; }
    public int PaidCount { get; set; }
    public decimal PricePerPerson { get; set; }
    public decimal TotalPrice { get; set; }
    public DateTime Deadline { get; set; }
    public string Status { get; set; } = "";
    public string CreatorName { get; set; } = "";
    public bool IsCreator { get; set; }
    public string? MyStatus { get; set; }
    public Guid? MyMemberId { get; set; }
    public int MyHoldSeconds { get; set; }
    public string? CancelReason { get; set; }
    public bool CanJoin { get; set; }
    public bool CanCancel { get; set; }
    public List<SessionMemberItem> Members { get; set; } = new();

    public bool IsOpen => Status == "Mở";
    public string TimeText => $"📅 {Date:dd/MM/yyyy} · {StartHour:00}h-{StartHour + DurationHours:00}h · tạo bởi {CreatorName}";
    public string PeopleText => $"👥 {PaidCount}/{PlayersNeeded} người đã đóng tiền";
    public string PriceText => $"💰 {PricePerPerson:N0} đ/người (tiền sân {TotalPrice:N0} đ)";
    public string DeadlineText => $"⏰ Hạn đóng tiền: {Deadline:HH:mm dd/MM}";
    public string StatusText => Status switch { "Mở" => "Đang mở", "Đã đặt" => "Đã đặt sân", _ => "Đã hủy" };
    public string PaidNames => Members.Count == 0 ? "" : "Đã đóng: " + string.Join(", ", Members.Select(m => m.Name));
    public bool HasPaidNames => Members.Count > 0;
    public string CancelText => string.IsNullOrEmpty(CancelReason) ? "" : $"Lý do hủy: {CancelReason}";
    public bool HasCancelText => !string.IsNullOrEmpty(CancelReason);
    public bool CanPayAgain => MyStatus == "Chờ thanh toán" && MyMemberId != null && IsOpen;
    public bool CanWithdraw => IsOpen && (MyStatus == "Đã đóng" || MyStatus == "Chờ thanh toán");

    public string MyText => MyStatus switch
    {
        "Đã đóng" => "✅ Bạn đã đóng tiền",
        "Chờ thanh toán" => "⏳ Bạn đang giữ chỗ, chưa đóng tiền",
        "Cần hoàn tiền" => "↩️ Cần hoàn tiền cho bạn",
        "Đã hoàn tiền" => "↩️ Đã hoàn tiền cho bạn",
        _ => ""
    };
    public bool HasMyText => MyText != "";

    public Color StatusColor => Color.FromArgb(Status switch { "Mở" => "#B7791F", "Đã đặt" => "#1B8A3A", _ => "#6B7280" });
    public Color StatusBackColor => Color.FromArgb(Status switch { "Mở" => "#FEF3D7", "Đã đặt" => "#E8F5EC", _ => "#F0F1F0" });
}

public class SessionJoin
{
    public Guid MemberId { get; set; }
    public decimal Amount { get; set; }
    public int HoldSeconds { get; set; }
}

public class SessionState
{
    public string Status { get; set; } = "";
    public string SessionStatus { get; set; } = "";
    public int SecondsLeft { get; set; }
    public decimal Amount { get; set; }
    public string Title { get; set; } = "";
}

public class GroupVenueItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string District { get; set; } = "";
    public decimal PricePerHour { get; set; }

    public string Display => $"{Name} · {District}";
}

public class RefundItem
{
    public Guid MemberId { get; set; }
    public string UserName { get; set; } = "";
    public decimal Amount { get; set; }
    public string GroupName { get; set; } = "";
    public string VenueName { get; set; } = "";
    public DateTime Date { get; set; }
    public string Reason { get; set; } = "";

    public string Title => $"{UserName} · {Amount:N0} đ";
    public string Detail => $"Nhóm {GroupName} · {VenueName} · {Date:dd/MM/yyyy}\n{Reason}";
}

public record SessionPayInfo(Guid SessionId, Guid MemberId, string Title, decimal Amount, int HoldSeconds);