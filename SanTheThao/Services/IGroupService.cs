using SanTheThao.Models;

namespace SanTheThao.Services;

public interface IGroupService
{
    Task<List<GroupSportItem>> GetSportsAsync();
    Task<List<GroupItem>> GetMineAsync();
    Task<List<GroupItem>> DiscoverAsync(string sport, string text);
    Task<GroupItem?> GetAsync(Guid id);
    Task<(string? Error, GroupItem? Group)> CreateAsync(string name, string sport, string description, bool isPublic);
    Task<(string? Error, GroupItem? Group)> JoinByCodeAsync(string code);
    Task<string?> RequestJoinAsync(Guid id, string message);
    Task<string?> ReviewAsync(Guid groupId, int requestId, bool approve);
    Task<string?> LeaveAsync(Guid id);
    Task<string?> RemoveMemberAsync(Guid id, Guid userId);
    Task<string?> DeleteAsync(Guid id);
    Task<string?> RenameAsync(Guid id, string name);
    Task<string?> UploadAvatarAsync(Guid id, byte[] data, string contentType);
    Task<string?> SetRoleAsync(Guid id, Guid userId, string role);
}