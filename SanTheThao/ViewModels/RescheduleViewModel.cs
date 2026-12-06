using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(Booking), "booking")]
public partial class RescheduleViewModel : ObservableObject
{
    private readonly IScheduleService _svc;

    public RescheduleViewModel(IScheduleService svc)
    {
        _svc = svc;
    }

    public DateTime MinDate => DateTime.Today;
    public DateTime MaxDate => DateTime.Today.AddDays(30);
    public ObservableCollection<TimeSlot> Slots { get; } = new();

    [ObservableProperty] private Booking? booking;
    [ObservableProperty] private DateTime date = DateTime.Today;
    [ObservableProperty] private int needCount;
    [ObservableProperty] private string infoText = "";
    [ObservableProperty] private string errorText = "";

    partial void OnBookingChanged(Booking? value)
    {
        if (value == null) return;
        NeedCount = value.Hours.Count;
        Date = value.Date.Date < DateTime.Today ? DateTime.Today : value.Date.Date;
        _ = LoadAsync();
    }

    partial void OnDateChanged(DateTime value) => _ = LoadAsync();

    private async Task LoadAsync()
    {
        if (Booking == null) return;

        List<HourInfo> hours;
        try { hours = await _svc.GetHoursAsync(Booking.VenueId, Date); }
        catch (Exception) { hours = new(); }

        Slots.Clear();
        foreach (var h in hours)
        {
            // Giờ của chính đơn này (cùng ngày) vẫn hiện là đã đặt, bạn chọn giờ khác hoặc ngày khác
            var isPast = Date.Date.AddHours(h.Hour + 1) <= DateTime.Now;
            Slots.Add(new TimeSlot
            {
                Hour = h.Hour,
                Price = h.Price,
                Note = h.Closed ? "Đóng cửa" : "",
                IsBooked = h.Booked || h.Closed || isPast
            });
        }
        UpdateInfo();
    }

    private void UpdateInfo() =>
        InfoText = $"Đã chọn {Slots.Count(s => s.IsSelected)}/{NeedCount} khung giờ";

    [RelayCommand]
    private void ToggleSlot(TimeSlot slot)
    {
        if (slot.IsBooked) return;
        if (!slot.IsSelected && Slots.Count(s => s.IsSelected) >= NeedCount) return;
        slot.IsSelected = !slot.IsSelected;
        UpdateInfo();
    }

    [RelayCommand]
    private async Task ConfirmAsync()
    {
        ErrorText = "";
        if (Booking == null) return;

        var chosen = Slots.Where(s => s.IsSelected).Select(s => s.Hour).ToList();
        if (chosen.Count != NeedCount)
        {
            ErrorText = $"Bạn cần chọn đúng {NeedCount} khung giờ.";
            return;
        }

        var error = await _svc.RescheduleAsync(Booking.Id, Date, chosen);
        if (error != null)
        {
            ErrorText = error;
            await LoadAsync();
            return;
        }

        await Shell.Current.DisplayAlertAsync("Đã đổi lịch", "Đơn của bạn đã chuyển sang giờ mới.", "OK");
        await AppShell.GoToTabAsync("HistoryPage");
    }
}