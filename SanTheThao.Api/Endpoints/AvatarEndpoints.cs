using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SanTheThao.Api.Data;

namespace SanTheThao.Api.Endpoints;

public static class AvatarEndpoints
{
    private const int MaxBytes = 8 * 1024 * 1024;

    public static void MapAvatarEndpoints(this WebApplication app)
    {
        // Ảnh gửi thẳng trong nội dung yêu cầu (không dùng form)
        app.MapPost("/api/auth/avatar", async (HttpRequest request, ClaimsPrincipal me, AppDbContext db, IWebHostEnvironment env) =>
        {
            var user = await FindAsync(me, db);
            if (user is null) return Results.Unauthorized();

            if (request.ContentLength > MaxBytes) return Results.BadRequest("Ảnh quá lớn, tối đa 8 MB.");

            using var ms = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await request.Body.ReadAsync(buffer)) > 0)
            {
                ms.Write(buffer, 0, read);
                if (ms.Length > MaxBytes) return Results.BadRequest("Ảnh quá lớn, tối đa 8 MB.");
            }
            var data = ms.ToArray();

            var ext = ImageExtension(data);
            if (ext is null) return Results.BadRequest("Chỉ nhận ảnh JPG, PNG hoặc WebP.");

            var dir = Path.Combine(env.ContentRootPath, "uploads", "avatars");
            Directory.CreateDirectory(dir);
            var fileName = $"avatar-{user.Id:N}-{Guid.NewGuid():N}{ext}";
            await File.WriteAllBytesAsync(Path.Combine(dir, fileName), data);

            DeleteOld(user.AvatarUrl, dir);
            user.AvatarUrl = "/uploads/avatars/" + fileName;
            await db.SaveChangesAsync();

            return Results.Ok(new { AvatarUrl = user.AvatarUrl });
        }).RequireAuthorization();

        app.MapDelete("/api/auth/avatar", async (ClaimsPrincipal me, AppDbContext db, IWebHostEnvironment env) =>
        {
            var user = await FindAsync(me, db);
            if (user is null) return Results.Unauthorized();

            DeleteOld(user.AvatarUrl, Path.Combine(env.ContentRootPath, "uploads", "avatars"));
            user.AvatarUrl = null;
            await db.SaveChangesAsync();
            return Results.Ok(new { AvatarUrl = (string?)null });
        }).RequireAuthorization();
    }

    private static Task<Models.AppUser?> FindAsync(ClaimsPrincipal me, AppDbContext db)
    {
        Guid.TryParse(me.FindFirst("sub")?.Value, out var id);
        return db.Users.FirstOrDefaultAsync(u => u.Id == id);
    }

    private static void DeleteOld(string? url, string dir)
    {
        if (string.IsNullOrEmpty(url)) return;
        var path = Path.Combine(dir, Path.GetFileName(url));
        if (File.Exists(path)) File.Delete(path);
    }

    private static string? ImageExtension(byte[] d)
    {
        if (d.Length > 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF) return ".jpg";
        if (d.Length > 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47) return ".png";
        if (d.Length > 12 && d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F'
                          && d[8] == 'W' && d[9] == 'E' && d[10] == 'B' && d[11] == 'P') return ".webp";
        return null;
    }
}