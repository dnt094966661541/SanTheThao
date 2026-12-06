using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class ProfileViewModel : ObservableObject
{
    private readonly IAuthService _auth;
    private readonly ICustomerService _customer;
    private readonly INotificationService _notifications;

    public ProfileViewModel(IAuthService auth, ICustomerService customer, INotificationService notifications)
    {
        _auth = auth;
        _customer = customer;
        _notifications = notifications;
    }

    [ObservableProperty] private string fullName = "";
    [ObservableProperty] private string email = "";
    [ObservableProperty] private string roleText = "";
    [ObservableProperty] private string initial = "?";

    [ObservableProperty] private bool showOwnerSection;
    [ObservableProperty] private string applicationText = "";
    [ObservableProperty] private bool showApply;
    [ObservableProperty] private bool showRefresh;

    [ObservableProperty]
    private bool remindersEnabled = Preferences.Default.Get("reminders_enabled", true);

    partial void OnRemindersEnabledChanged(bool value)
    {
        Preferences.Default.Set("reminders_enabled", value);
        _ = _notifications.SyncRemindersAsync();
    }

    // ----- Giao diện sáng/tối -----
    public List<string> ThemeOptions { get; } = new() { "Sáng", "Tối", "Theo hệ thống" };

    [ObservableProperty]
    private int themeIndex = ThemeManager.Current switch { "dark" => 1, "system" => 2, _ => 0 };

    partial void OnThemeIndexChanged(int value) =>
        ThemeManager.Save(value switch { 1 => "dark", 2 => "system", _ => "light" });

    // ----- Ảnh đại diện -----
    [ObservableProperty] private ImageSource? avatarSource;
    [ObservableProperty] private bool hasAvatar;

    public void Refresh()
    {
        var u = _auth.CurrentUser;
        FullName = u?.FullName ?? "";
        Email = u?.Email ?? "";
        RoleText = _auth.RoleText;
        var last = (u?.FullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        Initial = string.IsNullOrEmpty(last) ? "?" : last[..1].ToUpper();
        ShowOwnerSection = u?.Role == "Customer";

        var avatar = u?.AvatarUrl;
        HasAvatar = !string.IsNullOrEmpty(avatar);
        AvatarSource = HasAvatar ? ImageSource.FromUri(new Uri(ApiConfig.BaseUrl + avatar)) : null;
    }

    // Chỉ khách hàng mới thấy mục "Bạn có sân thể thao?"
    [RelayCommand]
    private async Task LoadApplicationAsync()
    {
        ShowApply = false;
        ShowRefresh = false;
        ApplicationText = "";
        if (!ShowOwnerSection) return;

        try
        {
            var app = await _customer.GetMyApplicationAsync();
            switch (app?.Status)
            {
                case "Chờ duyệt":
                    ApplicationText = "Hồ sơ của bạn đang chờ quản trị viên duyệt.";
                    break;
                case "Đã duyệt":
                    ApplicationText = "Hồ sơ đã được duyệt! Bấm nút bên dưới để dùng quyền chủ sân.";
                    ShowRefresh = true;
                    break;
                case "Từ chối":
                    ApplicationText = $"Hồ sơ chưa được duyệt. Lý do: {app.AdminNote}";
                    ShowApply = true;
                    break;
                default:
                    ApplicationText = "Đăng ký để đưa sân của bạn lên app và nhận khách đặt.";
                    ShowApply = true;
                    break;
            }
        }
        catch (Exception)
        {
            // Không tải được thì ẩn mục này, các chức năng khác vẫn dùng bình thường
        }
    }

    [RelayCommand]
    private Task ApplyAsync() => Shell.Current.GoToAsync("OwnerApply");

    [RelayCommand]
    private async Task RefreshRoleAsync()
    {
        var error = await _auth.RefreshAsync();
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa cập nhật được", error, "OK");
            return;
        }

        (Shell.Current as AppShell)?.ApplyRole(_auth.CurrentUser?.Role);
        Refresh();
        await LoadApplicationAsync();
        await Shell.Current.DisplayAlertAsync("Xong", "Bạn đã là chủ sân. Tab Quản lý đã sẵn sàng.", "OK");
    }

    [RelayCommand]
    private async Task EditNameAsync()
    {
        var name = await Shell.Current.DisplayPromptAsync(
            "Đổi họ tên", "Nhập họ tên mới", "Lưu", "Hủy", initialValue: FullName, maxLength: 100);
        if (string.IsNullOrWhiteSpace(name)) return;

        var error = await _auth.UpdateProfileAsync(name);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa đổi được", error, "OK");
            return;
        }
        Refresh();
    }

    [RelayCommand]
    private Task ChangePasswordAsync() => Shell.Current.GoToAsync("ChangePassword");

    [RelayCommand]
    private Task GoHistoryAsync() => Shell.Current.GoToAsync("//HistoryPage");

    [RelayCommand]
    private async Task LogoutAsync()
    {
        await _notifications.UnregisterPushAsync();   // hủy nhắc giờ và thông báo đẩy của tài khoản này
        _notifications.StopPolling();
        _auth.Logout();                               // xóa phiên đăng nhập
        AppShell.ResetToLogin();                      // đóng mọi trang, về màn đăng nhập
    }

    [RelayCommand]
    private Task GoLoyaltyAsync() => Shell.Current.GoToAsync("Loyalty");

    [RelayCommand]
    private Task GoRecurringAsync() => Shell.Current.GoToAsync("Recurring");

    [RelayCommand]
    private async Task ChangeAvatarAsync()
    {
        var options = HasAvatar
            ? new[] { "Chọn từ thư viện", "Chụp ảnh mới", "Xóa ảnh đại diện" }
            : new[] { "Chọn từ thư viện", "Chụp ảnh mới" };

        var choice = await Shell.Current.DisplayActionSheetAsync("Ảnh đại diện", "Hủy", null, options);
        if (string.IsNullOrEmpty(choice) || choice == "Hủy") return;

        string? error;
        if (choice == "Xóa ảnh đại diện")
        {
            error = await _auth.RemoveAvatarAsync();
        }
        else
        {
            try
            {
                FileResult? file = choice == "Chụp ảnh mới"
                    ? await MediaPicker.Default.CapturePhotoAsync()
                    : await MediaPicker.Default.PickPhotoAsync();
                if (file == null) return;

                await using var stream = await file.OpenReadAsync();
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);

                if (ms.Length > 8 * 1024 * 1024)
                {
                    await Shell.Current.DisplayAlertAsync("Ảnh quá lớn", "Ảnh tối đa 8 MB.", "OK");
                    return;
                }

                var type = Path.GetExtension(file.FileName).ToLowerInvariant() switch
                {
                    ".png" => "image/png",
                    ".webp" => "image/webp",
                    _ => "image/jpeg"
                };
                error = await _auth.UpdateAvatarAsync(ms.ToArray(), type);
            }
            catch (Exception)
            {
                error = "Không mở được ảnh. Bạn kiểm tra quyền camera hoặc thư viện ảnh.";
            }
        }

        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa đổi được", error, "OK");
            return;
        }
        Refresh();
    }
}