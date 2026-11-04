using System.Net.Http.Json;
using SanTheThao.Models;

namespace SanTheThao.Services;

public class PaymentService(HttpClient http) : IPaymentService
{
    public async Task<(string? Error, PaymentUrl? Url)> CreateVnPayAsync(Guid bookingId)
    {
        try
        {
            var res = await http.PostAsJsonAsync("api/payments/vnpay/create", new { bookingId });
            if (!res.IsSuccessStatusCode) return (await ReadError(res), null);
            return (null, await res.Content.ReadFromJsonAsync<PaymentUrl>());
        }
        catch (Exception)
        {
            return ("Không kết nối được máy chủ.", null);
        }
    }

    public async Task<PaymentState?> GetStateAsync(Guid bookingId)
    {
        try { return await http.GetFromJsonAsync<PaymentState>($"api/bookings/{bookingId}/payment"); }
        catch (Exception) { return null; }
    }

    private static async Task<string> ReadError(HttpResponseMessage res)
    {
        try { return await res.Content.ReadFromJsonAsync<string>() ?? "Có lỗi xảy ra."; }
        catch { return "Có lỗi xảy ra."; }
    }
}