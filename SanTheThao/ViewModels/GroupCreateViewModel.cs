using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;
using System.Collections.ObjectModel;
using static Android.Util.EventLogTags;
using static Java.Util.Jar.Attributes;

namespace SanTheThao.ViewModels;

public partial class GroupCreateViewModel : ObservableObject
{
    private readonly IGroupService _svc;
    private bool _loaded;

    public GroupCreateViewModel(IGroupService svc)
    {
        _svc = svc;
    }

    public ObservableCollection<string> SportNames { get; } = new();
    private List<GroupSportItem> _sports = new();

    [ObservableProperty] private string name = "";
    [ObservableProperty] private int sportIndex;
    [ObservableProperty] private string description = "";
    [ObservableProperty] private bool isPublic = true;
    [ObservableProperty] private string hintText = "";
    [ObservableProperty] private string errorText = "";

    partial void OnSportIndexChanged(int value)
    {
        HintText = value >= 0 && value < _sports.Count ? _sports[value].Hint : "";
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (_loaded) return;
        _loaded = true;

        try { _sports = await _svc.GetSportsAsync(); }
        catch (Exception) { ErrorText = "Không kết nối được máy chủ."; return; }

        SportNames.Clear();
        foreach (var s in _sports) SportNames.Add(s.Display);
        SportIndex = 0;
        HintText = _sports.Count > 0 ? _sports[0].Hint : "";
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        ErrorText = "";
        if (_sports.Count == 0) { ErrorText = "Chưa tải được danh sách môn thể thao."; return; }
        if (Name.Trim().Length < 3) { ErrorText = "Tên nhóm cần ít nhất 3 ký tự."; return; }

        var sport = _sports[Math.Clamp(SportIndex, 0, _sports.Count - 1)];
        var (error, group) = await _svc.CreateAsync(Name.Trim(), sport.Name, Description.Trim(), IsPublic);
        if (error != null)
        {
            ErrorText = error;
            return;
        }

        await Shell.Current.DisplayAlertAsync("Đã tạo nhóm",
            $"Mã vào nhóm {group!.Name}: {group.Code}\nBạn gửi mã này cho bạn bè để họ vào nhóm.", "OK");
        await Shell.Current.GoToAsync("..");
    }
}