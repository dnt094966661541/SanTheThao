using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class AdminRefundsViewModel : ObservableObject
{
    private readonly ISessionService _svc;

    public AdminRefundsViewModel(ISessionService svc)
    {
        _svc = svc;
    }

    public ObservableCollection<RefundItem> Items { get; } = new();

    [ObservableProperty] private bool isRefreshing;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var list = await _svc.GetRefundsAsync();
            Items.Clear();
            foreach (var i in list) Items.Add(i);
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được danh sách hoàn tiền.", "OK");
        }
        IsRefreshing = false;
    }

    [RelayCommand]
    private async Task DoneAsync(RefundItem item)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Đã hoàn tiền",
            $"Xác nhận đã hoàn {item.Amount:N0} đ cho {item.UserName}?", "Xác nhận", "Không");
        if (!yes) return;

        var error = await _svc.MarkRefundedAsync(item.MemberId);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
            return;
        }
        await LoadAsync();
    }
}