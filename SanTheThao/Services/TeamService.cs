using System.Net.Http.Json;
using SanTheThao.Models;

namespace SanTheThao.Services;

public class TeamService(HttpClient http) : ITeamService
{
    public async Task<List<TeamItem>> GetMineAsync() =>
        await http.GetFromJsonAsync<List<TeamItem>>("api/teams/mine") ?? new();

    public async Task<TeamItem?> GetAsync(Guid id) =>
        await http.GetFromJsonAsync<TeamItem>($"api/teams/{id}");

    public async Task<List<TeamItem>> SearchAsync(string sport, string text) =>
        await http.GetFromJsonAsync<List<TeamItem>>(
            $"api/teams/search?sport={Uri.EscapeDataString(sport)}&q={Uri.EscapeDataString(text)}") ?? new();

    public Task<(string? Error, TeamItem? Team)> CreateAsync(string name, string sport) =>
        PostForAsync<TeamItem>("api/teams", new { name, sport });

    public Task<(string? Error, TeamItem? Team)> JoinAsync(string code) =>
        PostForAsync<TeamItem>("api/teams/join", new { code });

    public Task<string?> LeaveAsync(Guid teamId) => SendAsync(HttpMethod.Post, $"api/teams/{teamId}/leave");

    public Task<string?> RemoveMemberAsync(Guid teamId, Guid userId) =>
        SendAsync(HttpMethod.Delete, $"api/teams/{teamId}/members/{userId}");

    public Task<string?> DeleteTeamAsync(Guid teamId) => SendAsync(HttpMethod.Delete, $"api/teams/{teamId}");

    public async Task<List<TeamMatchItem>> GetMatchesAsync() =>
        await http.GetFromJsonAsync<List<TeamMatchItem>>("api/team-matches") ?? new();

    public Task<string?> ChallengeAsync(Guid challengerId, Guid opponentId, DateTime date, int startHour, string note) =>
        SendAsync(HttpMethod.Post, "api/team-matches",
            new { challengerTeamId = challengerId, opponentTeamId = opponentId, date, startHour, note });

    public Task<string?> RespondAsync(Guid matchId, bool accept) =>
        SendAsync(HttpMethod.Post, $"api/team-matches/{matchId}/respond", new { accept });

    public Task<string?> CancelMatchAsync(Guid matchId) =>
        SendAsync(HttpMethod.Post, $"api/team-matches/{matchId}/cancel");

    public Task<string?> SubmitResultAsync(Guid matchId, int myScore, int opponentScore) =>
        SendAsync(HttpMethod.Post, $"api/team-matches/{matchId}/result", new { myScore, opponentScore });

    public Task<string?> ConfirmResultAsync(Guid matchId, bool accept) =>
        SendAsync(HttpMethod.Post, $"api/team-matches/{matchId}/confirm", new { accept });

    public async Task<List<LeaderRow>> GetLeaderboardAsync(string sport) =>
        await http.GetFromJsonAsync<List<LeaderRow>>($"api/leaderboard?sport={Uri.EscapeDataString(sport)}") ?? new();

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

    private async Task<(string? Error, T? Value)> PostForAsync<T>(string url, object body)
    {
        try
        {
            var res = await http.PostAsJsonAsync(url, body);
            if (!res.IsSuccessStatusCode) return (await ReadError(res), default);
            return (null, await res.Content.ReadFromJsonAsync<T>());
        }
        catch (Exception)
        {
            return ("Không kết nối được máy chủ.", default);
        }
    }

    private static async Task<string> ReadError(HttpResponseMessage res)
    {
        try { return await res.Content.ReadFromJsonAsync<string>() ?? "Có lỗi xảy ra."; }
        catch { return "Có lỗi xảy ra."; }
    }
}