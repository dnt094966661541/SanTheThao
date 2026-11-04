using SanTheThao.Models;

namespace SanTheThao.Services;

public interface IPaymentService
{
    Task<(string? Error, PaymentUrl? Url)> CreateVnPayAsync(Guid bookingId);
    Task<PaymentState?> GetStateAsync(Guid bookingId);
}