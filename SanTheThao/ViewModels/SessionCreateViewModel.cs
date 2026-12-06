using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(GroupId), "groupId")]
public partial class SessionCreateViewModel : ObservableObject
{
    private readonly ISessionService _sessions;
    private readonly IGroupService _groups;
    private readonly IScheduleService _schedule;
    private List<GroupVenueItem> _venues = new();
    private GroupItem? _group;
    private bool _loaded;
    private static readonly int[] DeadlineHours = { 2, 6, 24, 48 };

    public SessionCreateViewModel(ISessionService sessions, IGroupService groups, IScheduleService schedule)
    {
        _sessions = sessions;
        _groups = groups;
        _schedule = schedule;
    }

    public string GroupId { get; set; } = "";
    public ObservableCollection<string> VenueNames { get; } = new();
    public ObservableCollection<string> PlayerOptions { get; } = new();
    public List<string> StartHours { get; } = Enumerable.Range(6, 16).Select(h => $"{h:00}:00").ToList();
    public List<string> Durations { get; } = new() { "1 giờ", "2 giờ", "3 giờ" };
    public List<string> DeadlineOptions { get; } = new()
    {
        "2 giờ trước giờ chơi", "6 giờ trước giờ chơi", "1 ngày trước giờ chơi", "2 ngày trước giờ chơi"
    };
    public DateTime MinDate => DateTime.Today;
    public DateTime MaxDate => DateTime.Today.AddDays(30);

    [ObservableProperty] private int venueIndex;
    [ObservableProperty] private DateTime date = DateTime.Today.AddDays(3);
    [ObservableProperty] private int startIndex = 12;      // 18:00
    [ObservableProperty] private int durationIndex;
    [ObservableProperty] private int playersIndex;
    [ObservableProperty] private int deadlineIndex = 2;    // 1 ngày
    [ObservableProperty] private string headerText = "";
    [ObservableProperty] private string previewText = "";
    [ObservableProperty] private string errorText = "";

    partial void OnVenueIndexChanged(int value) => _ = UpdatePreviewAsync();
    partial void OnDateChanged(DateTime value) => _ = UpdatePreviewAsync();
    partial void OnStartIndexChanged(int value) => _ = UpdatePreviewAsync();
    partial void OnDurationIndexChanged(int value) => _ = UpdatePreviewAsync();
    partial void OnPlayersIndexChanged(int value) => _ = UpdatePreviewAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (_loaded || !Guid.TryParse(GroupId, out var gid)) return;
        _loaded = true;

        try
        {
            _group = await _groups.GetAsync(gid);
            _venues = await _sessions.GetVenuesAsync(gid);
        }
        catch (Exception)
        {
            ErrorText = "Không kết nối được máy chủ.";
            _loaded = false;
            return;
        }
        if (_group == null) return;

        HeaderText = $"{_group.Title} · mỗi buổi chơi {_group.MinPlayers}–{_group.MaxPlayers} người";
        foreach (var v in _venues) VenueNames.Add(v.Display);
        for (var n = _group.MinPlayers; n <= _group.MaxPlayers; n++) PlayerOptions.Add($"{n} người");
        if (_venues.Count == 0) ErrorText = "Chưa có sân nào đúng môn của nhóm.";

        VenueIndex = 0;
        PlayersIndex = 0;
        await UpdatePreviewAsync();
    }

    private async Task UpdatePreviewAsync()
    {
        PreviewText = "";
        if (_group == null || VenueIndex < 0 || VenueIndex >= _venues.Count || PlayersIndex < 0) return;

        var hoursCount = DurationIndex + 1;
        var start = 6 + StartIndex;
        if (start + hoursCount > 22) { PreviewText = "Khung giờ vượt quá 22h."; return; }

        try
        {
            var info = await _schedule.GetHoursAsync(_venues[VenueIndex].Id, Date);
            var chosen = info.Where(h => h.Hour >= start && h.Hour < start + hoursCount).ToList();
            if (chosen.Count < hoursCount) return;
            if (chosen.Any(h => h.Booked || h.Closed)) { PreviewText = "⚠️ Có giờ đã được đặt hoặc sân đóng cửa."; return; }

            var total = chosen.Sum(h => h.Price);
            var players = _group.MinPlayers + PlayersIndex;
            var per = Math.Ceiling(total / players / 1000m) * 1000m;
            PreviewText = $"Tiền sân {total:N0} đ · mỗi người đóng {per:N0} đ ({players} người)";
        }
        catch (Exception)
        {
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        ErrorText = "";
        if (_group == null || _venues.Count == 0) { ErrorText = "Chưa chọn được sân."; return; }

        var venue = _venues[Math.Clamp(VenueIndex, 0, _venues.Count - 1)];
        var error = await _sessions.CreateAsync(_group.Id, venue.Id, Date, 6 + StartIndex, DurationIndex + 1,
            _group.MinPlayers + PlayersIndex, DeadlineHours[Math.Clamp(DeadlineIndex, 0, 3)]);
        if (error != null)
        {
            ErrorText = error;
            return;
        }

        await Shell.Current.DisplayAlertAsync("Đã tạo lịch chơi",
            "Các thành viên đã được báo. Ai muốn chơi thì bấm Tham gia và đóng tiền.", "OK");
        await Shell.Current.GoToAsync("..");
    }
}