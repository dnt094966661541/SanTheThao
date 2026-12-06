using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(TournamentId), "id")]
public partial class TournamentDetailViewModel : ObservableObject
{
    private readonly ITournamentService _svc;
    private List<EligibleGroupItem> _eligible = new();

    public TournamentDetailViewModel(ITournamentService svc)
    {
        _svc = svc;
    }

    public string TournamentId { get; set; } = "";
    public ObservableCollection<TournamentEntryItem> Entries { get; } = new();
    public ObservableCollection<StandingRow> Standings { get; } = new();
    public ObservableCollection<TournamentMatchItem> Matches { get; } = new();

    [ObservableProperty] private TournamentItem? tournament;
    [ObservableProperty] private bool canRegister;
    [ObservableProperty] private bool canStart;
    [ObservableProperty] private bool canCancel;
    [ObservableProperty] private bool showStandings;
    [ObservableProperty] private bool hasMatches;

    private Guid Id => Guid.TryParse(TournamentId, out var id) ? id : Guid.Empty;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var d = await _svc.GetAsync(Id);
            if (d == null) return;

            Tournament = d.Tournament;
            _eligible = d.EligibleGroups;
            var status = d.Tournament.Status;
            CanRegister = _eligible.Count > 0;
            CanStart = d.Tournament.IsCreator && status == "Đăng ký";
            CanCancel = d.Tournament.IsCreator && (status == "Đăng ký" || status == "Đang diễn ra");
            ShowStandings = status != "Đăng ký";

            Entries.Clear();
            foreach (var e in d.Entries) Entries.Add(e);
            Standings.Clear();
            foreach (var s in d.Standings) Standings.Add(s);
            Matches.Clear();
            foreach (var m in d.Matches) Matches.Add(m);
            HasMatches = Matches.Count > 0;
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được thông tin giải.", "OK");
        }
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        if (_eligible.Count == 0) return;

        EligibleGroupItem? pick;
        if (_eligible.Count == 1)
        {
            pick = _eligible[0];
        }
        else
        {
            var name = await Shell.Current.DisplayActionSheetAsync("Chọn nhóm đăng ký", "Hủy", null, _eligible.Select(g => g.Name).ToArray());
            pick = _eligible.FirstOrDefault(g => g.Name == name);
            if (pick == null) return;
        }

        var yes = await Shell.Current.DisplayAlertAsync("Đăng ký giải", $"Đăng ký nhóm {pick.Name} vào giải này?", "Đăng ký", "Không");
        if (!yes) return;
        await ActAsync(() => _svc.RegisterAsync(Id, pick.Id));
    }

    [RelayCommand]
    private async Task RemoveAsync(TournamentEntryItem entry)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Gỡ nhóm", $"Gỡ nhóm {entry.GroupName} khỏi giải?", "Gỡ", "Không");
        if (yes) await ActAsync(() => _svc.RemoveEntryAsync(Id, entry.GroupId));
    }

    [RelayCommand]
    private async Task StartAsync()
    {
        var yes = await Shell.Current.DisplayAlertAsync("Bắt đầu giải",
            "Sau khi bắt đầu, lịch vòng tròn được xếp và không nhận thêm nhóm. Bắt đầu giải?", "Bắt đầu", "Không");
        if (yes) await ActAsync(() => _svc.StartAsync(Id));
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        var yes = await Shell.Current.DisplayAlertAsync("Hủy giải", "Hủy giải đấu này? Các nhóm sẽ được báo.", "Hủy giải", "Không");
        if (!yes) return;

        var error = await _svc.CancelAsync(Id);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa hủy được", error, "OK");
            return;
        }
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task EnterResultAsync(TournamentMatchItem m)
    {
        var a = await Shell.Current.DisplayPromptAsync("Nhập tỉ số", $"{m.GroupAName} ghi bao nhiêu?",
            "Tiếp", "Hủy", maxLength: 2, keyboard: Keyboard.Numeric);
        if (!int.TryParse(a, out var scoreA)) return;

        var b = await Shell.Current.DisplayPromptAsync("Nhập tỉ số", $"{m.GroupBName} ghi bao nhiêu?",
            "Gửi", "Hủy", maxLength: 2, keyboard: Keyboard.Numeric);
        if (!int.TryParse(b, out var scoreB)) return;

        await ActAsync(() => _svc.SubmitResultAsync(m.Id, scoreA, scoreB));
    }

    [RelayCommand]
    private async Task ConfirmAsync(TournamentMatchItem m)
    {
        var choice = await Shell.Current.DisplayActionSheetAsync($"{m.GroupAName} {m.ScoreText} {m.GroupBName}",
            "Để sau", null, "Xác nhận tỉ số", "Tỉ số sai");
        if (choice == "Xác nhận tỉ số") await ActAsync(() => _svc.ConfirmAsync(m.Id, true));
        else if (choice == "Tỉ số sai") await ActAsync(() => _svc.ConfirmAsync(m.Id, false));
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