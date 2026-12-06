using Android.Graphics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntelliJ.Lang.Annotations;
using SanTheThao.Models;
using SanTheThao.Services;
using static Android.Icu.Text.IDNA;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(Info), "info")]
public partial class SessionPayViewModel : ObservableObject
{
    private readonly ISessionService _svc;
    private readonly int _session = Session.Version;
    private IDispatcherTimer? _timer;
    private DateTime _expires = DateTime.MaxValue;   // tính theo đồng hồ của máy
    private bool _opened;
    private bool _finished;
    private bool _checking;
    private int _tick;

    public SessionPayViewModel(ISessionService svc)
    {
        _svc = svc;
    }

    [ObservableProperty] private SessionPayInfo? info;
    [ObservableProperty] private string titleText = "";
    [ObservableProperty] private string amountText = "";
    [ObservableProperty] private string countdownText = "";
    [ObservableProperty] private string statusText = "";
    [ObservableProperty] private string errorText = "";
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool canPay = true;

    partial void OnInfoChanged(SessionPayInfo? value)
    {
        if (value == null) return;
        TitleText = value.Title;
        AmountText = $"{value.Amount:N0} đ";
        _expires = DateTime.Now.AddSeconds(value.HoldSeconds);
        UpdateCountdown();
        StartTimer();
    }

    private void StartTimer()
    {
        _timer?.Stop();
        var timer = Application.Current?.Dispatcher.CreateTimer();
        if (timer == null) return;

        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += async (_, _) =>
        {
            if (_session != Session.Version) { Stop(); return; }
            UpdateCountdown();
            _tick++;
            if ((_opened || !CanPay) && _tick % 3 == 0) await CheckAsync();
        };
        timer.Start();
        _timer = timer;
    }

    public void Stop() => _timer?.Stop();

    private void UpdateCountdown()
    {
        var left = _expires - DateTime.Now;
        if (left <= TimeSpan.Zero)
        {
            CountdownText = "Đã hết thời gian giữ chỗ";
            CanPay = false;
            return;
        }
        CountdownText = $"Giữ chỗ còn {(int)left.TotalMinutes:00}:{left.Seconds:00}";
        CanPay = true;
    }

    // Trả về true nếu đã có kết quả cuối cùng
    private async Task<bool> HandleAsync(SessionState s)
    {
        if (_finished) return true;

        if (s.Status == "Đã đóng")
        {
            _finished = true;
            Stop();
            var msg = s.SessionStatus == "Đã đặt"
                ? "Đủ người rồi! Sân đã được đặt cho buổi chơi."
                : "Bạn đã đóng tiền và được giữ chỗ. Đủ người thì sân được đặt, chưa đủ trước hạn thì bạn được hoàn tiền.";
            await Shell.Current.DisplayAlertAsync("Đã đóng tiền", msg, "OK");
            await Shell.Current.GoToAsync("..");
            return true;
        }

        if (s.Status == "Hết hạn" || s.Status == "Đã rút" || s.Status == "Cần hoàn tiền"
            || s.Status == "Đã hoàn tiền" || s.SessionStatus == "Đã hủy")
        {
            _finished = true;
            Stop();
            await Shell.Current.DisplayAlertAsync("Lịch chơi đã đóng",
                s.Status == "Cần hoàn tiền"
                    ? "Lịch chơi không còn nhận người, khoản của bạn sẽ được hoàn lại."
                    : "Lịch chơi này đã hủy hoặc bạn đã hết thời gian giữ chỗ.", "OK");
            await Shell.Current.GoToAsync("..");
            return true;
        }

        _expires = DateTime.Now.AddSeconds(s.SecondsLeft);   // đồng bộ lại với máy chủ
        return false;
    }

    private async Task<bool> CheckAsync()
    {
        if (_checking || Info == null) return false;
        if (_session != Session.Version) { Stop(); return false; }

        _checking = true;
        try
        {
            var state = await _svc.GetStateAsync(Info.MemberId);
            return state != null && await HandleAsync(state);
        }
        finally
        {
            _checking = false;
        }
    }

    [RelayCommand]
    private async Task PayAsync()
    {
        if (Info == null || IsBusy) return;

        ErrorText = "";
        IsBusy = true;
        var (error, url) = await _svc.CreatePaymentAsync(Info.MemberId);
        IsBusy = false;

        if (error != null)
        {
            ErrorText = error;
            return;
        }

        try
        {
            await Launcher.Default.OpenAsync(new Uri(url!.Url));
        }
        catch (Exception)
        {
            ErrorText = "Không mở được trình duyệt để thanh toán.";
            return;
        }

        _opened = true;
        StatusText = "Đang chờ kết quả. Thanh toán xong, bạn quay lại ứng dụng này.";
    }

    [RelayCommand]
    private async Task CheckNowAsync()
    {
        StatusText = "Đang kiểm tra...";
        if (!await CheckAsync())
            StatusText = "Chưa nhận được kết quả. Nếu bạn vừa thanh toán, hãy đợi vài giây rồi bấm lại.";
    }

    [RelayCommand]
    private async Task LaterAsync()
    {
        Stop();
        await Shell.Current.GoToAsync("..");   // chỗ vẫn được giữ đến hết thời gian, đóng tiếp ở trang nhóm
    }

    [RelayCommand]
    private async Task WithdrawAsync()
    {
        if (Info == null) return;
        var yes = await Shell.Current.DisplayAlertAsync("Bỏ giữ chỗ", "Bỏ giữ chỗ và không tham gia lịch chơi này?", "Bỏ giữ chỗ", "Không");
        if (!yes) return;

        var error = await _svc.WithdrawAsync(Info.SessionId);
        if (error != null)
        {
            ErrorText = error;
            return;
        }
        _finished = true;
        Stop();
        await Shell.Current.GoToAsync("..");
    }
}