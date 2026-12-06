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

    [ObservableProperty] private string sportFilter = "Tất cả";
    [ObservableProperty] private bool isRefreshing;

    partial void OnSportFilterChanged(string value) => _ = LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var list = await _svc.GetListAsync(SportFilter);
            Items.Clear();
            foreach (var t in list) Items.Add(t);
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được danh sách giải. Bạn kiểm tra API đã chạy chưa.", "OK");
        }
        IsRefreshing = false;
    }

    [RelayCommand]
    private Task CreateAsync() => Shell.Current.GoToAsync("TournamentCreate");

    [RelayCommand]
    private Task OpenAsync(TournamentItem item) => Shell.Current.GoToAsync($"TournamentDetail?id={item.Id}");
}