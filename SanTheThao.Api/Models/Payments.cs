namespace SanTheThao.Api.Models;

// Mỗi lần khách mở trang thanh toán VNPay là một giao dịch
public class PaymentTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookingId { get; set; }
    public Guid UserId { get; set; }
    public string Provider { get; set; } = "vnpay";
    public string TxnRef { get; set; } = "";          // mã giao dịch gửi sang VNPay, không trùng
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Chờ";       // Chờ, Thành công, Thất bại
    public string? ResponseCode { get; set; }
    public string? TransactionNo { get; set; }
    public string? BankCode { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? PaidAt { get; set; }
    public string Kind { get; set; } = "booking";   // booking hoặc session
}

public record CreateVnPayRequest(Guid BookingId);
public record PaymentUrlDto(string Url, string TxnRef, int SecondsLeft);
public record PaymentStateDto(string Status, string PaymentStatus, int SecondsLeft);