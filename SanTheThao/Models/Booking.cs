using Microsoft.Maui.Graphics;

namespace SanTheThao.Models;

public class Booking
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int VenueId { get; set; }
    public string VenueName { get; set; } = "";
    public string Icon { get; set; } = "";
    public string? ImageUrl { get; set; }
    public DateTime Date { get; set; }
    public List<int> Hours { get; set; } = new();
    public decimal TotalPrice { get; set; }
    public string Status { get; set; } = "Đã đặt";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string CustomerName { get; set; } = "";
    public string? PromoCode { get; set; }
    public decimal DiscountAmount { get; set; }
    public DateTime? CheckedInAt { get; set; }
    public bool Reviewed { get; set; }

    public string PaymentMethod { get; set; } = "cash";
    public string PaymentStatus { get; set; } = "Thanh toán tại sân";
    public DateTime? HoldExpiresAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? RescheduleReason { get; set; }
    public bool NeedsReschedule => !string.IsNullOrEmpty(RescheduleReason) && (Status == "Đã đặt" || IsPending);

    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);
    public string? FullImageUrl => HasImage ? SanTheThao.Services.ApiConfig.BaseUrl + ImageUrl : null;

    public string Code => Id.ToString("N")[..8].ToUpper();

    public string HoursText =>
        string.Join(", ", Hours.OrderBy(h => h).Select(h => $"{h:00}h-{h + 1:00}h"));

    public DateTime StartTime => Date.Date.AddHours(Hours.Count == 0 ? 0 : Hours.Min());

    public DateTime EndTime =>
        Date.Date.AddHours((Hours.Count == 0 ? 0 : Hours.Max()) + 1);

    // Mã dùng cho hẹn giờ nhắc, lấy từ mã đơn nên luôn giống nhau mỗi lần
    public int ReminderId => BitConverter.ToInt32(Id.ToByteArray(), 0) & 0x7FFFFFFF;

    public bool IsCheckedIn => CheckedInAt != null;
    public bool HasDiscount => DiscountAmount > 0;
    public string DiscountText => $"Đã giảm {DiscountAmount:N0} đ (mã {PromoCode})";

    public bool IsPending => Status == "Chờ thanh toán";
    public bool IsExpired => Status == "Hết hạn";
    public bool IsCancelled => Status is "Đã hủy" or "Hết hạn";
    public bool IsDone => Status == "Đã đặt" && EndTime <= DateTime.Now;

    public string StatusLabel =>
        IsExpired ? "Hết hạn" :
        Status == "Đã hủy" ? "Đã hủy" :
        IsPending ? "Chờ thanh toán" :
        IsDone ? "Hoàn thành" :
        IsCheckedIn ? "Đã check-in" : "Sắp tới";

    public Color StatusColor => Color.FromArgb(
        IsExpired ? "#6B7280" :
        Status == "Đã hủy" ? "#D32F2F" :
        IsDone ? "#1B8A3A" : "#B7791F");

    public Color StatusBackColor => Color.FromArgb(
        IsExpired ? "#F0F1F0" :
        Status == "Đã hủy" ? "#FDECEA" :
        IsDone ? "#E8F5EC" : "#FEF3D7");

    public string PaymentText => PaymentStatus switch
    {
        "Đã thanh toán" => "✅ Đã thanh toán qua VNPay",
        "Chờ thanh toán" => "⏳ Chờ thanh toán qua VNPay",
        "Hết hạn thanh toán" => "⌛ Hết hạn thanh toán",
        "Cần hoàn tiền" => "↩️ Cần hoàn tiền",
        "Đã hoàn tiền" => "↩️ Đã hoàn tiền",
        "Đã thu tiền mặt" => "💵 Đã thu tiền mặt",
        "Đã hủy" => "",
        _ => "💵 Thanh toán tiền mặt tại sân"
    };

    public bool HasPaymentText => PaymentText != "";

    public bool CanCancel => (Status == "Đã đặt" || IsPending) && CheckedInAt == null && Date.Date >= DateTime.Today;
    public bool CanShowQr => Status == "Đã đặt" && CheckedInAt == null && EndTime > DateTime.Now;
    public bool CanReview => Status == "Đã đặt" && !Reviewed && EndTime <= DateTime.Now;
    public bool CanSplit => Status == "Đã đặt";

    // Chủ sân: các nút xác nhận tiền
    public bool CanMarkCash => PaymentMethod == "cash" && Status == "Đã đặt" && PaymentStatus == "Thanh toán tại sân";
    public bool CanMarkRefunded => PaymentStatus == "Cần hoàn tiền";
}