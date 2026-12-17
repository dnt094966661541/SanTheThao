using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class WithdrawViewModel : ObservableObject
{
    private readonly IWalletService _svc;
    private decimal _balance;
    private decimal _min = 100000;
    private bool _loaded;

    public WithdrawViewModel(IWalletService svc)
    {
        _svc = svc;
    }

    public List<string> BankNames { get; } = VietQr.Banks.Select(b => b.Name).ToList();

    [ObservableProperty] private string amountText = "";
    [ObservableProperty] private int bankIndex = Math.Clamp(Preferences.Default.Get("wd_bank", 0), 0, VietQr.Banks.Count - 1);
    [ObservableProperty] private string accountNumber = Preferences.Default.Get("wd_account", "");
    [ObservableProperty] private string accountName = Preferences.Default.Get("wd_name", "");
    [ObservableProperty] private string infoText = "";
    [ObservableProperty] private string errorText = "";

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (_loaded) return;
        try
        {
            var w = await _svc.GetAsync();
            if (w == null) return;
            _loaded = true;
            _balance = w.Balance;
            _min = w.MinWithdraw;
            InfoText = $"Số dư {w.Balance:N0} đ · rút tối thiểu {w.MinWithdraw:N0} đ";
        }
        catch (Exception)
        {
            ErrorText = "Không kết nối được máy chủ.";
        }
    }

    [RelayCommand]
    private void UseMax() => AmountText = Math.Max(0, Math.Floor(_balance)).ToString("0");

    [RelayCommand]
    private async Task SubmitAsync()
    {
        ErrorText = "";

        var digits = new string((AmountText ?? "").Where(char.IsDigit).ToArray());
        if (!decimal.TryParse(digits, out var amount) || amount <= 0)
        {
            ErrorText = "Bạn hãy nhập số tiền cần rút.";
            return;
        }
        if (amount < _min) { ErrorText = $"Số tiền rút tối thiểu là {_min:N0} đ."; return; }
        if (amount > _balance) { ErrorText = $"Số dư không đủ, bạn rút được tối đa {Math.Max(0, _balance):N0} đ."; return; }

        var account = new string((AccountNumber ?? "").Where(char.IsDigit).ToArray());
        if (account.Length is < 6 or > 19) { ErrorText = "Số tài khoản gồm 6 đến 19 chữ số."; return; }

        var holder = VietQr.Ascii(AccountName ?? "").ToUpperInvariant();
        if (holder.Length < 3) { ErrorText = "Bạn hãy nhập tên chủ tài khoản."; return; }

        var bank = VietQr.Banks[Math.Clamp(BankIndex, 0, VietQr.Banks.Count - 1)].Name;

        var yes = await Shell.Current.DisplayAlertAsync("Xác nhận rút tiền",
            $"Rút {amount:N0} đ về\n{bank} · {account}\n{holder}\n\nQuản trị viên sẽ chuyển khoản cho bạn.", "Gửi yêu cầu", "Xem lại");
        if (!yes) return;

        var error = await _svc.WithdrawAsync(amount, bank, account, holder);
        if (error != null)
        {
            ErrorText = error;
            return;
        }

        Preferences.Default.Set("wd_bank", BankIndex);
        Preferences.Default.Set("wd_account", account);
        Preferences.Default.Set("wd_name", AccountName ?? "");

        await Shell.Current.DisplayAlertAsync("Đã gửi yêu cầu", "Tiền đã được giữ lại trong yêu cầu. Bạn sẽ nhận thông báo khi quản trị viên chuyển tiền.", "OK");
        await Shell.Current.GoToAsync("..");
    }
}