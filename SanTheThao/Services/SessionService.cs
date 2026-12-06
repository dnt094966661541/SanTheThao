using System.Net.Http.Json;
using SanTheThao.Models;

namespace SanTheThao.Services;

public class SessionService(HttpClient http) : ISessionService
{
    public async Task<List<GroupVenueItem>> GetVenuesAsync(Guid groupId) =>
        await http.GetFromJsonAsync<List<GroupVenueItem>>($"api/groups/{groupId}/venues") ?? new();

    public async Task<List<SessionItem>> GetSessionsAsync(Guid groupId) =>
        await http.GetFromJsonAsync<List<SessionItem>>($"api/groups/{groupId}/sessions") ?? new();

    public Task<string?> CreateAsync(Guid groupId, int venueId, DateTime date, int startHour, int duration, int players, int deadlineHours) =>
        SendAsync(HttpMethod.Post, $"api/groups/{groupId}/sessions",
            new { venueId, date, startHour, durationHours = duration, playersNeeded = players, deadlineHoursBefore = deadlineHours });

    public async Task<(string? Error, SessionJoin? Join)> JoinAsync(Guid sessionId)
    {
        try
        {
            var res = await http.PostAsync($"api/sessions/{sessionId}/join", null);
            if (!res.IsSuccessStatusCode) return (await ReadError(res), null);
            return (null, await res.Content.ReadFromJsonAsync<SessionJoin>());
        }
        catch (Exception)
        {
            return ("Không kết nối được máy chủ.", null);
        }
    }

    public Task<string?> WithdrawAsync(Guid sessionId) => SendAsync(HttpMethod.Post, $"api/sessions/{sessionId}/withdraw");

    public Task<string?> CancelAsync(Guid sessionId) => SendAsync(HttpMethod.Post, $"api/sessions/{sessionId}/cancel");

    public async Task<SessionState?> GetStateAsync(Guid memberId)
    {
        try { return await http.GetFromJsonAsync<SessionState>($"api/sessions/members/{memberId}/state"); }
        catch (Exception) { return null; }
    }

    public async Task<(string? Error, PaymentUrl? Url)> CreatePaymentAsync(Guid memberId)
    {
        try
        {
            var res = await http.PostAsJsonAsync("api/payments/vnpay/create-session", new { sessionMemberId = memberId });
            if (!res.IsSuccessStatusCode) return (await ReadError(res), null);
            return (null, await res.Content.ReadFromJsonAsync<PaymentUrl>());
        }
        catch (Exception)
        {
            return ("Không kết nối được máy chủ.", null);
        }
    }

    public async Task<List<RefundItem>> GetRefundsAsync() =>
        await http.GetFromJsonAsync<List<RefundItem>>("api/admin/refunds") ?? new();

    public Task<string?> MarkRefundedAsync(Guid memberId) => SendAsync(HttpMethod.Post, $"api/admin/refunds/{memberId}/done");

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