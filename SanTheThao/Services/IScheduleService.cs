using SanTheThao.Models;

namespace SanTheThao.Services;

public interface IScheduleService
{
    Task<List<HourInfo>> GetHoursAsync(int venueId, DateTime date);
    Task<List<PriceRuleItem>> GetRulesAsync(int venueId);
    Task<string?> AddRuleAsync(int venueId, string name, int percent, string days, int fromHour, int toHour, DateTime? dateFrom, DateTime? dateTo);
    Task<string?> ToggleRuleAsync(int venueId, int ruleId);
    Task<string?> DeleteRuleAsync(int venueId, int ruleId);
    Task<List<ClosureItem>> GetClosuresAsync(int venueId);
    Task<(string? Error, int Affected)> AddClosureAsync(int venueId, DateTime date, int fromHour, int toHour, string reason, string note);
    Task<string?> DeleteClosureAsync(int venueId, int closureId);
    Task<string?> RescheduleAsync(Guid bookingId, DateTime date, List<int> hours);
}