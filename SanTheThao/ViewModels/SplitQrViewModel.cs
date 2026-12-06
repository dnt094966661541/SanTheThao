using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using static Android.Icu.Text.IDNA;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(Info), "info")]
public partial class SplitQrViewModel : ObservableObject
{
    [ObservableProperty] private SplitQrInfo? info;
    [ObservableProperty] private ImageSource? qrImage;
    [ObservableProperty] private string titleText = "";
    [ObservableProperty] private string amountText = "";
    [ObservableProperty] private string detailText = "";

    partial void OnInfoChanged(SplitQrInfo? value)
    {
        if (value == null) return;

        var png = value.Png;
        QrImage = ImageSource.FromStream(() => new MemoryStream(png));
        TitleText = $"Chuyển khoản cho người đặt sân · {value.MemberName}";
        AmountText = $"{value.Amount:N0} đ";
        DetailText = $"{value.BankName} · {value.Account}"
                     + (string.IsNullOrWhiteSpace(value.AccountName) ? "" : $"\n{value.AccountName}")
                     + $"\nNội dung: {value.Memo}";
    }

    [RelayCommand]
    private async Task ShareAsync()
    {
        if (Info == null) return;

        var path = Path.Combine(FileSystem.CacheDirectory, $"vietqr-{Guid.NewGuid():N}.png");
        await File.WriteAllBytesAsync(path, Info.Png);
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Mã VietQR chia tiền sân",
            File = new ShareFile(path)
        });
    }
}