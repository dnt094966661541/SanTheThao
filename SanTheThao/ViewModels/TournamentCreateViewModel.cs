using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class TournamentCreateViewModel : ObservableObject
{
    private readonly ITournamentService _svc;
    private readonly IGroupService _groups;
    private List<GroupItem> _mine = new();
    private bool _loaded;

    public TournamentCreateViewModel(ITournamentService svc, IGroupService groups)
    {
        _svc = svc;
        _groups = groups;
    }

    public ObservableCollection<string> GroupNames { get; } = new();
    public List<string> MaxOptions { get; } = Enumerable.Range(3, 14).Select(n => $"{n} nhóm").ToList();
    public DateTime MinDate => DateTime.Today;
    public DateTime MaxDate => DateTime.Today.AddDays(90);

    [ObservableProperty] private int groupIndex;
    [ObservableProperty] private string name = "";
    [ObservableProperty] private string description = "";
    [ObservableProperty] private int maxIndex = 5;                       // 8 nhóm
    [ObservableProperty] private DateTime startDate = DateTime.Today.AddDays(7);
    [ObservableProperty] private string hintText = "";
    [ObservableProperty] private string errorText = "";

    partial void OnGroupIndexChanged(int value) =>
        HintText = value >= 0 && value < _mine.Count ? $"Giải dành cho môn {_mine[value].Sport}. Chỉ các nhóm cùng môn đăng ký được." : "";

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (_loaded) return;
        _loaded = true;

        try { _mine = (await _groups.GetMineAsync()).Where(g => g.IsOwner).ToList(); }
        catch (Exception) { ErrorText = "Không kết nối được máy chủ."; _loaded = false; return; }

        GroupNames.Clear();
        foreach (var g in _mine) GroupNames.Add($"{g.Title} ({g.Sport})");
        if (_mine.Count == 0) { ErrorText = "Bạn cần là chủ của một nhóm để tạo giải."; return; }
        GroupIndex = 0;
        HintText = $"Giải dành cho môn {_mine[0].Sport}. Chỉ các nhóm cùng môn đăng ký được.";
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        ErrorText = "";
        if (_mine.Count == 0) { ErrorText = "Bạn cần là chủ của một nhóm để tạo giải."; return; }
        if (Name.Trim().Length < 3) { ErrorText = "Tên giải cần ít nhất 3 ký tự."; return; }

        var grp = _mine[Math.Clamp(GroupIndex, 0, _mine.Count - 1)];
        var error = await _svc.CreateAsync(grp.Id, Name.Trim(), Description.Trim(), 3 + Math.Clamp(MaxIndex, 0, 13), StartDate);
        if (error != null)
        {
            ErrorText = error;
            return;
        }

        await Shell.Current.DisplayAlertAsync("Đã tạo giải", "Các chủ nhóm cùng môn có thể đăng ký. Đủ từ 3 nhóm thì bạn bấm Bắt đầu giải.", "OK");
        await Shell.Current.GoToAsync("..");
    }
}