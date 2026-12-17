using System.Net.Http.Json;
using SanTheThao.Models;

namespace SanTheThao.Services;

public class TournamentService(HttpClient http) : ITournamentService
{
    public async Task<List<TournamentItem>> GetListAsync(string sport) =>
        await http.GetFromJsonAsync<List<TournamentItem>>($"api/tournaments?sport={Uri.EscapeDataString(sport ?? "")}") ?? new();

    public async Task<TournamentDetail?> GetAsync(Guid id) =>
        await http.GetFromJsonAsync<TournamentDetail>($"api/tournaments/{id}");

    public Task<string?> CreateAsync(Guid groupId, string name, string description, int maxGroups, DateTime startDate) =>
        SendAsync(HttpMethod.Post, "api/tournaments", new { organizerGroupId = groupId, name, description, maxGroups, startDate });

    public Task<string?> RegisterAsync(Guid tournamentId, Guid groupId) =>
        SendAsync(HttpMethod.Post, $"api/tournaments/{tournamentId}/register", new { groupId });

    public Task<string?> RemoveEntryAsync(Guid tournamentId, Guid groupId) =>
        SendAsync(HttpMethod.Delete, $"api/tournaments/{tournamentId}/entries/{groupId}");

    public Task<string?> StartAsync(Guid id) => SendAsync(HttpMethod.Post, $"api/tournaments/{id}/start");

    public Task<string?> CancelAsync(Guid id) => SendAsync(HttpMethod.Post, $"api/tournaments/{id}/cancel");

    public Task<string?> SubmitResultAsync(Guid matchId, int scoreA, int scoreB) =>
        SendAsync(HttpMethod.Post, $"api/tournament-matches/{matchId}/result", new { scoreA, scoreB });

    public Task<string?> ConfirmAsync(Guid matchId, bool accept) =>
        SendAsync(HttpMethod.Post, $"api/tournament-matches/{matchId}/confirm", new { accept });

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
