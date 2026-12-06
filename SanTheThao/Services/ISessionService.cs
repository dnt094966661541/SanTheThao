using SanTheThao.Models;

namespace SanTheThao.Services;

public interface ISessionService
{
    Task<List<GroupVenueItem>> GetVenuesAsync(Guid groupId);
    Task<List<SessionItem>> GetSessionsAsync(Guid groupId);
    Task<string?> CreateAsync(Guid groupId, int venueId, DateTime date, int startHour, int duration, int players, int deadlineHours);
    Task<(string? Error, SessionJoin? Join)> JoinAsync(Guid sessionId);
    Task<string?> WithdrawAsync(Guid sessionId);
    Task<string?> CancelAsync(Guid sessionId);
    Task<SessionState?> GetStateAsync(Guid memberId);
    Task<(string? Error, PaymentUrl? Url)> CreatePaymentAsync(Guid memberId);
    Task<List<RefundItem>> GetRefundsAsync();
    Task<string?> MarkRefundedAsync(Guid memberId);
}