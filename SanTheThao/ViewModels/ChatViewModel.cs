using AndroidX.Camera.Video;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(MatchId), "id")]
public partial class ChatViewModel : ObservableObject
{
    // Dấu hiệu máy chủ báo mình không còn trong nhóm
    private const string ForbiddenMarker = "Chỉ thành viên";

    private readonly ICommunityService _svc;
    private readonly IAuthService _auth;
    private readonly IAudioService _audio;
    private readonly int _session = Session.Version;
    private IDispatcherTimer? _timer;
    private ChatHubClient? _hub;
    private Guid _id;
    private int _lastId;
    private int _tick;
    private bool _busy;

    public ChatViewModel(ICommunityService svc, IAuthService auth, IAudioService audio)
    {
        _svc = svc;
        _auth = auth;
        _audio = audio;
    }

    public string MatchId { get; set; } = "";
    public ObservableCollection<ChatMessage> Messages { get; } = new();
    public ObservableCollection<ChatMessage> Pinned { get; } = new();

    // Trang lắng nghe sự kiện này để cuộn xuống tin mới nhất
    public event Action? ScrollToEnd;

    [ObservableProperty] private string titleText = "Trò chuyện";
    [ObservableProperty] private string infoText = "";
    [ObservableProperty] private string noticeText = "";
    [ObservableProperty] private string draft = "";
    [ObservableProperty] private string errorText = "";
    [ObservableProperty] private string myRole = "";
    [ObservableProperty] private string uploadText = "Đang gửi...";
    [ObservableProperty] private string recordText = "";
    [ObservableProperty] private bool isUploading;
    [ObservableProperty] private bool starredMode;
    [ObservableProperty] private bool hasPinned;
    [ObservableProperty] private bool showPinnedList;
    [ObservableProperty] private string pinnedPreview = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotRecording))]
    private bool isRecording;

    public bool IsNotRecording => !IsRecording;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CannotSend))]
    private bool canSend = true;

    public bool CannotSend => !CanSend;
    private bool IsManager => MyRole is "Owner" or "Deputy";

    public async Task StartAsync()
    {
        if (!Guid.TryParse(MatchId, out _id)) return;

        _lastId = 0;
        Messages.Clear();
        await RefreshAsync(true);

        await ConnectHubAsync();
        StartTimer();
    }

    public void Stop()
    {
        _timer?.Stop();
        StopPlaying();
        if (IsRecording)
        {
            _audio.CancelRecording();
            StopRecTimer();
            IsRecording = false;
        }
        _ = StopHubAsync();
    }

    private async Task ConnectHubAsync()
    {
        await StopHubAsync();

        var token = _auth.CurrentUser?.Token;
        if (string.IsNullOrEmpty(token)) return;

        var hub = new ChatHubClient(ApiConfig.BaseUrl, token, _id);
        hub.NewMessage += () => MainThread.BeginInvokeOnMainThread(async () => await RefreshAsync());
        hub.Changed += () => MainThread.BeginInvokeOnMainThread(async () => await RefreshAsync(true));

        if (await hub.StartAsync()) _hub = hub;
        else await hub.DisposeAsync();
    }

    private async Task StopHubAsync()
    {
        var hub = _hub;
        _hub = null;
        if (hub != null) await hub.DisposeAsync();
    }

    // Hỏi định kỳ làm phương án dự phòng: kết nối tốt thì chỉ cần làm mới đầy đủ mỗi 18 giây
    private void StartTimer()
    {
        _timer?.Stop();

        var timer = Application.Current?.Dispatcher.CreateTimer();
        if (timer == null) return;

        timer.Interval = TimeSpan.FromSeconds(3);
        timer.Tick += async (_, _) =>
        {
            if (_session != Session.Version) { Stop(); return; }
            _tick++;
            var full = _tick % 6 == 0;
            if (_hub?.IsConnected == true && !full) return;
            await RefreshAsync(full);
        };
        timer.Start();
        _timer = timer;
    }

    // full = true: lấy lại cả 100 tin gần nhất để cập nhật các tin đã đổi (thu hồi, ghim...)
    private async Task RefreshAsync(bool full = false)
    {
        if (_busy || StarredMode) return;
        _busy = true;
        try
        {
            var (error, state) = await _svc.GetChatAsync(_id, full ? 0 : _lastId);

            if (error != null)
            {
                if (error.Contains(ForbiddenMarker, StringComparison.OrdinalIgnoreCase))
                {
                    Stop();
                    await Shell.Current.DisplayAlertAsync("Không vào được", error, "OK");
                    await Shell.Current.GoToAsync("..");
                }
                else if (Messages.Count == 0)
                {
                    ErrorText = error;
                }
                return;   // lỗi mạng thoáng qua thì lần sau thử lại
            }
            if (state == null) return;

            ErrorText = "";
            TitleText = state.Title;
            InfoText = $"{state.ParticipantCount} người trong nhóm";
            CanSend = state.CanSend;
            MyRole = state.MyRole;

            Pinned.Clear();
            foreach (var p in state.Pinned) Pinned.Add(p);
            HasPinned = Pinned.Count > 0;
            PinnedPreview = BuildPinnedPreview();

            if (full)
            {
                // Bỏ các tin không còn trong kết quả (đã xóa với tôi, người gửi bị chặn...)
                var ids = state.Messages.Select(x => x.Id).ToHashSet();
                var minId = state.Messages.Count > 0 ? state.Messages.Min(x => x.Id) : int.MaxValue;
                foreach (var gone in Messages.Where(x => x.Id >= minId && !ids.Contains(x.Id)).ToList())
                    Messages.Remove(gone);
            }

            var added = false;
            foreach (var m in state.Messages)
            {
                var existing = Messages.FirstOrDefault(x => x.Id == m.Id);
                if (existing != null) { existing.UpdateFrom(m); continue; }

                Messages.Add(m);
                added = true;
            }
            if (Messages.Count > 0) _lastId = Math.Max(_lastId, Messages.Max(x => x.Id));
            if (added) ScrollToEnd?.Invoke();
        }
        finally
        {
            _busy = false;
        }
    }

    private string BuildPinnedPreview()
    {
        var first = Pinned.FirstOrDefault();
        if (first == null) return "";

        var text = first.PreviewText.Replace("\n", " · ");
        if (text.Length > 60) text = text[..60] + "…";
        return $"📌 {text}" + (Pinned.Count > 1 ? $"  (+{Pinned.Count - 1})" : "");
    }

    private void AddIfNew(ChatMessage? msg)
    {
        if (msg == null || Messages.Any(x => x.Id == msg.Id)) return;
        Messages.Add(msg);
        _lastId = Math.Max(_lastId, msg.Id);
        ScrollToEnd?.Invoke();
    }

    private async Task ReloadAllAsync()
    {
        _lastId = 0;
        Messages.Clear();
        await RefreshAsync(true);
    }

    private async Task ShowNoticeAsync(string text)
    {
        NoticeText = text;
        await Task.Delay(2000);
        if (NoticeText == text) NoticeText = "";
    }

    [RelayCommand]
    private async Task SendAsync()
    {
        var text = Draft.Trim();
        if (text == "" || !CanSend) return;

        if (StarredMode)
        {
            StarredMode = false;
            await ReloadAllAsync();
        }

        ErrorText = "";
        Draft = "";

        var (error, msg) = await _svc.SendChatAsync(_id, text);
        if (error != null)
        {
            ErrorText = error;
            Draft = text;   // trả lại nội dung để bạn gửi lại
            return;
        }
        AddIfNew(msg);
    }

    [RelayCommand]
    private async Task PickImageAsync()
    {
        if (!CanSend || IsUploading) return;
        ErrorText = "";

        try
        {
            var file = await MediaPicker.Default.PickPhotoAsync(new MediaPickerOptions { Title = "Chọn ảnh để gửi" });
            if (file == null) return;

            await using var stream = await file.OpenReadAsync();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);

            if (ms.Length > 8 * 1024 * 1024)
            {
                ErrorText = "Ảnh quá lớn, tối đa 8 MB.";
                return;
            }

            var type = Path.GetExtension(file.FileName).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg"
            };

            IsUploading = true;
            var (error, msg) = await _svc.SendChatImageAsync(_id, ms.ToArray(), type);
            IsUploading = false;

            if (error != null)
            {
                ErrorText = error;
                return;
            }
            AddIfNew(msg);
        }
        catch (Exception)
        {
            IsUploading = false;
            ErrorText = "Không mở được thư viện ảnh.";
        }
    }

    [RelayCommand]
    private async Task OpenImageAsync(ChatMessage message)
    {
        if (message.FullImageUrl == null) return;
        try { await Launcher.Default.OpenAsync(new Uri(message.FullImageUrl)); }
        catch (Exception) { }
    }

    [RelayCommand]
    private Task OpenGroupAsync() => Shell.Current.GoToAsync($"GroupDetail?id={_id}");

    [RelayCommand]
    private void TogglePinnedList() => ShowPinnedList = !ShowPinnedList;

    // Chạm vào tin đã ghim: thẻ lịch chơi thì mở trang nhóm, tin khác thì đọc đầy đủ
    [RelayCommand]
    private async Task OpenPinnedAsync(ChatMessage message)
    {
        if (message.SessionId != null)
            await Shell.Current.GoToAsync($"GroupDetail?id={_id}");
        else
            await Shell.Current.DisplayAlertAsync(message.UserName, message.HasText ? message.ShownText : message.PreviewText, "Đóng");
    }

    [RelayCommand]
    private async Task ToggleStarredAsync()
    {
        ErrorText = "";
        if (!StarredMode)
        {
            var (error, list) = await _svc.GetStarredAsync(_id);
            if (error != null) { ErrorText = error; return; }

            StarredMode = true;
            Messages.Clear();
            foreach (var m in list!) Messages.Add(m);
            InfoText = list!.Count == 0 ? "Bạn chưa đánh dấu tin nào" : $"⭐ {list.Count} tin nhắn quan trọng";
        }
        else
        {
            StarredMode = false;
            await ReloadAllAsync();
        }
    }

    // Dấu "⋯" bên cạnh mỗi tin
    [RelayCommand]
    private async Task MessageActionsAsync(ChatMessage m)
    {
        var options = new List<string>();
        if (!m.IsRecalled && !string.IsNullOrWhiteSpace(m.Text)) options.Add("Sao chép");
        if (!m.IsRecalled) options.Add(m.IsStarred ? "Bỏ đánh dấu quan trọng" : "Đánh dấu quan trọng");
        if (IsManager && !m.IsRecalled) options.Add(m.IsPinned ? "Bỏ ghim" : "Ghim tin nhắn");
        if (m.CanRecall) options.Add("Thu hồi");
        options.Add("Xóa với tôi");
        if (!m.IsMine && m.IsNormal && !m.IsRecalled)
        {
            options.Add("Báo cáo tin nhắn");
            options.Add("Chặn người này");
        }

        var choice = await Shell.Current.DisplayActionSheetAsync(
            m.IsNormal ? m.UserName : "Tin nhắn", "Hủy", null, options.ToArray());
        if (string.IsNullOrEmpty(choice) || choice == "Hủy") return;

        switch (choice)
        {
            case "Sao chép":
                await Clipboard.Default.SetTextAsync(m.Text);
                await ShowNoticeAsync("Đã sao chép");
                break;

            case "Đánh dấu quan trọng":
            case "Bỏ đánh dấu quan trọng":
                await StarAsync(m);
                break;

            case "Ghim tin nhắn":
            case "Bỏ ghim":
                await PinAsync(m);
                break;

            case "Thu hồi":
                await RecallAsync(m);
                break;

            case "Xóa với tôi":
                await HideAsync(m);
                break;

            case "Báo cáo tin nhắn":
                await ReportAsync(m);
                break;

            case "Chặn người này":
                await BlockAsync(m);
                break;
        }
    }

    private async Task StarAsync(ChatMessage m)
    {
        var star = !m.IsStarred;
        var error = await _svc.StarMessageAsync(_id, m.Id, star);
        if (error != null) { await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK"); return; }

        m.IsStarred = star;
        if (StarredMode && !star) Messages.Remove(m);
        await ShowNoticeAsync(star ? "Đã đánh dấu quan trọng" : "Đã bỏ đánh dấu");
    }

    private async Task PinAsync(ChatMessage m)
    {
        var error = await _svc.PinMessageAsync(_id, m.Id, !m.IsPinned);
        if (error != null) { await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK"); return; }
        await RefreshAsync(true);
    }

    private async Task RecallAsync(ChatMessage m)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Thu hồi tin nhắn",
            "Thu hồi tin nhắn này với mọi người trong nhóm?", "Thu hồi", "Không");
        if (!yes) return;

        var error = await _svc.RecallAsync(_id, m.Id);
        if (error != null) { await Shell.Current.DisplayAlertAsync("Chưa thu hồi được", error, "OK"); return; }
        await RefreshAsync(true);
    }

    private async Task HideAsync(ChatMessage m)
    {
        var error = await _svc.HideMessageAsync(_id, m.Id);
        if (error != null) { await Shell.Current.DisplayAlertAsync("Chưa xóa được", error, "OK"); return; }
        Messages.Remove(m);
    }

    private async Task ReportAsync(ChatMessage m)
    {
        var reason = await Shell.Current.DisplayPromptAsync("Báo cáo tin nhắn",
            "Tin nhắn này vi phạm điều gì? (spam, xúc phạm, quấy rối...)", "Gửi báo cáo", "Hủy", maxLength: 300);
        if (string.IsNullOrWhiteSpace(reason)) return;

        var error = await _svc.ReportMessageAsync(_id, m.Id, reason);
        await Shell.Current.DisplayAlertAsync(error == null ? "Đã gửi báo cáo" : "Chưa gửi được",
            error ?? "Quản trị viên sẽ xem xét. Cảm ơn bạn.", "OK");
    }

    private async Task BlockAsync(ChatMessage m)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Chặn người này",
            $"Bạn sẽ không còn thấy tin nhắn của {m.UserName}. Bạn có thể bỏ chặn trong tab Tài khoản.", "Chặn", "Không");
        if (!yes) return;

        var error = await _svc.BlockUserAsync(m.UserId);
        if (error != null) { await Shell.Current.DisplayAlertAsync("Chưa chặn được", error, "OK"); return; }
        await ReloadAllAsync();   // tải lại để các tin của người đó biến mất
    }

    // ----- Đính kèm: ảnh, video, vị trí -----
    [RelayCommand]
    private async Task AttachAsync()
    {
        if (!CanSend || IsUploading) return;

        var choice = await Shell.Current.DisplayActionSheetAsync("Gửi", "Hủy", null,
            "Ảnh", "Video từ thư viện", "Quay video", "Vị trí của tôi");
        switch (choice)
        {
            case "Ảnh": await PickImageAsync(); break;
            case "Video từ thư viện": await SendVideoAsync(false); break;
            case "Quay video": await SendVideoAsync(true); break;
            case "Vị trí của tôi": await SendLocationAsync(); break;
        }
    }

    private async Task SendVideoAsync(bool capture)
    {
        ErrorText = "";
        try
        {
            FileResult? file = capture
                ? await MediaPicker.Default.CaptureVideoAsync()
                : await MediaPicker.Default.PickVideoAsync(new MediaPickerOptions { Title = "Chọn video để gửi" });
            if (file == null) return;

            await using var stream = await file.OpenReadAsync();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);

            if (ms.Length > 20 * 1024 * 1024)
            {
                ErrorText = "Video quá lớn, tối đa 20 MB (khoảng 1 phút).";
                return;
            }

            UploadText = "Đang gửi video...";
            IsUploading = true;
            var (error, msg) = await _svc.SendChatVideoAsync(_id, ms.ToArray(), "video/mp4");
            IsUploading = false;

            if (error != null) { ErrorText = error; return; }
            AddIfNew(msg);
        }
        catch (Exception)
        {
            IsUploading = false;
            ErrorText = "Không mở được video. Bạn kiểm tra quyền camera hoặc thư viện.";
        }
    }

    private async Task SendLocationAsync()
    {
        ErrorText = "";
        try
        {
            var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted) status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted)
            {
                ErrorText = "Bạn cần cho phép ứng dụng dùng vị trí.";
                return;
            }

            UploadText = "Đang lấy vị trí...";
            IsUploading = true;
            var loc = await Geolocation.Default.GetLocationAsync(
                          new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(10)))
                      ?? await Geolocation.Default.GetLastKnownLocationAsync();
            if (loc == null)
            {
                IsUploading = false;
                ErrorText = "Không lấy được vị trí. Bạn bật định vị rồi thử lại.";
                return;
            }

            var (error, msg) = await _svc.SendChatLocationAsync(_id, loc.Latitude, loc.Longitude, "");
            IsUploading = false;

            if (error != null) { ErrorText = error; return; }
            AddIfNew(msg);
        }
        catch (Exception)
        {
            IsUploading = false;
            ErrorText = "Không lấy được vị trí. Bạn bật định vị rồi thử lại.";
        }
    }

    [RelayCommand]
    private async Task OpenVideoAsync(ChatMessage message)
    {
        if (message.FullMediaUrl == null) return;
        try { await Launcher.Default.OpenAsync(new Uri(message.FullMediaUrl)); }
        catch (Exception) { ErrorText = "Không mở được video."; }
    }

    [RelayCommand]
    private async Task OpenLocationAsync(ChatMessage message)
    {
        if (message.Latitude == null || message.Longitude == null) return;

        var lat = message.Latitude.Value.ToString(CultureInfo.InvariantCulture);
        var lng = message.Longitude.Value.ToString(CultureInfo.InvariantCulture);
        try { await Launcher.Default.OpenAsync(new Uri($"https://www.google.com/maps?q={lat},{lng}")); }
        catch (Exception) { ErrorText = "Không mở được bản đồ."; }
    }

    // ----- Tin nhắn thoại -----
    private IDispatcherTimer? _recTimer;
    private DateTime _recStart;
    private ChatMessage? _playing;

    // Chạm lần đầu: bắt đầu ghi. Khi đang ghi, nút Gửi dừng và gửi đi.
    [RelayCommand]
    private async Task ToggleRecordingAsync()
    {
        if (!CanSend || IsUploading) return;
        ErrorText = "";

        if (!IsRecording)
        {
            if (!await _audio.StartRecordingAsync())
            {
                ErrorText = "Không ghi âm được. Bạn cần cho phép ứng dụng dùng micro.";
                return;
            }
            _recStart = DateTime.Now;
            RecordText = "0:00";
            IsRecording = true;
            StartRecTimer();
            return;
        }

        StopRecTimer();
        IsRecording = false;

        var (path, seconds) = await _audio.StopRecordingAsync();
        if (path == null || seconds < 1)
        {
            ErrorText = "Tin nhắn thoại quá ngắn.";
            return;
        }

        try
        {
            var bytes = await File.ReadAllBytesAsync(path);
            try { File.Delete(path); } catch { }

            UploadText = "Đang gửi tin nhắn thoại...";
            IsUploading = true;
            var (error, msg) = await _svc.SendChatVoiceAsync(_id, bytes, seconds);
            IsUploading = false;

            if (error != null) { ErrorText = error; return; }
            AddIfNew(msg);
        }
        catch (Exception)
        {
            IsUploading = false;
            ErrorText = "Không gửi được tin nhắn thoại.";
        }
    }

    [RelayCommand]
    private void CancelRecording()
    {
        _audio.CancelRecording();
        StopRecTimer();
        IsRecording = false;
    }

    private void StartRecTimer()
    {
        _recTimer?.Stop();
        var timer = Application.Current?.Dispatcher.CreateTimer();
        if (timer == null) return;

        timer.Interval = TimeSpan.FromSeconds(1);
        timer.Tick += async (_, _) =>
        {
            var s = (int)(DateTime.Now - _recStart).TotalSeconds;
            RecordText = $"{s / 60}:{s % 60:00}";
            if (s >= 180) await ToggleRecordingAsync();   // đủ 3 phút thì tự gửi
        };
        timer.Start();
        _recTimer = timer;
    }

    private void StopRecTimer() => _recTimer?.Stop();

    [RelayCommand]
    private async Task PlayVoiceAsync(ChatMessage m)
    {
        if (m.FullMediaUrl == null) return;
        if (_playing == m) { StopPlaying(); return; }

        StopPlaying();
        _playing = m;
        m.IsPlaying = true;
        await _audio.PlayAsync(m.FullMediaUrl, () => MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_playing == m) StopPlaying();
        }));
    }

    private void StopPlaying()
    {
        _audio.StopPlayback();
        if (_playing != null)
        {
            _playing.IsPlaying = false;
            _playing = null;
        }
    }
}
