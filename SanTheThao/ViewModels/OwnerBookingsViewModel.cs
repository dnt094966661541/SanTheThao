using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class OwnerBookingsViewModel : ObservableObject
{
    private readonly IOwnerService _owner;
    private readonly IBookingService _bookings;

    public OwnerBookingsViewModel(IOwnerService owner, IBookingService bookings)
    {
        _owner = owner;
        _bookings = bookings;
    }

    public ObservableCollection<Booking> Bookings { get; } = new();

    [RelayCommand]
    private async Task LoadAsync()
    {
        var list = await _owner.GetBookingsAsync();
        Bookings.Clear();
        foreach (var b in list) Bookings.Add(b);
    }

    [RelayCommand]
    private async Task CancelAsync(Booking booking)
    {
        if (!booking.CanCancel) return;

        var yes = await Shell.Current.DisplayAlertAsync("Hủy đơn",
            $"Hủy đơn {booking.Code} của {booking.CustomerName}?", "Hủy đơn", "Không");
        if (!yes) return;

        await _bookings.CancelAsync(booking.Id);
        await LoadAsync();
    }
    [RelayCommand]
    private async Task MarkCashAsync(Booking booking)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Đã thu tiền",
            $"Xác nhận đã thu {booking.TotalPrice:N0} đ tiền mặt của {booking.CustomerName}?", "Xác nhận", "Không");
        if (!yes) return;

        var error = await _owner.MarkBookingPaymentAsync(booking.Id, "cash-received");
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
            return;
        }
        await LoadAsync();
    }

    [RelayCommand]
    private async Task MarkRefundedAsync(Booking booking)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Đã hoàn tiền",
            $"Xác nhận bạn đã hoàn {booking.TotalPrice:N0} đ cho {booking.CustomerName}?", "Xác nhận", "Không");
        if (!yes) return;

        var error = await _owner.MarkBookingPaymentAsync(booking.Id, "refunded");
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
            return;
        }
        await LoadAsync();
    }
}