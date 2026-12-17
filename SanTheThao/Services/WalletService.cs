using System.Net.Http.Json;
using SanTheThao.Models;

namespace SanTheThao.Services;

public class WalletService(HttpClient http) : IWalletService
{
    public async Task<WalletInfo?> GetAsync() => await http.GetFromJsonAsync<WalletInfo>("api/owner/wallet");

    public Task<string?> WithdrawAsync(decimal amount, string bankName, string accountNumber, string accountName) =>
        SendAsync(HttpMethod.Post, "api/owner/wallet/withdraw", new { amount, bankName, accountNumber, accountName });

    public Task<string?> CancelWithdrawalAsync(int id) =>
        SendAsync(HttpMethod.Post, $"api/owner/wallet/withdrawals/{id}/cancel");

    public async Task<AdminWithdrawals?> GetAdminAsync() =>
        await http.GetFromJsonAsync<AdminWithdrawals>("api/admin/withdrawals");

    public Task<string?> MarkPaidAsync(int id, string note) =>
        SendAsync(HttpMethod.Post, $"api/admin/withdrawals/{id}/paid", new { note });

    public Task<string?> RejectAsync(int id, string note) =>
        SendAsync(HttpMethod.Post, $"api/admin/withdrawals/{id}/reject", new { note });

    private async Task<string?> SendAsync(HttpMethod method, string url, object? body = null)
    {
        try
        {
            using var req = new HttpRequestMessage(method, url);
            if (body != null) req.Content = JsonContent.Create(body);
            using var res = await http.SendAsync(req);
            return res.IsSuccessStatusCode ? null : await ReadError(res);
        }
        catch (Exception)
        {
            return "Không kết nối được máy chủ.";
        }
    }

    private static async Task<string> ReadError(HttpResponseMessage res)
    {
        try { return await res.Content.ReadFromJsonAsync<string>() ?? "Có lỗi xảy ra."; }
        catch { return "Có lỗi xảy ra."; }
    }
}