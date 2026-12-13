using System.Net.Http.Json;
using SanTheThao.Models;
using System.Net.Http.Headers;

namespace SanTheThao.Services;

public class GroupService(HttpClient http) : IGroupService
{
    public async Task<List<GroupSportItem>> GetSportsAsync() =>
        await http.GetFromJsonAsync<List<GroupSportItem>>("api/groups/sports") ?? new();

    public async Task<List<GroupItem>> GetMineAsync() =>
        await http.GetFromJsonAsync<List<GroupItem>>("api/groups/mine") ?? new();

    public async Task<List<GroupItem>> DiscoverAsync(string sport, string text) =>
        await http.GetFromJsonAsync<List<GroupItem>>(
            $"api/groups/discover?sport={Uri.EscapeDataString(sport)}&q={Uri.EscapeDataString(text)}") ?? new();

    public async Task<GroupItem?> GetAsync(Guid id) =>
        await http.GetFromJsonAsync<GroupItem>($"api/groups/{id}");

    public Task<(string? Error, GroupItem? Group)> CreateAsync(string name, string sport, string description, bool isPublic) =>
        PostForAsync<GroupItem>("api/groups", new { name, sport, description, isPublic });

    public Task<(string? Error, GroupItem? Group)> JoinByCodeAsync(string code) =>
        PostForAsync<GroupItem>("api/groups/join-code", new { code });

    public Task<string?> RequestJoinAsync(Guid id, string message) =>
        SendAsync(HttpMethod.Post, $"api/groups/{id}/request", new { message });

    public Task<string?> ReviewAsync(Guid groupId, int requestId, bool approve) =>
        SendAsync(HttpMethod.Post, $"api/groups/{groupId}/requests/{requestId}/{(approve ? "approve" : "reject")}");

    public Task<string?> LeaveAsync(Guid id) => SendAsync(HttpMethod.Post, $"api/groups/{id}/leave");

    public Task<string?> RemoveMemberAsync(Guid id, Guid userId) =>
        SendAsync(HttpMethod.Delete, $"api/groups/{id}/members/{userId}");

    public Task<string?> DeleteAsync(Guid id) => SendAsync(HttpMethod.Delete, $"api/groups/{id}");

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
    public Task<string?> RenameAsync(Guid id, string name) =>
    SendAsync(HttpMethod.Post, $"api/groups/{id}/rename", new { name });

    public Task<string?> SetRoleAsync(Guid id, Guid userId, string role) =>
        SendAsync(HttpMethod.Post, $"api/groups/{id}/members/{userId}/role", new { role });

    public async Task<string?> UploadAvatarAsync(Guid id, byte[] data, string contentType)
    {
        try
        {
            using var content = new ByteArrayContent(data);
            content.Headers.ContentType = new MediaTypeHeaderValue(contentType);

            var res = await http.PostAsync($"api/groups/{id}/avatar", content);
            return res.IsSuccessStatusCode ? null : await ReadError(res);
        }
        catch (Exception)
        {
            return "Không kết nối được máy chủ.";
        }
    }
}