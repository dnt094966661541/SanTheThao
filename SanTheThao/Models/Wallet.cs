using Microsoft.Maui.Graphics;

namespace SanTheThao.Models;

public class WalletEntryItem
{
    public int Id { get; set; }
    public string Type { get; set; } = "";
    public decimal Amount { get; set; }
    public string Note { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    public string AmountText => $"{(Amount > 0 ? "+" : "")}{Amount:N0} đ";
    public Color AmountColor => Color.FromArgb(Amount >= 0 ? "#1B8A3A" : "#D32F2F");
    public string Detail => $"{Note} · {CreatedAt:dd/MM/yyyy HH:mm}";
}

public class WithdrawalItem
{
    public int Id { get; set; }
    public string OwnerName { get; set; } = "";
    public decimal Amount { get; set; }
    public string BankName { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string AccountName { get; set; } = "";
    public string Status { get; set; } = "";
    public string? AdminNote { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }

    public bool IsPending => Status == "Chờ duyệt";
    public string Title => $"{Amount:N0} đ";
    public string Detail => $"{BankName} · {AccountNumber}\n{AccountName}\nYêu cầu lúc {CreatedAt:dd/MM/yyyy HH:mm}";
    public string AdminTitle => $"{OwnerName} · {Amount:N0} đ";
    public bool HasNote => !string.IsNullOrWhiteSpace(AdminNote);
    public string NoteText => $"Ghi chú: {AdminNote}";
    public Color StatusColor => Color.FromArgb(Status switch { "Chờ duyệt" => "#B7791F", "Đã chuyển" => "#1B8A3A", _ => "#6B7280" });
    public Color StatusBackColor => Color.FromArgb(Status switch { "Chờ duyệt" => "#FEF3D7", "Đã chuyển" => "#E8F5EC", _ => "#F0F1F0" });
}

public class WalletInfo
{
    public decimal Balance { get; set; }
    public decimal PendingOnline { get; set; }
    public decimal TotalEarned { get; set; }
    public decimal TotalFees { get; set; }
    public decimal TotalWithdrawn { get; set; }
    public decimal FeePercent { get; set; }
    public decimal MinWithdraw { get; set; }
    public bool HasPendingRequest { get; set; }
    public List<WalletEntryItem> Entries { get; set; } = new();
    public List<WithdrawalItem> Withdrawals { get; set; } = new();
}

public class AdminWithdrawals
{
    public List<WithdrawalItem> Items { get; set; } = new();
    public decimal PlatformFees { get; set; }
    public int PendingCount { get; set; }
}