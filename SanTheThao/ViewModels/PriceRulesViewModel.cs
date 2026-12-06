using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(VenueId), "id")]
[QueryProperty(nameof(VenueName), "name")]
public partial class PriceRulesViewModel : ObservableObject
{
    private readonly IScheduleService _svc;

    public PriceRulesViewModel(IScheduleService svc)
    {
        _svc = svc;
    }

    public string VenueId { get; set; } = "";
    public string VenueName { get; set; } = "";

    public List<string> KindOptions { get; } = new() { "Giảm giá", "Tăng giá" };
    public List<string> DayOptions { get; } = new() { "Mọi ngày", "Ngày thường (T2-T6)", "Cuối tuần (T7, CN)" };
    public List<string> Hours { get; } = Enumerable.Range(6, 17).Select(h => $"{h:00}:00").ToList();   // 06:00 đến 22:00
    public ObservableCollection<PriceRuleItem> Rules { get; } = new();

    [ObservableProperty] private string ruleName = "Giờ vắng";
    [ObservableProperty] private int kindIndex;
    [ObservableProperty] private string percentText = "20";
    [ObservableProperty] private int dayIndex = 1;
    [ObservableProperty] private int fromIndex = 3;      // 09:00
    [ObservableProperty] private int toIndex = 10;       // 16:00
    [ObservableProperty] private bool useDates;
    [ObservableProperty] private DateTime dateFrom = DateTime.Today;
    [ObservableProperty] private DateTime dateTo = DateTime.Today.AddDays(7);
    [ObservableProperty] private string errorText = "";

    private int Id => int.TryParse(VenueId, out var id) ? id : 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var list = await _svc.GetRulesAsync(Id);
            Rules.Clear();
            foreach (var r in list) Rules.Add(r);
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được quy tắc giá.", "OK");
        }
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        ErrorText = "";
        var digits = new string(PercentText.Where(char.IsDigit).ToArray());
        if (!int.TryParse(digits, out var percent) || percent < 1)
        {
            ErrorText = "Bạn hãy nhập phần trăm lớn hơn 0.";
            return;
        }

        var days = DayIndex switch { 1 => "weekday", 2 => "weekend", _ => "all" };
        var error = await _svc.AddRuleAsync(Id, RuleName.Trim(), KindIndex == 0 ? -percent : percent, days,
            6 + FromIndex, 6 + ToIndex, UseDates ? DateFrom : null, UseDates ? DateTo : null);
        if (error != null)
        {
            ErrorText = error;
            return;
        }
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ToggleAsync(PriceRuleItem rule)
    {
        await _svc.ToggleRuleAsync(Id, rule.Id);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteAsync(PriceRuleItem rule)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Xóa quy tắc", $"Xóa \"{rule.Name}\"?", "Xóa", "Không");
        if (!yes) return;
        await _svc.DeleteRuleAsync(Id, rule.Id);
        await LoadAsync();
    }
}