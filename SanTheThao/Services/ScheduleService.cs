using System.Globalization;
using System.Net.Http.Json;
using SanTheThao.Models;

namespace SanTheThao.Services;

public class ScheduleService(HttpClient http) : IScheduleService
{
    public async Task<List<HourInfo>> GetHoursAsync(int venueId, DateTime date) =>
        await http.GetFromJsonAsync<List<HourInfo>>(
            $"api/venues/{venueId}/hours?date={date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}") ?? new();

    public async Task<List<PriceRuleItem>> GetRulesAsync(int venueId) =>
        await http.GetFromJsonAsync<List<PriceRuleItem>>($"api/owner/venues/{venueId}/rules") ?? new();

    public Task<string?> AddRuleAsync(int venueId, string name, int percent, string days, int fromHour, int toHour,
                                      DateTime? dateFrom, DateTime? dateTo) =>
        SendAsync(HttpMethod.Post, $"api/owner/venues/{venueId}/rules",
            new { name, percent, days, fromHour, toHour, dateFrom, dateTo });

    public Task<string?> ToggleRuleAsync(int venueId, int ruleId) =>
        SendAsync(HttpMethod.Post, $"api/owner/venues/{venueId}/rules/{ruleId}/toggle");

    public Task<string?> DeleteRuleAsync(int venueId, int ruleId) =>
        SendAsync(HttpMethod.Delete, $"api/owner/venues/{venueId}/rules/{ruleId}");

    public async Task<List<ClosureItem>> GetClosuresAsync(int venueId) =>
        await http.GetFromJsonAsync<List<ClosureItem>>($"api/owner/venues/{venueId}/closures") ?? new();

    public async Task<(string? Error, int Affected)> AddClosureAsync(int venueId, DateTime date, int fromHour,
                                                                     int toHour, string reason, string note)
    {
        try
        {
            var res = await http.PostAsJsonAsync($"api/owner/venues/{venueId}/closures",
                new { date, fromHour, toHour, reason, note });
            if (!res.IsSuccessStatusCode) return (await ReadError(res), 0);

            var r = await res.Content.ReadFromJsonAsync<ClosureResult>();
            return (null, r?.Affected ?? 0);
        }
        catch (Exception)
        {
            return ("Không kết nối được máy chủ.", 0);
        }
    }

    public Task<string?> DeleteClosureAsync(int venueId, int closureId) =>
        SendAsync(HttpMethod.Delete, $"api/owner/venues/{venueId}/closures/{closureId}");

    public Task<string?> RescheduleAsync(Guid bookingId, DateTime date, List<int> hours) =>
        SendAsync(HttpMethod.Post, $"api/bookings/{bookingId}/reschedule", new { date, hours });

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