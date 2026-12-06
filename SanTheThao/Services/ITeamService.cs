using SanTheThao.Models;

namespace SanTheThao.Services;

public interface ITeamService
{
    Task<List<TeamItem>> GetMineAsync();
    Task<TeamItem?> GetAsync(Guid id);
    Task<List<TeamItem>> SearchAsync(string sport, string text);
    Task<(string? Error, TeamItem? Team)> CreateAsync(string name, string sport);
    Task<(string? Error, TeamItem? Team)> JoinAsync(string code);
    Task<string?> LeaveAsync(Guid teamId);
    Task<string?> RemoveMemberAsync(Guid teamId, Guid userId);
    Task<string?> DeleteTeamAsync(Guid teamId);

    Task<List<TeamMatchItem>> GetMatchesAsync();
    Task<string?> ChallengeAsync(Guid challengerId, Guid opponentId, DateTime date, int startHour, string note);
    Task<string?> RespondAsync(Guid matchId, bool accept);
    Task<string?> CancelMatchAsync(Guid matchId);
    Task<string?> SubmitResultAsync(Guid matchId, int myScore, int opponentScore);
    Task<string?> ConfirmResultAsync(Guid matchId, bool accept);

    Task<List<LeaderRow>> GetLeaderboardAsync(string sport);
}