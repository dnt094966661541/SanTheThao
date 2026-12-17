using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class AdminWithdrawalsViewModel : ObservableObject
{
    private readonly IWalletService _svc;

    public AdminWithdrawalsViewModel(IWalletService svc)
    {
        _svc = svc;
    }

    public ObservableCollection<WithdrawalItem> Items { get; } = new();

    [ObservableProperty] private string summaryText = "";
    [ObservableProperty] private bool isRefreshing;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var d = await _svc.GetAdminAsync();
            if (d == null) return;

            SummaryText = $"{d.PendingCount} yêu cầu chờ chuyển · Phí nền tảng đã thu: {d.PlatformFees:N0} đ";
            Items.Clear();
            foreach (var i in d.Items) Items.Add(i);
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được danh sách rút tiền.", "OK");
        }
        IsRefreshing = false;
    }

    // Mã VietQR đúng số tiền và tài khoản của chủ sân để quét bằng app ngân hàng
    [RelayCommand]
    private async Task ShowQrAsync(WithdrawalItem item)
    {
        var bank = VietQr.Banks.FirstOrDefault(b => b.Name == item.BankName);
        if (bank == null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa tạo được mã",
                "Ngân hàng này không có trong danh sách, bạn hãy chuyển khoản thủ công.", "OK");
            return;
        }

        var memo = $"STT RUT {item.Id}";
        var payload = VietQr.BuildPayload(bank.Bin, item.AccountNumber, (long)item.Amount, memo);

        await Shell.Current.GoToAsync("SplitQr", new Dictionary<string, object>
        {
            ["info"] = new SplitQrInfo(item.AccountName, item.Amount, item.BankName, item.AccountNumber,
                                       item.AccountName, memo, VietQr.Png(payload))
        });
    }

    [RelayCommand]
    private async Task PaidAsync(WithdrawalItem item)
    {
        var note = await Shell.Current.DisplayPromptAsync("Đã chuyển tiền",
            $"Xác nhận đã chuyển {item.Amount:N0} đ cho {item.OwnerName}. Ghi mã giao dịch (không bắt buộc):",
            "Xác nhận", "Hủy", maxLength: 100);
        if (note == null) return;

        await ActAsync(() => _svc.MarkPaidAsync(item.Id, note));
    }

    [RelayCommand]
    private async Task RejectAsync(WithdrawalItem item)
    {
        var note = await Shell.Current.DisplayPromptAsync("Từ chối yêu cầu",
            "Lý do từ chối (chủ sân sẽ thấy, tiền được hoàn vào ví):", "Từ chối", "Hủy", maxLength: 150);
        if (string.IsNullOrWhiteSpace(note)) return;

        await ActAsync(() => _svc.RejectAsync(item.Id, note));
    }

    private async Task ActAsync(Func<Task<string?>> action)
    {
        var error = await action();
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
            return;
        }
        await LoadAsync();
    }
}