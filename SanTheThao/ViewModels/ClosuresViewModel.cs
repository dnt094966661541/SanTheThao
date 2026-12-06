using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(VenueId), "id")]
[QueryProperty(nameof(VenueName), "name")]
public partial class ClosuresViewModel : ObservableObject
{
    private readonly IScheduleService _svc;

    public ClosuresViewModel(IScheduleService svc)
    {
        _svc = svc;
    }

    public string VenueId { get; set; } = "";
    public string VenueName { get; set; } = "";

    public List<string> ReasonOptions { get; } = new() { "Mưa", "Bảo trì", "Khác" };
    public List<string> Hours { get; } = Enumerable.Range(6, 17).Select(h => $"{h:00}:00").ToList();
    public DateTime MinDate => DateTime.Today;
    public DateTime MaxDate => DateTime.Today.AddDays(90);
    public ObservableCollection<ClosureItem> Closures { get; } = new();

    [ObservableProperty] private DateTime date = DateTime.Today;
    [ObservableProperty] private int fromIndex;          // 06:00
    [ObservableProperty] private int toIndex = 16;       // 22:00
    [ObservableProperty] private int reasonIndex;
    [ObservableProperty] private string noteText = "";
    [ObservableProperty] private string errorText = "";

    private int Id => int.TryParse(VenueId, out var id) ? id : 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var list = await _svc.GetClosuresAsync(Id);
            Closures.Clear();
            foreach (var c in list) Closures.Add(c);
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được danh sách.", "OK");
        }
    }

    [RelayCommand]
    private async Task CloseAsync()
    {
        ErrorText = "";
        var from = 6 + FromIndex;
        var to = 6 + ToIndex;
        if (to <= from)
        {
            ErrorText = "Giờ kết thúc phải sau giờ bắt đầu.";
            return;
        }

        var yes = await Shell.Current.DisplayAlertAsync("Đóng sân",
            $"Đóng sân {VenueName} ngày {Date:dd/MM/yyyy}, {from:00}:00-{to:00}:00?\n\n" +
            "Khách đã đặt trong khung giờ này sẽ được báo, và được đổi lịch miễn phí hoặc hủy đơn (hoàn tiền).",
            "Đóng sân", "Không");
        if (!yes) return;

        var (error, affected) = await _svc.AddClosureAsync(Id, Date, from, to,
            ReasonOptions[Math.Clamp(ReasonIndex, 0, 2)], NoteText.Trim());
        if (error != null)
        {
            ErrorText = error;
            return;
        }

        NoteText = "";
        await Shell.Current.DisplayAlertAsync("Đã đóng sân",
            affected == 0 ? "Không có khách nào bị ảnh hưởng." : $"{affected} đơn bị ảnh hưởng đã được báo cho khách.", "OK");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ReopenAsync(ClosureItem item)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Mở lại sân",
            "Mở lại khung giờ này? Cảnh báo đổi lịch trên các đơn bị ảnh hưởng sẽ được gỡ.", "Mở lại", "Không");
        if (!yes) return;

        var error = await _svc.DeleteClosureAsync(Id, item.Id);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
            return;
        }
        await LoadAsync();
    }
}