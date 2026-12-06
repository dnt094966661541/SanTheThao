using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class OwnerInsightsViewModel : ObservableObject
{
    private readonly IOwnerService _owner;
    private readonly IScheduleService _schedule;

    public OwnerInsightsViewModel(IOwnerService owner, IScheduleService schedule)
    {
        _owner = owner;
        _schedule = schedule;
    }

    public ObservableCollection<InsightItem> Items { get; } = new();

    [ObservableProperty] private bool isRefreshing;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var list = await _owner.GetInsightsAsync();
            Items.Clear();
            foreach (var i in list) Items.Add(i);
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được gợi ý. Bạn kiểm tra API đã chạy chưa.", "OK");
        }
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await LoadAsync();
        IsRefreshing = false;
    }

    [RelayCommand]
    private async Task ApplyAsync(InsightItem item)
    {
        var yes = await Shell.Current.DisplayAlertAsync(item.ApplyText, item.Title + "\n\n" + item.Detail, "Áp dụng", "Không");
        if (!yes) return;

        string? error;
        if (item.Kind == "promo")
        {
            var promo = new Promotion
            {
                Code = "QUAYLAI" + Random.Shared.Next(100, 1000),
                Description = $"Giảm {item.Percent}% mời khách quay lại",
                PercentOff = item.Percent,
                MaxDiscount = 50000,
                MinTotal = 0,
                UsageLimit = 50,
                ValidFrom = DateTime.Today,
                ValidTo = DateTime.Today.AddDays(14),
                VenueId = null
            };
            error = await _owner.CreatePromotionAsync(promo);
            if (error == null)
                await Shell.Current.DisplayAlertAsync("Đã tạo mã", $"Mã {promo.Code}, dùng đến {promo.ValidTo:dd/MM/yyyy}. Bạn gửi mã này cho khách quen.", "OK");
        }
        else
        {
            error = await _schedule.AddRuleAsync(item.VenueId ?? 0, item.Percent < 0 ? "Giờ vắng" : "Giờ đông",
                item.Percent, item.Days ?? "all", item.FromHour, item.ToHour, null, null);
            if (error == null)
                await Shell.Current.DisplayAlertAsync("Đã tạo quy tắc", "Bạn xem hoặc sửa ở mục Giá linh hoạt của sân.", "OK");
        }

        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
            return;
        }
        Items.Remove(item);
    }

    [RelayCommand]
    private void Dismiss(InsightItem item) => Items.Remove(item);
}