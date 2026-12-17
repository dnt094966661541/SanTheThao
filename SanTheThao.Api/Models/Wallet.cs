namespace SanTheThao.Api.Models;

// Sổ ví của chủ sân. Số dương cộng vào ví, số âm trừ đi.
public class WalletEntry
{
    public int Id { get; set; }
    public Guid OwnerId { get; set; }
    public string Type { get; set; } = "";      // Thu online, Phí nền tảng, Rút tiền, Hoàn lại
    public decimal Amount { get; set; }
    public Guid? BookingId { get; set; }
    public int? WithdrawalId { get; set; }
    public string Note { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class Withdrawal
{
    public int Id { get; set; }
    public Guid OwnerId { get; set; }
    public decimal Amount { get; set; }
    public string BankName { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string AccountName { get; set; } = "";
    public string Status { get; set; } = "Chờ duyệt";   // Chờ duyệt, Đã chuyển, Từ chối, Đã hủy
    public string? AdminNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ProcessedAt { get; set; }
}

public record WithdrawRequest(decimal Amount, string BankName, string AccountNumber, string AccountName);
public record ProcessWithdrawalRequest(string? Note);

public record WalletEntryDto(int Id, string Type, decimal Amount, string Note, DateTime CreatedAt);
public record WithdrawalDto(int Id, string OwnerName, decimal Amount, string BankName, string AccountNumber,
    string AccountName, string Status, string? AdminNote, DateTime CreatedAt, DateTime? ProcessedAt);
public record WalletDto(decimal Balance, decimal PendingOnline, decimal TotalEarned, decimal TotalFees,
    decimal TotalWithdrawn, decimal FeePercent, decimal MinWithdraw, bool HasPendingRequest,
    List<WalletEntryDto> Entries, List<WithdrawalDto> Withdrawals);
public record AdminWithdrawalsDto(List<WithdrawalDto> Items, decimal PlatformFees, int PendingCount);