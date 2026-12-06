using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;

namespace SanTheThao.Api.Hubs;

[Authorize]
public class ChatHub(AppDbContext db) : Hub
{
    public static string Group(Guid groupId) => $"match-{groupId}";

    // Chỉ thành viên nhóm mới vào được phòng
    public async Task JoinMatch(Guid matchId)
    {
        var uid = Guid.Parse(Context.User!.FindFirst("sub")!.Value);
        var ok = await db.GroupMembers.AnyAsync(m => m.GroupId == matchId && m.UserId == uid);
        if (!ok) throw new HubException("Chỉ thành viên nhóm mới vào được phòng trò chuyện.");

        await Groups.AddToGroupAsync(Context.ConnectionId, Group(matchId));
    }

    public Task LeaveMatch(Guid matchId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, Group(matchId));
}