using SanTheThao.Models;

namespace SanTheThao.Services;

public interface ITournamentService
{
    Task<List<TournamentItem>> GetListAsync(string sport);
    Task<TournamentDetail?> GetAsync(Guid id);
    Task<string?> CreateAsync(Guid groupId, string name, string description, int maxGroups, DateTime startDate);
    Task<string?> RegisterAsync(Guid tournamentId, Guid groupId);
    Task<string?> RemoveEntryAsync(Guid tournamentId, Guid groupId);
    Task<string?> StartAsync(Guid id);
    Task<string?> CancelAsync(Guid id);
    Task<string?> SubmitResultAsync(Guid matchId, int scoreA, int scoreB);
    Task<string?> ConfirmAsync(Guid matchId, bool accept);
}