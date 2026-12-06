using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(Booking), "booking")]
public partial class PaymentViewModel : ObservableObject
{
    private readonly IPaymentService _pay;
    private readonly IBookingService _bookings;
    private IDispatcherTimer? _timer;
    private DateTime _expires = DateTime.MaxValue;   // tính theo đồng hồ của máy, không phụ thuộc đồng hồ máy chủ
    private int _session = Session.Version;
    private bool _opened;
    private bool _finished;
    private bool _checking;
    private int _tick;

    public PaymentViewModel(IPaymentService pay, IBookingService bookings)
    {
        _pay = pay;
        _bookings = bookings;
    }

    [ObservableProperty] private Booking? booking;
    [ObservableProperty] private string countdownText = "";
    [ObservableProperty] private string statusText = "";
    [ObservableProperty] private string errorText = "";
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool canPay = true;

    partial void OnBookingChanged(Booking? value)
    {
        if (value != null) _ = InitAsync();
    }

    private async Task InitAsync()
    {
        var state = await _pay.GetStateAsync(Booking!.Id);
        if (state != null)
        {
            _expires = DateTime.Now.AddSeconds(state.SecondsLeft);
            if (await HandleAsync(state)) return;
        }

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
            if ((_opened || !CanPay) && _tick % 3 == 0)
                await CheckAsync();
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

    // Trả về true nếu đơn đã có kết quả cuối cùng (đã thanh toán hoặc đã đóng)
    private async Task<bool> HandleAsync(PaymentState state)
    {
        if (_finished) return true;

        if (state.Status == "Đã đặt")
        {
            _finished = true;
            Stop();
            await Shell.Current.DisplayAlertAsync("Thanh toán thành công",
                "Đơn đặt sân của bạn đã được xác nhận.", "OK");
            await AppShell.GoToTabAsync("HistoryPage");
            return true;
        }

        if (state.Status is "Hết hạn" or "Đã hủy")
        {
            _finished = true;
            Stop();
            await Shell.Current.DisplayAlertAsync("Đơn đã đóng",
                "Đơn này đã hết thời gian giữ chỗ hoặc đã bị hủy. Bạn hãy đặt lại.", "OK");
            await AppShell.GoToTabAsync("HomePage");
            return true;
        }

        _expires = DateTime.Now.AddSeconds(state.SecondsLeft);   // đồng bộ lại với máy chủ
        return false;
    }

    private async Task<bool> CheckAsync()
    {
        if (_session != Session.Version) { Stop(); return false; }
        if (_checking || Booking == null) return false;
        _checking = true;
        try
        {
            var state = await _pay.GetStateAsync(Booking.Id);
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
        if (Booking == null || IsBusy) return;

        ErrorText = "";
        IsBusy = true;
        var (error, url) = await _pay.CreateVnPayAsync(Booking.Id);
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
        var finished = await CheckAsync();
        if (!finished)
            StatusText = "Chưa nhận được kết quả. Nếu bạn vừa thanh toán, hãy đợi vài giây rồi bấm lại.";
    }

    [RelayCommand]
    private Task LaterAsync()
    {
        Stop();
        return AppShell.GoToTabAsync("HistoryPage");   // đơn vẫn được giữ chỗ, thanh toán tiếp ở tab Lịch sử
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (Booking == null) return;

        var yes = await Shell.Current.DisplayAlertAsync("Hủy đơn",
            "Hủy đơn này và nhả giờ đã giữ?", "Hủy đơn", "Không");
        if (!yes) return;

        try
        {
            await _bookings.CancelAsync(Booking.Id);
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Chưa hủy được", "Bạn thử lại sau.", "OK");
            return;
        }

        _finished = true;
        Stop();
        await AppShell.GoToTabAsync("HomePage");
    }
}