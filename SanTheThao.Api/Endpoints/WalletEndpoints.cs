using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;
using SanTheThao.Api.Models;
using SanTheThao.Api.Services;

namespace SanTheThao.Api.Endpoints;

public static class WalletEndpoints
{
    public static void MapWalletEndpoints(this WebApplication app)
    {
        // ----- Chủ sân -----
        var g = app.MapGroup("/api/owner/wallet").RequireAuthorization(p => p.RequireRole("Owner"));

        g.MapGet("/", async (ClaimsPrincipal me, AppDbContext db, IConfiguration config) =>
        {
            var uid = UserIdOf(me);
            await WalletService.SettleAsync(db, uid, WalletService.FeePercent(config));
            return Results.Ok(await BuildAsync(db, uid, config));
        });

        g.MapPost("/withdraw", async (WithdrawRequest req, ClaimsPrincipal me, AppDbContext db, IConfiguration config) =>
        {
            var uid = UserIdOf(me);
            await WalletService.SettleAsync(db, uid, WalletService.FeePercent(config));

            var min = WalletService.MinWithdraw(config);
            var amount = Math.Round(req.Amount, 0);
            var bank = (req.BankName ?? "").Trim();
            var account = new string((req.AccountNumber ?? "").Where(char.IsDigit).ToArray());
            var holder = (req.AccountName ?? "").Trim();

            if (amount < min) return Results.BadRequest($"Số tiền rút tối thiểu là {min:N0} đ.");
            if (bank.Length is < 2 or > 40) return Results.BadRequest("Bạn hãy chọn ngân hàng.");
            if (account.Length is < 6 or > 19) return Results.BadRequest("Số tài khoản gồm 6 đến 19 chữ số.");
            if (holder.Length is < 3 or > 60) return Results.BadRequest("Bạn hãy nhập tên chủ tài khoản.");
            if (await db.Withdrawals.AnyAsync(w => w.OwnerId == uid && w.Status == "Chờ duyệt"))
                return Results.BadRequest("Bạn đang có một yêu cầu rút tiền chờ duyệt. Hãy chờ hoặc hủy yêu cầu đó.");

            await using var tx = await db.Database.BeginTransactionAsync();

            var balance = await db.WalletEntries.Where(e => e.OwnerId == uid).SumAsync(e => (decimal?)e.Amount) ?? 0;
            if (amount > balance)
                return Results.BadRequest($"Số dư không đủ. Bạn rút được tối đa {Math.Max(0, balance):N0} đ.");

            var w = new Withdrawal { OwnerId = uid, Amount = amount, BankName = bank, AccountNumber = account, AccountName = holder };
            db.Withdrawals.Add(w);
            await db.SaveChangesAsync();

            db.WalletEntries.Add(new WalletEntry
            {
                OwnerId = uid,
                Type = "Rút tiền",
                Amount = -amount,
                WithdrawalId = w.Id,
                Note = $"Rút về {bank} {account}"
            });

            var ownerName = await db.Users.AsNoTracking().Where(u => u.Id == uid).Select(u => u.FullName).FirstOrDefaultAsync() ?? "Chủ sân";
            var admins = await db.Users.Where(u => u.Role == "Admin").Select(u => u.Id).ToListAsync();
            foreach (var a in admins)
                Notify.Add(db, a, "wallet", "Có yêu cầu rút tiền", $"{ownerName} xin rút {amount:N0} đ về {bank}.", "AdminWithdrawals");

            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.Ok();
        });

        g.MapPost("/withdrawals/{id:int}/cancel", async (int id, ClaimsPrincipal me, AppDbContext db) =>
        {
            var uid = UserIdOf(me);
            var w = await db.Withdrawals.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == uid);
            if (w is null) return Results.NotFound();
            if (w.Status != "Chờ duyệt") return Results.BadRequest("Yêu cầu này đã được xử lý nên không hủy được.");

            w.Status = "Đã hủy";
            w.ProcessedAt = DateTime.Now;
            db.WalletEntries.Add(new WalletEntry
            {
                OwnerId = uid,
                Type = "Hoàn lại",
                Amount = w.Amount,
                WithdrawalId = w.Id,
                Note = "Bạn đã hủy yêu cầu rút tiền"
            });
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        // ----- Quản trị viên -----
        var admin = app.MapGroup("/api/admin/withdrawals").RequireAuthorization(p => p.RequireRole("Admin"));

        admin.MapGet("/", async (AppDbContext db) =>
        {
            var pending = await db.Withdrawals.AsNoTracking().Where(w => w.Status == "Chờ duyệt").OrderBy(w => w.CreatedAt).ToListAsync();
            var recent = await db.Withdrawals.AsNoTracking().Where(w => w.Status != "Chờ duyệt")
                .OrderByDescending(w => w.ProcessedAt).Take(30).ToListAsync();
            var all = pending.Concat(recent).ToList();

            var ownerIds = all.Select(w => w.OwnerId).Distinct().ToList();
            var names = await db.Users.AsNoTracking().Where(u => ownerIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);

            var fees = -(await db.WalletEntries.Where(e => e.Type == "Phí nền tảng").SumAsync(e => (decimal?)e.Amount) ?? 0);

            return Results.Ok(new AdminWithdrawalsDto(
                all.Select(w => ToDto(w, names.GetValueOrDefault(w.OwnerId, "Chủ sân"))).ToList(), fees, pending.Count));
        });

        admin.MapPost("/{id:int}/paid", async (int id, ProcessWithdrawalRequest req, AppDbContext db) =>
        {
            var w = await db.Withdrawals.FirstOrDefaultAsync(x => x.Id == id);
            if (w is null) return Results.NotFound();
            if (w.Status != "Chờ duyệt") return Results.BadRequest("Yêu cầu này đã được xử lý.");

            var note = (req.Note ?? "").Trim();
            w.Status = "Đã chuyển";
            w.AdminNote = note == "" ? null : note[..Math.Min(note.Length, 200)];
            w.ProcessedAt = DateTime.Now;

            Notify.Add(db, w.OwnerId, "wallet", "Đã chuyển tiền cho bạn",
                $"Đã chuyển {w.Amount:N0} đ về {w.BankName} {w.AccountNumber}." + (w.AdminNote == null ? "" : $" Ghi chú: {w.AdminNote}"),
                "Wallet");
            await db.SaveChangesAsync();
            return Results.Ok();
        });

        admin.MapPost("/{id:int}/reject", async (int id, ProcessWithdrawalRequest req, AppDbContext db) =>
        {
            var w = await db.Withdrawals.FirstOrDefaultAsync(x => x.Id == id);
            if (w is null) return Results.NotFound();
            if (w.Status != "Chờ duyệt") return Results.BadRequest("Yêu cầu này đã được xử lý.");

            var note = (req.Note ?? "").Trim();
            if (note.Length < 3) return Results.BadRequest("Bạn hãy ghi lý do từ chối.");

            w.Status = "Từ chối";
            w.AdminNote = note[..Math.Min(note.Length, 200)];
            w.ProcessedAt = DateTime.Now;
            db.WalletEntries.Add(new WalletEntry
            {
                OwnerId = w.OwnerId,
                Type = "Hoàn lại",
                Amount = w.Amount,
                WithdrawalId = w.Id,
                Note = "Yêu cầu rút tiền bị từ chối"
            });

            Notify.Add(db, w.OwnerId, "wallet", "Yêu cầu rút tiền bị từ chối",
                $"Lý do: {w.AdminNote}. Số tiền {w.Amount:N0} đ đã được hoàn lại vào ví.", "Wallet");
            await db.SaveChangesAsync();
            return Results.Ok();
        });
    }

    private static async Task<WalletDto> BuildAsync(AppDbContext db, Guid uid, IConfiguration config)
    {
        var percent = WalletService.FeePercent(config);
        var entries = await db.WalletEntries.AsNoTracking().Where(e => e.OwnerId == uid).OrderByDescending(e => e.Id).ToListAsync();
        var withdrawals = await db.Withdrawals.AsNoTracking().Where(w => w.OwnerId == uid)
            .OrderByDescending(w => w.CreatedAt).Take(20).ToListAsync();
        var withdrawn = await db.Withdrawals.Where(w => w.OwnerId == uid && w.Status == "Đã chuyển")
            .SumAsync(w => (decimal?)w.Amount) ?? 0;
        var name = await db.Users.AsNoTracking().Where(u => u.Id == uid).Select(u => u.FullName).FirstOrDefaultAsync() ?? "";

        return new WalletDto(
            entries.Sum(e => e.Amount),
            await WalletService.PendingOnlineAsync(db, uid, percent),
            entries.Where(e => e.Type == "Thu online").Sum(e => e.Amount),
            -entries.Where(e => e.Type == "Phí nền tảng").Sum(e => e.Amount),
            withdrawn, percent, WalletService.MinWithdraw(config),
            withdrawals.Any(w => w.Status == "Chờ duyệt"),
            entries.Take(40).Select(e => new WalletEntryDto(e.Id, e.Type, e.Amount, e.Note, e.CreatedAt)).ToList(),
            withdrawals.Select(w => ToDto(w, name)).ToList());
    }

    private static WithdrawalDto ToDto(Withdrawal w, string ownerName) =>
        new(w.Id, ownerName, w.Amount, w.BankName, w.AccountNumber, w.AccountName, w.Status, w.AdminNote, w.CreatedAt, w.ProcessedAt);

    private static Guid UserIdOf(ClaimsPrincipal p) =>
        Guid.TryParse(p.FindFirst("sub")?.Value, out var id) ? id : Guid.Empty;
}