using AndroidX.Camera.Core.Impl;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntelliJ.Lang.Annotations;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(Identifier), "identifier")]
public partial class ForgotPasswordViewModel : ObservableObject
{
    private readonly IAuthService _auth;
    private IDispatcherTimer? _timer;
    private OtpSent? _sent;

    public ForgotPasswordViewModel(IAuthService auth)
    {
        _auth = auth;
    }

    public List<string> ChannelOptions { get; } = new() { "Email", "Tin nhắn (SMS)" };

    [ObservableProperty] private string identifier = "";
    [ObservableProperty] private int channelIndex;
    [ObservableProperty] private string code = "";
    [ObservableProperty] private string newPassword = "";
    [ObservableProperty] private string confirmPassword = "";
    [ObservableProperty] private string errorText = "";
    [ObservableProperty] private string infoText = "";
    [ObservableProperty] private string devMessage = "";
    [ObservableProperty] private bool hasDevMessage;
    [ObservableProperty] private bool isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStepOne))]
    private bool isStepTwo;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HidePassword))]
    [NotifyPropertyChangedFor(nameof(EyeText))]
    private bool showPassword;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanResend))]
    [NotifyPropertyChangedFor(nameof(ResendText))]
    private int secondsLeft;

    public bool IsStepOne => !IsStepTwo;
    public bool HidePassword => !ShowPassword;
    public string EyeText => ShowPassword ? "🙈" : "👁";
    public bool CanResend => SecondsLeft <= 0;
    public string ResendText => SecondsLeft > 0 ? $"Gửi lại mã sau {SecondsLeft} giây" : "Gửi lại mã";
    public string OtherChannelText => _sent?.Channel == "sms" ? "Nhận mã qua email" : "Nhận mã qua tin nhắn";

    private string Channel => ChannelIndex == 1 ? "sms" : "email";

    [RelayCommand]
    private void TogglePassword() => ShowPassword = !ShowPassword;

    [RelayCommand]
    private async Task SendCodeAsync()
    {
        ErrorText = "";
        var id = Identifier.Trim();
        if (id == "")
        {
            ErrorText = "Bạn hãy nhập email hoặc số điện thoại.";
            return;
        }
        await RequestAsync(id, Channel);
    }

    [RelayCommand]
    private Task ResendAsync() => RequestAsync(_sent?.Identifier ?? Identifier.Trim(), _sent?.Channel ?? Channel);

    [RelayCommand]
    private Task SwitchChannelAsync() =>
        RequestAsync(_sent?.Identifier ?? Identifier.Trim(), _sent?.Channel == "sms" ? "email" : "sms");

    [RelayCommand]
    private void BackToStepOne()
    {
        Stop();
        IsStepTwo = false;
        ErrorText = "";
    }

    private async Task RequestAsync(string id, string channel)
    {
        ErrorText = "";
        if (IsStepTwo && SecondsLeft > 0) return;

        IsBusy = true;
        var (error, sent) = await _auth.SendOtpAsync(id, channel);
        IsBusy = false;

        if (error != null)
        {
            ErrorText = error;
            return;
        }

        _sent = sent;
        var way = sent!.Channel == "sms" ? "tin nhắn" : "email";
        InfoText = $"Mã gồm 6 số đã được gửi bằng {way} đến {sent.Destination}." +
                   (sent.Channel == "email" ? " Nếu chưa thấy, bạn kiểm tra cả mục Thư rác." : "");
        DevMessage = sent.DevMessage ?? "";
        HasDevMessage = !string.IsNullOrEmpty(DevMessage);
        OnPropertyChanged(nameof(OtherChannelText));

        Code = "";
        IsStepTwo = true;
        StartCountdown(60);
    }

    private void StartCountdown(int seconds)
    {
        SecondsLeft = seconds;
        _timer?.Stop();

        _timer = Application.Current?.Dispatcher.CreateTimer();
        if (_timer == null) return;

        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) =>
        {
            SecondsLeft--;
            if (SecondsLeft <= 0) _timer?.Stop();
        };
        _timer.Start();
    }

    public void Stop() => _timer?.Stop();

    [RelayCommand]
    private async Task ResetAsync()
    {
        ErrorText = "";
        if (_sent == null) return;

        var digits = new string(Code.Where(char.IsDigit).ToArray());
        if (digits.Length != 6) { ErrorText = "Bạn hãy nhập mã gồm 6 số."; return; }
        if (NewPassword.Length < 6) { ErrorText = "Mật khẩu mới cần ít nhất 6 ký tự."; return; }
        if (NewPassword != ConfirmPassword) { ErrorText = "Hai ô mật khẩu mới chưa giống nhau."; return; }

        IsBusy = true;
        var error = await _auth.ResetPasswordAsync(_sent.Identifier, digits, NewPassword);
        IsBusy = false;

        if (error != null)
        {
            ErrorText = error;
            return;
        }

        Stop();
        await Shell.Current.DisplayAlertAsync("Đã đổi mật khẩu", "Bạn hãy đăng nhập bằng mật khẩu mới.", "OK");
        await Shell.Current.GoToAsync("..");
    }
}