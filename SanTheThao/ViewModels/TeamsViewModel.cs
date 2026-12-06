using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

public partial class TeamsViewModel : ObservableObject
{
    private readonly ITeamService _svc;

    public TeamsViewModel(ITeamService svc)
    {
        _svc = svc;
    }

    public List<string> Sports { get; } = new() { "Bóng đá", "Cầu lông", "Pickleball", "Tennis", "Bóng rổ" };
    public ObservableCollection<TeamItem> Teams { get; } = new();
    public ObservableCollection<TeamMatchItem> Matches { get; } = new();
    public ObservableCollection<LeaderRow> Board { get; } = new();

    // 0 = đội của tôi, 1 = trận đấu, 2 = bảng xếp hạng
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTeams))]
    [NotifyPropertyChangedFor(nameof(IsMatches))]
    [NotifyPropertyChangedFor(nameof(IsBoard))]
    private int segment;

    public bool IsTeams => Segment == 0;
    public bool IsMatches => Segment == 1;
    public bool IsBoard => Segment == 2;

    [ObservableProperty] private string boardSport = "Cầu lông";

    partial void OnBoardSportChanged(string value) => _ = LoadBoardAsync();

    [RelayCommand]
    private void SelectSegment(string value) => Segment = int.Parse(value);

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var teams = await _svc.GetMineAsync();
            Teams.Clear();
            foreach (var t in teams) Teams.Add(t);

            var matches = await _svc.GetMatchesAsync();
            Matches.Clear();
            foreach (var m in matches) Matches.Add(m);
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được dữ liệu đội. Bạn kiểm tra API đã chạy chưa.", "OK");
        }
        await LoadBoardAsync();
    }

    private async Task LoadBoardAsync()
    {
        try
        {
            var rows = await _svc.GetLeaderboardAsync(BoardSport);
            Board.Clear();
            foreach (var r in rows) Board.Add(r);
        }
        catch (Exception)
        {
        }
    }

    [RelayCommand]
    private async Task CreateTeamAsync()
    {
        var name = await Shell.Current.DisplayPromptAsync("Tạo đội", "Tên đội (3 đến 30 ký tự):", "Tiếp", "Hủy", maxLength: 30);
        if (string.IsNullOrWhiteSpace(name)) return;

        var sport = await Shell.Current.DisplayActionSheetAsync("Môn thể thao", "Hủy", null, Sports.ToArray());
        if (string.IsNullOrEmpty(sport) || sport == "Hủy") return;

        var (error, team) = await _svc.CreateAsync(name.Trim(), sport);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa tạo được đội", error, "OK");
            return;
        }

        await LoadAsync();
        await Shell.Current.DisplayAlertAsync("Đã tạo đội",
            $"Mã vào đội của {team!.Name}: {team.Code}\nBạn gửi mã này cho bạn bè để họ vào đội.", "OK");
    }

    [RelayCommand]
    private async Task JoinTeamAsync()
    {
        var code = await Shell.Current.DisplayPromptAsync("Vào đội", "Nhập mã đội (6 ký tự):", "Vào", "Hủy", maxLength: 8);
        if (string.IsNullOrWhiteSpace(code)) return;

        var (error, team) = await _svc.JoinAsync(code.Trim());
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa vào được", error, "OK");
            return;
        }
        await LoadAsync();
        await Shell.Current.DisplayAlertAsync("Đã vào đội", $"Bạn đã là thành viên của {team!.Name}.", "OK");
    }

    [RelayCommand]
    private Task OpenTeamAsync(TeamItem team) => Shell.Current.GoToAsync($"TeamDetail?id={team.Id}");

    [RelayCommand]
    private async Task ChallengeAsync()
    {
        if (!Teams.Any(t => t.IsCaptain))
        {
            await Shell.Current.DisplayAlertAsync("Chưa thách đấu được", "Bạn cần là đội trưởng của một đội. Hãy tạo đội trước.", "OK");
            return;
        }
        await Shell.Current.GoToAsync("Challenge");
    }

    // ----- Thao tác trên trận đấu -----
    [RelayCommand]
    private Task AcceptAsync(TeamMatchItem m) => ActAsync(() => _svc.RespondAsync(m.Id, true));

    [RelayCommand]
    private async Task DeclineAsync(TeamMatchItem m)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Từ chối", $"Từ chối lời thách đấu của {m.ChallengerName}?", "Từ chối", "Không");
        if (yes) await ActAsync(() => _svc.RespondAsync(m.Id, false));
    }

    [RelayCommand]
    private async Task CancelMatchAsync(TeamMatchItem m)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Hủy trận", "Hủy trận đấu này? Đội kia sẽ được báo.", "Hủy trận", "Không");
        if (yes) await ActAsync(() => _svc.CancelMatchAsync(m.Id));
    }

    [RelayCommand]
    private async Task SubmitResultAsync(TeamMatchItem m)
    {
        var mine = await Shell.Current.DisplayPromptAsync("Nhập tỉ số",
            $"{m.MyName} ghi bao nhiêu?", "Tiếp", "Hủy", maxLength: 2, keyboard: Keyboard.Numeric);
        if (!int.TryParse(mine, out var myScore)) return;

        var other = await Shell.Current.DisplayPromptAsync("Nhập tỉ số",
            $"{m.OtherName} ghi bao nhiêu?", "Gửi", "Hủy", maxLength: 2, keyboard: Keyboard.Numeric);
        if (!int.TryParse(other, out var otherScore)) return;

        await ActAsync(() => _svc.SubmitResultAsync(m.Id, myScore, otherScore));
    }

    [RelayCommand]
    private async Task ConfirmAsync(TeamMatchItem m)
    {
        var choice = await Shell.Current.DisplayActionSheetAsync(
            $"{m.ChallengerName} {m.ScoreText} {m.OpponentName}", "Để sau", null, "Xác nhận tỉ số", "Tỉ số sai");
        if (choice == "Xác nhận tỉ số") await ActAsync(() => _svc.ConfirmResultAsync(m.Id, true));
        else if (choice == "Tỉ số sai") await ActAsync(() => _svc.ConfirmResultAsync(m.Id, false));
    }

    private async Task ActAsync(Func<Task<string?>> action)
    {
        var error = await action();
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
            return;
        }
        await LoadAsync();
    }
}