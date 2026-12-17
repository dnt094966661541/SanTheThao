using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class GroupsViewModel : ObservableObject
{
    private readonly IGroupService _svc;

    public GroupsViewModel(IGroupService svc)
    {
        _svc = svc;
    }

    public List<string> SportFilters { get; } = new()
    {
        "Tất cả", "Cầu lông", "Bóng đá 5 người", "Bóng đá 7 người", "Bóng đá 11 người",
        "Bóng chuyền", "Bóng rổ", "Tennis", "Pickleball"
    };

    public ObservableCollection<GroupItem> Mine { get; } = new();
    public ObservableCollection<GroupItem> Discover { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMine))]
    [NotifyPropertyChangedFor(nameof(IsDiscover))]
    private int segment;

    public bool IsMine => Segment == 0;
    public bool IsDiscover => Segment == 1;

    [ObservableProperty] private int sportIndex;
    [ObservableProperty] private string searchText = "";

    private string SportFilter => SportIndex >= 0 && SportIndex < SportFilters.Count ? SportFilters[SportIndex] : "Tất cả";

    partial void OnSportIndexChanged(int value)
    {
        if (value >= 0) _ = LoadDiscoverAsync();
    }

    [RelayCommand]
    private void SelectSegment(string value) => Segment = int.Parse(value);

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var mine = await _svc.GetMineAsync();
            Mine.Clear();
            foreach (var g in mine) Mine.Add(g);
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được danh sách nhóm. Bạn kiểm tra API đã chạy chưa.", "OK");
        }
        await LoadDiscoverAsync();
    }

    [RelayCommand]
    private async Task LoadDiscoverAsync()
    {
        try
        {
            var list = await _svc.DiscoverAsync(SportFilter, SearchText.Trim());
            Discover.Clear();
            foreach (var g in list) Discover.Add(g);
        }
        catch (Exception)
        {
        }
    }

    [RelayCommand]
    private Task CreateAsync() => Shell.Current.GoToAsync("GroupCreate");

    [RelayCommand]
    private Task OpenAsync(GroupItem group) => Shell.Current.GoToAsync($"GroupDetail?id={group.Id}");

    [RelayCommand]
    private Task OpenTeamsAsync() => Shell.Current.GoToAsync("Tournaments");

    [RelayCommand]
    private async Task JoinByCodeAsync()
    {
        var code = await Shell.Current.DisplayPromptAsync("Vào nhóm", "Nhập mã nhóm (6 ký tự):", "Vào", "Hủy", maxLength: 8);
        if (string.IsNullOrWhiteSpace(code)) return;

        var (error, group) = await _svc.JoinByCodeAsync(code.Trim());
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa vào được", error, "OK");
            return;
        }
        await LoadAsync();
        await Shell.Current.DisplayAlertAsync("Đã vào nhóm", $"Bạn đã là thành viên của {group!.Name}.", "OK");
    }

    [RelayCommand]
    private async Task RequestAsync(GroupItem group)
    {
        var msg = await Shell.Current.DisplayPromptAsync("Xin vào nhóm",
            "Lời nhắn cho chủ nhóm (ví dụ trình độ của bạn):", "Gửi", "Hủy", maxLength: 200);
        if (msg == null) return;

        var error = await _svc.RequestJoinAsync(group.Id, msg);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa gửi được", error, "OK");
            return;
        }
        await Shell.Current.DisplayAlertAsync("Đã gửi", "Chủ nhóm sẽ xem và duyệt yêu cầu của bạn.", "OK");
        await LoadDiscoverAsync();
    }
}
