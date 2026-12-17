using SanTheThao.Models;

namespace SanTheThao.Services;

public interface IWalletService
{
    Task<WalletInfo?> GetAsync();
    Task<string?> WithdrawAsync(decimal amount, string bankName, string accountNumber, string accountName);
    Task<string?> CancelWithdrawalAsync(int id);
    Task<AdminWithdrawals?> GetAdminAsync();
    Task<string?> MarkPaidAsync(int id, string note);
    Task<string?> RejectAsync(int id, string note);
}