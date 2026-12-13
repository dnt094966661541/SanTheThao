using Microsoft.Maui.Graphics;

namespace SanTheThao.Models;

public class BlockedUser
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    public string DateText => $"Đã chặn từ {CreatedAt:dd/MM/yyyy}";
}

public class AdminReport
{
    public int Id { get; set; }
    public string ReporterName { get; set; } = "";
    public string ReportedName { get; set; } = "";
    public Guid ReportedUserId { get; set; }
    public string MessageText { get; set; } = "";
    public string? ImageUrl { get; set; }
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "";
    public string? AdminNote { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool ReportedLocked { get; set; }

    public bool IsNew => Status == "Mới";
    public bool CanLock => IsNew && !ReportedLocked;
    public bool HasText => !string.IsNullOrWhiteSpace(MessageText);
    public bool HasImage => !string.IsNullOrWhiteSpace(ImageUrl);
    public bool HasAdminNote => !string.IsNullOrWhiteSpace(AdminNote);
    public string? FullImageUrl => HasImage ? SanTheThao.Services.ApiConfig.BaseUrl + ImageUrl : null;
    public string DateText => CreatedAt.ToString("dd/MM/yyyy HH:mm");
    public string LockedText => ReportedLocked ? "Tài khoản này đã bị khóa" : "";
    public bool IsLockedShown => ReportedLocked;

    public Color StatusColor => Color.FromArgb(IsNew ? "#B7791F" : "#1B8A3A");
    public Color StatusBackColor => Color.FromArgb(IsNew ? "#FEF3D7" : "#E8F5EC");
}