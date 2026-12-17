using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class WalletViewModel : ObservableObject
{
    private readonly IWalletService _svc;

    public WalletViewModel(IWalletService svc)
    {
        _svc = svc;
    }

    public ObservableCollection<WalletEntryItem> Entries { get; } = new();
    public ObservableCollection<WithdrawalItem> Withdrawals { get; } = new();

    [ObservableProperty] private string balanceText = "0 đ";
    [ObservableProperty] private string pendingText = "";
    [ObservableProperty] private string statsText = "";
    [ObservableProperty] private string feeNote = "";
    [ObservableProperty] private string hintText = "";
    [ObservableProperty] private bool canWithdraw;
    [ObservableProperty] private bool isRefreshing;
    [ObservableProperty] private bool hasHistory;
    [ObservableProperty] private bool hasEntries;
    [ObservableProperty] private Color balanceColor = Color.FromArgb("#1B8A3A");

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var w = await _svc.GetAsync();
            if (w == null) return;

            BalanceText = $"{w.Balance:N0} đ";
            BalanceColor = Color.FromArgb(w.Balance >= 0 ? "#1B8A3A" : "#D32F2F");
            PendingText = $"Chờ đối soát (đơn online chưa chơi): {w.PendingOnline:N0} đ";
            StatsText = $"Tổng thu online {w.TotalEarned:N0} đ · Phí nền tảng {w.TotalFees:N0} đ · Đã rút {w.TotalWithdrawn:N0} đ";
            FeeNote = $"Nền tảng thu {w.FeePercent:0.##}% mỗi đơn đặt sân đã chơi xong. Đơn thanh toán online được cộng vào ví sau khi chơi xong. " +
                      "Đơn tiền mặt bạn đã nhận trực tiếp, nên khoản phí được trừ vào ví.";

            CanWithdraw = !w.HasPendingRequest && w.Balance >= w.MinWithdraw;
            HintText = w.HasPendingRequest ? "Bạn đang có một yêu cầu rút tiền chờ duyệt."
                     : w.Balance < 0 ? $"Ví đang âm {Math.Abs(w.Balance):N0} đ do phí các đơn tiền mặt. Các đơn online sau này sẽ bù lại."
                     : w.Balance < w.MinWithdraw ? $"Cần tối thiểu {w.MinWithdraw:N0} đ để rút."
                     : "";

            Entries.Clear();
            foreach (var e in w.Entries) Entries.Add(e);
            HasEntries = Entries.Count > 0;

            Withdrawals.Clear();
            foreach (var x in w.Withdrawals) Withdrawals.Add(x);
            HasHistory = Withdrawals.Count > 0;
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được ví. Bạn kiểm tra API đã chạy chưa.", "OK");
        }
        IsRefreshing = false;
    }

    [RelayCommand]
    private Task WithdrawAsync() => Shell.Current.GoToAsync("Withdraw");

    [RelayCommand]
    private async Task CancelRequestAsync(WithdrawalItem item)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Hủy yêu cầu",
            $"Hủy yêu cầu rút {item.Amount:N0} đ? Tiền sẽ quay lại ví.", "Hủy yêu cầu", "Không");
        if (!yes) return;

        var error = await _svc.CancelWithdrawalAsync(item.Id);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa hủy được", error, "OK");
            return;
        }
        await LoadAsync();
    }
}