using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;
using System.Collections.ObjectModel;
using System.Reflection.Metadata.Ecma335;
using static Android.Provider.ContactsContract.CommonDataKinds;

namespace SanTheThao.ViewModels;

public partial class ChallengeViewModel : ObservableObject
{
    private readonly ITeamService _svc;
    private List<TeamItem> _mine = new();
    private bool _loaded;

    public ChallengeViewModel(ITeamService svc)
    {
        _svc = svc;
    }

    public ObservableCollection<string> MyTeamNames { get; } = new();
    public ObservableCollection<TeamItem> Results { get; } = new();
    public List<string> Hours { get; } = Enumerable.Range(6, 16).Select(h => $"{h:00}:00").ToList();   // 06:00 đến 21:00
    public DateTime MinDate => DateTime.Today;
    public DateTime MaxDate => DateTime.Today.AddDays(60);

    [ObservableProperty] private int teamIndex;
    [ObservableProperty] private string searchText = "";
    [ObservableProperty] private TeamItem? opponent;
    [ObservableProperty] private string opponentText = "Chưa chọn đội đối thủ";
    [ObservableProperty] private DateTime date = DateTime.Today.AddDays(1);
    [ObservableProperty] private int hourIndex = 12;     // 18:00
    [ObservableProperty] private string note = "";
    [ObservableProperty] private string errorText = "";

    partial void OnTeamIndexChanged(int value)
    {
        Opponent = null;
        OpponentText = "Chưa chọn đội đối thủ";
        Results.Clear();
    }

    private TeamItem? MyTeam => TeamIndex >= 0 && TeamIndex < _mine.Count ? _mine[TeamIndex] : null;

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (_loaded) return;
        _loaded = true;

        try
        {
            _mine = (await _svc.GetMineAsync()).Where(t => t.IsCaptain).ToList();
        }
        catch (Exception)
        {
            ErrorText = "Không kết nối được máy chủ.";
            return;
        }

        MyTeamNames.Clear();
        foreach (var t in _mine) MyTeamNames.Add($"{t.Name} ({t.Sport})");
        TeamIndex = 0;
        if (_mine.Count == 0) ErrorText = "Bạn cần là đội trưởng của một đội.";
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        ErrorText = "";
        var mine = MyTeam;
        if (mine == null) return;

        try
        {
            var list = await _svc.SearchAsync(mine.Sport, SearchText.Trim());
            Results.Clear();
            foreach (var t in list) Results.Add(t);
            if (list.Count == 0) ErrorText = "Không tìm thấy đội cùng môn phù hợp.";
        }
        catch (Exception)
        {
            ErrorText = "Không kết nối được máy chủ.";
        }
    }

    [RelayCommand]
    private void SelectOpponent(TeamItem team)
    {
        Opponent = team;
        OpponentText = $"Đã chọn: {team.Name} ({team.CaptainName} làm đội trưởng)";
    }

    [RelayCommand]
    private async Task SendAsync()
    {
        ErrorText = "";
        var mine = MyTeam;
        if (mine == null) { ErrorText = "Bạn chưa có đội để thách đấu."; return; }
        if (Opponent == null) { ErrorText = "Bạn hãy tìm và chọn đội đối thủ."; return; }

        var error = await _svc.ChallengeAsync(mine.Id, Opponent.Id, Date, 6 + HourIndex, Note.Trim());
        if (error != null)
        {
            ErrorText = error;
            return;
        }

        await Shell.Current.DisplayAlertAsync("Đã gửi lời thách đấu",
            $"{Opponent.Name} sẽ nhận được thông báo. Bạn theo dõi ở mục Trận đấu.", "OK");
        await Shell.Current.GoToAsync("..");
    }
}