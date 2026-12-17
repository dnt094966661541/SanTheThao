using SanTheThao.Views;
using Microsoft.Extensions.DependencyInjection;
using SanTheThao.Services;

namespace SanTheThao
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
        }

        static AppShell()
        {
            Routing.RegisterRoute("VenueDetail", typeof(VenueDetailPage));
            Routing.RegisterRoute("BookSlot", typeof(BookingPage));
            Routing.RegisterRoute("VenueEdit", typeof(VenueEditPage));
            Routing.RegisterRoute("OwnerBookings", typeof(OwnerBookingsPage));
            Routing.RegisterRoute("Revenue", typeof(RevenuePage));
            Routing.RegisterRoute("BookingQr", typeof(BookingQrPage));
            Routing.RegisterRoute("OwnerPromos", typeof(OwnerPromosPage));
            Routing.RegisterRoute("PromoEdit", typeof(PromoEditPage));
            Routing.RegisterRoute("ChangePassword", typeof(ChangePasswordPage));
            Routing.RegisterRoute("ScanCheckIn", typeof(ScanCheckInPage));
            Routing.RegisterRoute("OwnerApply", typeof(OwnerApplyPage));
            Routing.RegisterRoute("AdminApplications", typeof(AdminApplicationsPage));
            Routing.RegisterRoute("Otp", typeof(OtpPage));

            Routing.RegisterRoute("Loyalty", typeof(LoyaltyPage));
            Routing.RegisterRoute("Recurring", typeof(RecurringPage));
            Routing.RegisterRoute("Split", typeof(SplitPage));
            Routing.RegisterRoute("MatchDetail", typeof(MatchDetailPage));
            Routing.RegisterRoute("MatchCreate", typeof(MatchCreatePage));
            Routing.RegisterRoute("Notifications", typeof(NotificationsPage));
            Routing.RegisterRoute("MatchChat", typeof(ChatPage));
            Routing.RegisterRoute("Payment", typeof(PaymentPage));
            Routing.RegisterRoute("ForgotPassword", typeof(ForgotPasswordPage));
            Routing.RegisterRoute("PriceRules", typeof(PriceRulesPage));
            Routing.RegisterRoute("Closures", typeof(ClosuresPage));
            Routing.RegisterRoute("Reschedule", typeof(ReschedulePage));
            Routing.RegisterRoute("Teams", typeof(TeamsPage));
            Routing.RegisterRoute("TeamDetail", typeof(TeamDetailPage));
            Routing.RegisterRoute("Challenge", typeof(ChallengePage));
            Routing.RegisterRoute("OwnerInsights", typeof(OwnerInsightsPage));
            Routing.RegisterRoute("SplitQr", typeof(SplitQrPage));
            Routing.RegisterRoute("GroupDetail", typeof(GroupDetailPage));
            Routing.RegisterRoute("GroupCreate", typeof(GroupCreatePage));
            Routing.RegisterRoute("SessionCreate", typeof(SessionCreatePage));
            Routing.RegisterRoute("SessionPay", typeof(SessionPayPage));
            Routing.RegisterRoute("AdminRefunds", typeof(AdminRefundsPage));
            Routing.RegisterRoute("Tournaments", typeof(TournamentsPage));
            Routing.RegisterRoute("TournamentCreate", typeof(TournamentCreatePage));
            Routing.RegisterRoute("TournamentDetail", typeof(TournamentDetailPage));
            Routing.RegisterRoute("Wallet", typeof(WalletPage));
            Routing.RegisterRoute("Withdraw", typeof(WithdrawPage));
            Routing.RegisterRoute("AdminWithdrawals", typeof(AdminWithdrawalsPage));
        }

        // Chủ sân thấy tab Quản lý, quản trị viên thấy tab Quản trị
        // (mỗi vai trò chỉ có tối đa 5 tab để vừa thanh tab của Android)
        public void ApplyRole(string? role)
        {
            OwnerTab.IsVisible = role == "Owner";
            AdminTab.IsVisible = role == "Admin";

            var notifications = Handler?.MauiContext?.Services.GetService<INotificationService>();
            if (role == null) notifications?.StopPolling();
            else notifications?.StartPolling();
        }

        // Chuyển sang một tab khác và đưa tab đang đứng về trang gốc,
        // để lần sau bấm vào tab đó thấy trang đầu chứ không phải trang đang dở
        public static async Task GoToTabAsync(string tabRoute)
        {
            try
            {
                var nav = Shell.Current.Navigation;
                if (nav.NavigationStack.Count > 1)
                    await nav.PopToRootAsync(false);
            }
            catch (Exception)
            {
                // Không dọn được thì vẫn chuyển tab bình thường
            }

            await Shell.Current.GoToAsync($"//{tabRoute}");
        }

        // Đóng toàn bộ trang đã mở và dựng lại app từ màn đăng nhập
        public static void ResetToLogin()
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                var window = Application.Current?.Windows.FirstOrDefault();
                if (window != null) window.Page = new AppShell();
            });
        }
    }
}