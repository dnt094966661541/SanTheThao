using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(TeamId), "id")]
public partial class TeamDetailViewModel : ObservableObject
{
    private readonly ITeamService _svc;

    public TeamDetailViewModel(ITeamService svc)
    {
        _svc = svc;
    }

    public string TeamId { get; set; } = "";
    public ObservableCollection<TeamMemberItem> Members { get; } = new();

    [ObservableProperty] private TeamItem? team;
    [ObservableProperty] private bool canLeave;
    [ObservableProperty] private bool isCaptain;

    private Guid Id => Guid.TryParse(TeamId, out var id) ? id : Guid.Empty;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var t = await _svc.GetAsync(Id);
            if (t == null) return;

            Team = t;
            IsCaptain = t.IsCaptain;
            CanLeave = t.IsMember && !t.IsCaptain;

            Members.Clear();
            foreach (var m in t.Members)
            {
                m.CanRemove = t.IsCaptain && !m.IsCaptain;
                Members.Add(m);
            }
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được thông tin đội.", "OK");
        }
    }

    [RelayCommand]
    private async Task ShareCodeAsync()
    {
        if (Team?.Code == null) return;
        await Share.Default.RequestAsync(new ShareTextRequest
        {
            Title = "Mã vào đội",
            Text = $"Vào đội {Team.Name} ({Team.Sport}) trên app SânThểThao bằng mã: {Team.Code}"
        });
    }

    [RelayCommand]
    private async Task RemoveAsync(TeamMemberItem member)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Xóa thành viên", $"Xóa {member.Name} khỏi đội?", "Xóa", "Không");
        if (!yes) return;

        var error = await _svc.RemoveMemberAsync(Id, member.UserId);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
            return;
        }
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LeaveAsync()
    {
        var yes = await Shell.Current.DisplayAlertAsync("Rời đội", "Bạn muốn rời đội này?", "Rời đội", "Không");
        if (!yes) return;

        var error = await _svc.LeaveAsync(Id);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
            return;
        }
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task DeleteTeamAsync()
    {
        var yes = await Shell.Current.DisplayAlertAsync("Xóa đội", "Xóa đội này? Việc này không hoàn tác được.", "Xóa", "Không");
        if (!yes) return;

        var error = await _svc.DeleteTeamAsync(Id);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa xóa được", error, "OK");
            return;
        }
        await Shell.Current.GoToAsync("..");
    }
}