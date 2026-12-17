
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Models;
using static SanTheThao.Api.Models.Promotion;

namespace SanTheThao.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options)
{
    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingSlot> BookingSlots => Set<BookingSlot>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<OwnerApplication> OwnerApplications => Set<OwnerApplication>();
    public DbSet<VenueImage> VenueImages => Set<VenueImage>();
    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();
    public DbSet<PointTransaction> PointTransactions => Set<PointTransaction>();
    public DbSet<RecurringBooking> RecurringBookings => Set<RecurringBooking>();
    public DbSet<CostSplit> CostSplits => Set<CostSplit>();
    public DbSet<SplitMember> SplitMembers => Set<SplitMember>();
    public DbSet<MatchPost> MatchPosts => Set<MatchPost>();
    public DbSet<MatchJoin> MatchJoins => Set<MatchJoin>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<MatchMessage> MatchMessages => Set<MatchMessage>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<PriceRule> PriceRules => Set<PriceRule>();
    public DbSet<VenueClosure> VenueClosures => Set<VenueClosure>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamMatch> TeamMatches => Set<TeamMatch>();
    public DbSet<PlayGroup> PlayGroups => Set<PlayGroup>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<GroupJoinRequest> GroupJoinRequests => Set<GroupJoinRequest>();
    public DbSet<GroupSession> GroupSessions => Set<GroupSession>();
    public DbSet<SessionMember> SessionMembers => Set<SessionMember>();
    public DbSet<Tournament> Tournaments => Set<Tournament>();
    public DbSet<TournamentEntry> TournamentEntries => Set<TournamentEntry>();
    public DbSet<TournamentMatch> TournamentMatches => Set<TournamentMatch>();
    public DbSet<ChatBlock> ChatBlocks => Set<ChatBlock>();
    public DbSet<ChatReport> ChatReports => Set<ChatReport>();
    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();
    public DbSet<MessageHide> MessageHides => Set<MessageHide>();
    public DbSet<MessageStar> MessageStars => Set<MessageStar>();
    public DbSet<WalletEntry> WalletEntries => Set<WalletEntry>();
    public DbSet<Withdrawal> Withdrawals => Set<Withdrawal>();
    protected override void OnModelCreating(ModelBuilder mb)
    {
        base.OnModelCreating(mb);

        mb.Entity<Venue>(e =>
        {
            e.Property(v => v.PricePerHour).HasPrecision(18, 0);
            e.Property(v => v.PeakPricePerHour).HasPrecision(18, 0);
            e.Property(v => v.WeekendPricePerHour).HasPrecision(18, 0);
        });

        mb.Entity<Booking>()
            .Property(b => b.TotalPrice)
            .HasPrecision(18, 0);

        mb.Entity<AppUser>()
            .Property(u => u.Email)
            .HasMaxLength(256);

        mb.Entity<AppUser>()
            .HasIndex(u => u.Email)
            .IsUnique();

        // Một sân, một ngày, một giờ chỉ được có một đơn.
        mb.Entity<BookingSlot>()
            .HasIndex(s => new { s.VenueId, s.Date, s.Hour })
            .IsUnique();

        mb.Entity<Favorite>().HasIndex(f => new { f.UserId, f.VenueId }).IsUnique();

        mb.Entity<Venue>().HasData(
            new Venue
            {
                Id = 1,
                Name = "Sân cầu lông Thăng Long",
                Sport = "Cầu lông",
                Icon = "🏸",
                Address = "12 Láng Hạ",
                District = "Đống Đa",
                PricePerHour = 80000,
                PeakPricePerHour = 100000,
                WeekendPricePerHour = 110000,
                Rating = 4.6,
                ReviewCount = 128
            },
            new Venue
            {
                Id = 2,
                Name = "Pickleball Cầu Giấy",
                Sport = "Pickleball",
                Icon = "🏓",
                Address = "45 Trần Thái Tông",
                District = "Cầu Giấy",
                PricePerHour = 150000,
                PeakPricePerHour = 180000,
                WeekendPricePerHour = 200000,
                Rating = 4.8,
                ReviewCount = 64
            },
            new Venue
            {
                Id = 3,
                Name = "Tennis Tây Hồ",
                Sport = "Tennis",
                Icon = "🎾",
                Address = "8 Xuân Diệu",
                District = "Tây Hồ",
                PricePerHour = 220000,
                PeakPricePerHour = 260000,
                WeekendPricePerHour = 280000,
                Rating = 4.5,
                ReviewCount = 92
            },
            new Venue
            {
                Id = 4,
                Name = "Sân bóng rổ Hoàng Mai",
                Sport = "Bóng rổ",
                Icon = "🏀",
                Address = "101 Giải Phóng",
                District = "Hoàng Mai",
                PricePerHour = 120000,
                PeakPricePerHour = 140000,
                WeekendPricePerHour = 150000,
                Rating = 4.3,
                ReviewCount = 37
            },
            new Venue
            {
                Id = 5,
                Name = "Cầu lông Mỹ Đình",
                Sport = "Cầu lông",
                Icon = "🏸",
                Address = "20 Lê Đức Thọ",
                District = "Nam Từ Liêm",
                PricePerHour = 90000,
                PeakPricePerHour = 110000,
                WeekendPricePerHour = 120000,
                Rating = 4.7,
                ReviewCount = 210
            }
        );

        // Cấu hình giảm giá của đơn đặt sân.
        mb.Entity<Booking>()
            .Property(b => b.DiscountAmount)
            .HasPrecision(18, 0);

        // Mỗi đơn chỉ được đánh giá một lần.
        mb.Entity<Review>()
            .HasIndex(r => r.BookingId)
            .IsUnique();

        // Cấu hình mã khuyến mãi.
        mb.Entity<Promotion>(e =>
        {
            e.Property(p => p.Code)
                .HasMaxLength(50);

            e.HasIndex(p => p.Code)
                .IsUnique();

            e.Property(p => p.MaxDiscount)
                .HasPrecision(18, 0);

            e.Property(p => p.MinTotal)
                .HasPrecision(18, 0);
        });

        // Dữ liệu khuyến mãi mẫu.
        mb.Entity<Promotion>().HasData(
            new Promotion
            {
                Id = 1,
                Code = "WELCOME10",
                Description = "Giảm 10% (tối đa 30.000 đ)",
                PercentOff = 10,
                MaxDiscount = 30000,
                ValidFrom = new DateTime(2026, 1, 1),
                ValidTo = new DateTime(2030, 12, 31)
            },
            new Promotion
            {
                Id = 2,
                Code = "SAN20",
                Description = "Giảm 20% cho đơn từ 200.000 đ (tối đa 50.000 đ)",
                PercentOff = 20,
                MaxDiscount = 50000,
                MinTotal = 200000,
                UsageLimit = 100,
                ValidFrom = new DateTime(2026, 1, 1),
                ValidTo = new DateTime(2030, 12, 31)
            }
        );
        mb.Entity<VenueImage>().HasIndex(i => i.VenueId);

        mb.Entity<AppUser>().Property(u => u.Phone).HasMaxLength(20);
        mb.Entity<AppUser>().HasIndex(u => u.Phone).IsUnique();

        mb.Entity<OtpCode>().Property(o => o.CodeHash).HasMaxLength(64);
        mb.Entity<OtpCode>().HasIndex(o => new { o.UserId, o.CreatedAt });
        mb.Entity<PointTransaction>().HasIndex(t => t.UserId);
        mb.Entity<PointTransaction>().HasIndex(t => t.BookingId).IsUnique();   // mỗi đơn cộng điểm một lần

        mb.Entity<RecurringBooking>().HasIndex(r => r.UserId);

        mb.Entity<CostSplit>().Property(s => s.Total).HasPrecision(18, 0);
        mb.Entity<CostSplit>().HasIndex(s => s.BookingId).IsUnique();
        mb.Entity<SplitMember>().Property(m => m.Amount).HasPrecision(18, 0);

        mb.Entity<MatchPost>().Property(m => m.CostPerPerson).HasPrecision(18, 0);
        mb.Entity<MatchJoin>().HasIndex(j => new { j.MatchId, j.UserId }).IsUnique();
        mb.Entity<Notification>().HasIndex(n => new { n.UserId, n.Id });

        mb.Entity<MatchMessage>().Property(m => m.Text).HasMaxLength(1000);
        mb.Entity<MatchMessage>().HasIndex(m => new { m.MatchId, m.Id });
        mb.Entity<Booking>().Property(b => b.PaymentMethod).HasMaxLength(20).HasDefaultValue("cash");
        mb.Entity<Booking>().Property(b => b.PaymentStatus).HasMaxLength(30).HasDefaultValue("Thanh toán tại sân");

        mb.Entity<PaymentTransaction>().Property(t => t.Amount).HasPrecision(18, 0);
        mb.Entity<PaymentTransaction>().Property(t => t.TxnRef).HasMaxLength(64);
        mb.Entity<PaymentTransaction>().HasIndex(t => t.TxnRef).IsUnique();
        mb.Entity<PaymentTransaction>().HasIndex(t => t.BookingId);
        mb.Entity<PriceRule>().Property(r => r.Name).HasMaxLength(40);
        mb.Entity<PriceRule>().Property(r => r.Days).HasMaxLength(10);
        mb.Entity<PriceRule>().HasIndex(r => r.VenueId);
        mb.Entity<VenueClosure>().Property(c => c.Reason).HasMaxLength(20);
        mb.Entity<VenueClosure>().Property(c => c.Note).HasMaxLength(200);
        mb.Entity<VenueClosure>().HasIndex(c => new { c.VenueId, c.Date });
        mb.Entity<Booking>().Property(b => b.RescheduleReason).HasMaxLength(200);
        mb.Entity<AppUser>().Property(u => u.AvatarUrl).HasMaxLength(300);
        mb.Entity<Team>().Property(t => t.Name).HasMaxLength(40);
        mb.Entity<Team>().Property(t => t.Sport).HasMaxLength(20);
        mb.Entity<Team>().Property(t => t.Code).HasMaxLength(8);
        mb.Entity<Team>().HasIndex(t => t.Name).IsUnique();
        mb.Entity<Team>().HasIndex(t => t.Code).IsUnique();
        mb.Entity<TeamMember>().HasIndex(m => new { m.TeamId, m.UserId }).IsUnique();
        mb.Entity<TeamMember>().HasIndex(m => m.UserId);
        mb.Entity<TeamMatch>().Property(m => m.Sport).HasMaxLength(20);
        mb.Entity<TeamMatch>().Property(m => m.Note).HasMaxLength(200);
        mb.Entity<TeamMatch>().Property(m => m.Status).HasMaxLength(20);
        mb.Entity<TeamMatch>().HasIndex(m => m.ChallengerId);
        mb.Entity<TeamMatch>().HasIndex(m => m.OpponentId);
        mb.Entity<PlayGroup>().Property(g => g.Name).HasMaxLength(40);
        mb.Entity<PlayGroup>().Property(g => g.Sport).HasMaxLength(20);
        mb.Entity<PlayGroup>().Property(g => g.Description).HasMaxLength(200);
        mb.Entity<PlayGroup>().Property(g => g.Code).HasMaxLength(8);
        mb.Entity<PlayGroup>().HasIndex(g => g.Code).IsUnique();
        mb.Entity<GroupMember>().HasIndex(m => new { m.GroupId, m.UserId }).IsUnique();
        mb.Entity<GroupMember>().HasIndex(m => m.UserId);
        mb.Entity<GroupJoinRequest>().Property(r => r.Message).HasMaxLength(200);
        mb.Entity<GroupJoinRequest>().HasIndex(r => new { r.GroupId, r.UserId });
        mb.Entity<GroupSession>().Property(s => s.Status).HasMaxLength(10);
        mb.Entity<GroupSession>().Property(s => s.CancelReason).HasMaxLength(200);
        mb.Entity<GroupSession>().Property(s => s.TotalPrice).HasPrecision(18, 0);
        mb.Entity<GroupSession>().Property(s => s.PricePerPerson).HasPrecision(18, 0);
        mb.Entity<GroupSession>().HasIndex(s => new { s.GroupId, s.Status });
        mb.Entity<SessionMember>().Property(m => m.Status).HasMaxLength(20);
        mb.Entity<SessionMember>().Property(m => m.Amount).HasPrecision(18, 0);
        mb.Entity<SessionMember>().HasIndex(m => new { m.SessionId, m.UserId });
        mb.Entity<PaymentTransaction>().Property(t => t.Kind).HasMaxLength(10).HasDefaultValue("booking");
        mb.Entity<Tournament>().Property(t => t.Name).HasMaxLength(40);
        mb.Entity<Tournament>().Property(t => t.Sport).HasMaxLength(20);
        mb.Entity<Tournament>().Property(t => t.Description).HasMaxLength(200);
        mb.Entity<Tournament>().Property(t => t.Status).HasMaxLength(12);
        mb.Entity<Tournament>().HasIndex(t => t.Status);
        mb.Entity<TournamentEntry>().HasIndex(e => new { e.TournamentId, e.GroupId }).IsUnique();
        mb.Entity<TournamentMatch>().Property(m => m.Status).HasMaxLength(14);
        mb.Entity<TournamentMatch>().HasIndex(m => m.TournamentId);
        mb.Entity<MatchMessage>().Property(m => m.ImageUrl).HasMaxLength(300);

        mb.Entity<ChatBlock>().HasIndex(b => new { b.UserId, b.BlockedUserId }).IsUnique();

        mb.Entity<ChatReport>().Property(r => r.Reason).HasMaxLength(300);
        mb.Entity<ChatReport>().Property(r => r.MessageText).HasMaxLength(1000);
        mb.Entity<ChatReport>().HasIndex(r => new { r.ReporterId, r.MessageId });

        mb.Entity<DeviceToken>().Property(d => d.Token).HasMaxLength(400);
        mb.Entity<DeviceToken>().HasIndex(d => d.Token).IsUnique();
        mb.Entity<DeviceToken>().HasIndex(d => d.UserId);
        mb.Entity<MatchMessage>().Property(m => m.Kind).HasMaxLength(12).HasDefaultValue("text");
        mb.Entity<MatchMessage>().HasIndex(m => new { m.MatchId, m.IsPinned });
        mb.Entity<MessageHide>().HasIndex(h => new { h.UserId, h.MessageId }).IsUnique();
        mb.Entity<MessageHide>().HasIndex(h => new { h.UserId, h.GroupId });
        mb.Entity<MessageStar>().HasIndex(s => new { s.UserId, s.MessageId }).IsUnique();
        mb.Entity<MessageStar>().HasIndex(s => new { s.UserId, s.GroupId });
        mb.Entity<PlayGroup>().Property(g => g.AvatarUrl).HasMaxLength(300);
        mb.Entity<GroupMember>().Property(m => m.Role).HasMaxLength(10).HasDefaultValue("Member");
        mb.Entity<MatchMessage>().Property(m => m.MediaUrl).HasMaxLength(300);
        mb.Entity<WalletEntry>().Property(e => e.Type).HasMaxLength(20);
        mb.Entity<WalletEntry>().Property(e => e.Note).HasMaxLength(200);
        mb.Entity<WalletEntry>().Property(e => e.Amount).HasPrecision(18, 0);
        mb.Entity<WalletEntry>().HasIndex(e => e.OwnerId);
        // Mỗi đơn chỉ được ghi sổ một lần cho mỗi loại khoản
        mb.Entity<WalletEntry>().HasIndex(e => new { e.BookingId, e.Type }).IsUnique().HasFilter("[BookingId] IS NOT NULL");

        mb.Entity<Withdrawal>().Property(w => w.Amount).HasPrecision(18, 0);
        mb.Entity<Withdrawal>().Property(w => w.BankName).HasMaxLength(40);
        mb.Entity<Withdrawal>().Property(w => w.AccountNumber).HasMaxLength(19);
        mb.Entity<Withdrawal>().Property(w => w.AccountName).HasMaxLength(60);
        mb.Entity<Withdrawal>().Property(w => w.Status).HasMaxLength(12);
        mb.Entity<Withdrawal>().Property(w => w.AdminNote).HasMaxLength(200);
        mb.Entity<Withdrawal>().HasIndex(w => new { w.OwnerId, w.Status });
    }
}
