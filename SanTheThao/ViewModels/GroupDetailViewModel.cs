using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SanTheThao.Models;
using SanTheThao.Services;

namespace SanTheThao.ViewModels;

[QueryProperty(nameof(GroupId), "id")]
public partial class GroupDetailViewModel : ObservableObject
{
    private readonly IGroupService _svc;
    private readonly ISessionService _sessions;

    public GroupDetailViewModel(IGroupService svc, ISessionService sessions)
    {
        _svc = svc;
        _sessions = sessions;
    }

    public string GroupId { get; set; } = "";
    public ObservableCollection<GroupMemberItem> Members { get; } = new();
    public ObservableCollection<GroupRequestItem> Requests { get; } = new();
    public ObservableCollection<SessionItem> Sessions { get; } = new();

    [ObservableProperty] private GroupItem? group;
    [ObservableProperty] private bool isMember;
    [ObservableProperty] private bool isOwner;
    [ObservableProperty] private bool canLeave;
    [ObservableProperty] private bool hasRequests;
    [ObservableProperty] private bool hasSessions;

    private Guid Id => Guid.TryParse(GroupId, out var id) ? id : Guid.Empty;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            var g = await _svc.GetAsync(Id);
            if (g == null) return;

            Group = g;
            IsMember = g.IsMember;
            IsOwner = g.IsOwner;
            CanLeave = g.IsMember && !g.IsOwner;

            Members.Clear();
            foreach (var m in g.Members)
            {
                m.CanRemove = g.IsOwner && !m.IsOwner;
                Members.Add(m);
            }

            Requests.Clear();
            foreach (var r in g.Requests) Requests.Add(r);
            HasRequests = Requests.Count > 0;

            await LoadSessionsAsync();
        }
        catch (Exception)
        {
            await Shell.Current.DisplayAlertAsync("Lỗi kết nối", "Không tải được thông tin nhóm.", "OK");
        }
    }

    private async Task LoadSessionsAsync()
    {
        Sessions.Clear();
        if (IsMember)
        {
            try
            {
                foreach (var s in await _sessions.GetSessionsAsync(Id)) Sessions.Add(s);
            }
            catch (Exception)
            {
            }
        }
        HasSessions = Sessions.Count > 0;
    }

    [RelayCommand]
    private Task CreateSessionAsync() => Shell.Current.GoToAsync($"SessionCreate?groupId={Id}");

    [RelayCommand]
    private async Task JoinSessionAsync(SessionItem s)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Tham gia lịch chơi",
            $"Đóng {s.PricePerPerson:N0} đ ngay bây giờ để giữ chỗ.\n\nĐủ {s.PlayersNeeded} người thì sân được đặt. Chưa đủ trước hạn thì lịch bị hủy và bạn được hoàn tiền.",
            "Tham gia", "Không");
        if (!yes) return;

        var (error, join) = await _sessions.JoinAsync(s.Id);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa tham gia được", error, "OK");
            await LoadSessionsAsync();
            return;
        }
        await OpenPayAsync(s, join!.MemberId, join.Amount, join.HoldSeconds);
    }

    [RelayCommand]
    private async Task PayAgainAsync(SessionItem s)
    {
        if (s.MyMemberId == null) return;
        await OpenPayAsync(s, s.MyMemberId.Value, s.PricePerPerson, Math.Max(30, s.MyHoldSeconds));
    }

    private Task OpenPayAsync(SessionItem s, Guid memberId, decimal amount, int seconds) =>
        Shell.Current.GoToAsync("SessionPay", new Dictionary<string, object>
        {
            ["info"] = new SessionPayInfo(s.Id, memberId, $"{s.VenueName} · {s.Date:dd/MM} {s.StartHour}h", amount, seconds)
        });

    [RelayCommand]
    private async Task WithdrawSessionAsync(SessionItem s)
    {
        var paid = s.MyStatus == "Đã đóng";
        var yes = await Shell.Current.DisplayAlertAsync("Rút lui",
            paid ? "Rút lui khỏi lịch chơi? Khoản đã đóng sẽ được hoàn lại." : "Bỏ giữ chỗ này?", "Rút lui", "Không");
        if (!yes) return;

        var error = await _sessions.WithdrawAsync(s.Id);
        if (error != null) await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
        await LoadSessionsAsync();
    }

    [RelayCommand]
    private async Task CancelSessionAsync(SessionItem s)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Hủy lịch chơi",
            "Hủy lịch chơi này? Ai đã đóng tiền sẽ được hoàn tiền, nếu sân đã đặt thì đơn bị hủy.", "Hủy lịch", "Không");
        if (!yes) return;

        var error = await _sessions.CancelAsync(s.Id);
        if (error != null) await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
        await LoadSessionsAsync();
    }

    // Phòng chat dùng lại trang chat cũ, mã phòng chính là mã nhóm
    [RelayCommand]
    private Task OpenChatAsync() => Shell.Current.GoToAsync($"MatchChat?id={Id}");

    [RelayCommand]
    private async Task ShareCodeAsync()
    {
        if (Group?.Code == null) return;
        await Share.Default.RequestAsync(new ShareTextRequest
        {
            Title = "Mã vào nhóm",
            Text = $"Vào nhóm {Group.Name} ({Group.Sport}) trên app SânThểThao bằng mã: {Group.Code}"
        });
    }

    [RelayCommand]
    private async Task RequestAsync()
    {
        var msg = await Shell.Current.DisplayPromptAsync("Xin vào nhóm",
            "Lời nhắn cho chủ nhóm (ví dụ trình độ của bạn):", "Gửi", "Hủy", maxLength: 200);
        if (msg == null) return;

        var error = await _svc.RequestJoinAsync(Id, msg);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa gửi được", error, "OK");
            return;
        }
        await Shell.Current.DisplayAlertAsync("Đã gửi", "Chủ nhóm sẽ xem và duyệt yêu cầu của bạn.", "OK");
        await LoadAsync();
    }

    [RelayCommand]
    private Task ApproveAsync(GroupRequestItem item) => ReviewAsync(item, true);

    [RelayCommand]
    private Task RejectAsync(GroupRequestItem item) => ReviewAsync(item, false);

    private async Task ReviewAsync(GroupRequestItem item, bool approve)
    {
        var error = await _svc.ReviewAsync(Id, item.Id, approve);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa làm được", error, "OK");
            return;
        }
        await LoadAsync();
    }

    [RelayCommand]
    private async Task RemoveAsync(GroupMemberItem member)
    {
        var yes = await Shell.Current.DisplayAlertAsync("Xóa thành viên", $"Xóa {member.Name} khỏi nhóm?", "Xóa", "Không");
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
        var yes = await Shell.Current.DisplayAlertAsync("Rời nhóm", "Bạn muốn rời nhóm này?", "Rời nhóm", "Không");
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
    private async Task DeleteAsync()
    {
        var yes = await Shell.Current.DisplayAlertAsync("Xóa nhóm",
            "Xóa nhóm này cùng toàn bộ tin nhắn? Việc này không hoàn tác được.", "Xóa", "Không");
        if (!yes) return;

        var error = await _svc.DeleteAsync(Id);
        if (error != null)
        {
            await Shell.Current.DisplayAlertAsync("Chưa xóa được", error, "OK");
            return;
        }
        await Shell.Current.GoToAsync("..");
    }
}