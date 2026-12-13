using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Services;

public static class GroupRoles
{
    // Owner, Deputy, Member, hoặc null nếu không ở trong nhóm
    public static async Task<string?> GetAsync(AppDbContext db, PlayGroup grp, Guid uid)
    {
        var m = await db.GroupMembers.AsNoTracking().FirstOrDefaultAsync(x => x.GroupId == grp.Id && x.UserId == uid);
        if (m is null) return null;
        return grp.OwnerId == uid ? "Owner" : m.Role == "Deputy" ? "Deputy" : "Member";
    }

    public static bool IsManager(string? role) => role is "Owner" or "Deputy";
}