using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;

namespace SanTheThao.Api.Services;

// Các tin do hệ thống tự gửi vào phòng chat của nhóm
public static class GroupChat
{
    public static async Task<MatchMessage> PostSystemAsync(AppDbContext db, Guid groupId, Guid userId, string text,
                                                           Guid? sessionId = null, bool pin = false)
    {
        var m = new MatchMessage
        {
            MatchId = groupId,
            UserId = userId,
            Text = text,
            Kind = sessionId != null ? "session" : "system",
            SessionId = sessionId,
            IsPinned = pin,
            PinnedAt = pin ? DateTime.Now : null
        };
        db.MatchMessages.Add(m);
        await db.SaveChangesAsync();
        if (pin) await TrimPinsAsync(db, groupId);
        return m;
    }

    // Mỗi nhóm ghim tối đa 5 tin, giữ các tin mới nhất
    public static async Task TrimPinsAsync(AppDbContext db, Guid groupId, int max = 5)
    {
        var old = await db.MatchMessages.Where(x => x.MatchId == groupId && x.IsPinned)
            .OrderByDescending(x => x.PinnedAt).Skip(max).ToListAsync();
        foreach (var o in old) o.IsPinned = false;
        if (old.Count > 0) await db.SaveChangesAsync();
    }

    public static Task<int> UnpinSessionAsync(AppDbContext db, Guid sessionId) =>
        db.MatchMessages.Where(m => m.SessionId == sessionId && m.IsPinned)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsPinned, false));
}