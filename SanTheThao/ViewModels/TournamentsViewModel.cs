using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class TournamentsViewModel : ObservableObject
{
    private readonly ITournamentService _svc;

    public TournamentsViewModel(ITournamentService svc)
    {
        _svc = svc;
    }

    public List<string> SportFilters { get; } = new()
    {
        "Tất cả", "Cầu lông", "Bóng đá 5 người", "Bóng đá 7 người", "Bóng đá 11 người",
        "Bóng chuyền", "Bóng rổ", "Tennis", "Pickleball"
    };

    public ObservableCollection<TournamentItem> Items { get; } = new();

    [ObservableProperty] private int sportIndex;
    [ObservableProperty] private bool isRefreshing;

    partial void OnSportIndexChanged(int value)
    {
        if (value >= 0) _ = LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var sport = SportIndex >= 0 && SportIndex < SportFilters.Count ? SportFilters[SportIndex] : "Tất cả";
            var list = await _svc.GetListAsync(sport);
            Items.Clear();
            foreach (var t in list) Items.Add(t);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlertAsync("Không tải được danh sách giải", ex.Message, "OK");
        }
        IsRefreshing = false;
    }

    [RelayCommand]
    private Task CreateAsync() => Shell.Current.GoToAsync("TournamentCreate");

    [RelayCommand]
    private Task OpenAsync(TournamentItem item) => Shell.Current.GoToAsync($"TournamentDetail?id={item.Id}");
}
