using Android.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Maui.Graphics;
using System.Globalization;

namespace SanTheThao.Models;

public partial class ChatMessage : ObservableObject
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = "";
    public string Kind { get; set; } = "text";
    public Guid? SessionId { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsMine { get; set; }
    public int DurationSec { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownText))]
    [NotifyPropertyChangedFor(nameof(HasText))]
    [NotifyPropertyChangedFor(nameof(PreviewText))]
    private string text = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImage))]
    [NotifyPropertyChangedFor(nameof(FullImageUrl))]
    [NotifyPropertyChangedFor(nameof(PreviewText))]
    private string? imageUrl;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullMediaUrl))]
    private string? mediaUrl;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownText))]
    [NotifyPropertyChangedFor(nameof(HasText))]
    [NotifyPropertyChangedFor(nameof(HasImage))]
    [NotifyPropertyChangedFor(nameof(IsVideo))]
    [NotifyPropertyChangedFor(nameof(IsVoice))]
    [NotifyPropertyChangedFor(nameof(IsLocation))]
    [NotifyPropertyChangedFor(nameof(BubbleColor))]
    [NotifyPropertyChangedFor(nameof(TextColor))]
    [NotifyPropertyChangedFor(nameof(PreviewText))]
    private bool isRecalled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Marks))]
    [NotifyPropertyChangedFor(nameof(HasMarks))]
    private bool isPinned;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Marks))]
    [NotifyPropertyChangedFor(nameof(HasMarks))]
    private bool isStarred;

    [ObservableProperty] private bool canRecall;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayIcon))]
    private bool isPlaying;

    public bool IsSession => Kind == "session";
    public bool IsSystem => Kind == "system";
    public bool IsNormal => !IsSession && !IsSystem;
    public bool ShowName => IsNormal && !IsMine;

    public bool IsVideo => Kind == "video" && !IsRecalled;
    public bool IsVoice => Kind == "voice" && !IsRecalled;
    public bool IsLocation => Kind == "location" && !IsRecalled && Latitude != null && Longitude != null;

    public string ShownText => IsRecalled ? "Tin nhắn đã được thu hồi" : Text;
    // Chữ trong bong bóng: không hiện với video, thoại, vị trí (chúng có khung riêng)
    public bool HasText => !IsVideo && !IsVoice && !IsLocation && !string.IsNullOrWhiteSpace(ShownText);
    public bool HasImage => !IsRecalled && !string.IsNullOrWhiteSpace(ImageUrl);
    public string? FullImageUrl => HasImage ? SanTheThao.Services.ApiConfig.BaseUrl + ImageUrl : null;
    public string? FullMediaUrl => string.IsNullOrWhiteSpace(MediaUrl) ? null : SanTheThao.Services.ApiConfig.BaseUrl + MediaUrl;

    public string PlayIcon => IsPlaying ? "⏹" : "▶";
    public string VoiceText => $"Tin nhắn thoại · {DurationSec / 60}:{DurationSec % 60:00}";
    public string LocationText =>
        (string.IsNullOrWhiteSpace(Text) ? "" : Text + "\n") +
        $"{Latitude?.ToString("0.00000", CultureInfo.InvariantCulture)}, {Longitude?.ToString("0.00000", CultureInfo.InvariantCulture)}";

    // Dòng ngắn dùng cho tin đã ghim
    public string PreviewText => IsRecalled ? ShownText : Kind switch
    {
        "video" => "🎬 Video",
        "voice" => "🎤 Tin nhắn thoại",
        "location" => "📍 Vị trí",
        _ => !string.IsNullOrWhiteSpace(Text) ? Text : !string.IsNullOrWhiteSpace(ImageUrl) ? "📷 Ảnh" : ""
    };

    public string Marks => (IsPinned ? "📌 " : "") + (IsStarred ? "⭐" : "");
    public bool HasMarks => IsPinned || IsStarred;

    public LayoutOptions Align => IsMine ? LayoutOptions.End : LayoutOptions.Start;
    public Color BubbleColor => Color.FromArgb(IsRecalled ? "#E5E7EB" : IsMine ? "#1B8A3A" : "#FFFFFF");
    public Color TextColor => Color.FromArgb(IsRecalled ? "#6B7280" : IsMine ? "#FFFFFF" : "#222222");
    public Color TimeColor => Color.FromArgb(IsRecalled ? "#9CA3AF" : IsMine ? "#DDF2E3" : "#9CA3AF");

    public string TimeText => CreatedAt.Date == DateTime.Today
        ? CreatedAt.ToString("HH:mm")
        : CreatedAt.ToString("dd/MM HH:mm");

    // Cập nhật tại chỗ khi máy chủ báo tin đã đổi (thu hồi, ghim...) để danh sách không nhảy
    public void UpdateFrom(ChatMessage o)
    {
        Text = o.Text;
        ImageUrl = o.ImageUrl;
        MediaUrl = o.MediaUrl;
        IsRecalled = o.IsRecalled;
        IsPinned = o.IsPinned;
        IsStarred = o.IsStarred;
        CanRecall = o.CanRecall;
    }
}

public class ChatState
{
    public List<ChatMessage> Messages { get; set; } = new();
    public bool CanSend { get; set; }
    public int ParticipantCount { get; set; }
    public string Title { get; set; } = "";
    public List<ChatMessage> Pinned { get; set; } = new();
    public string MyRole { get; set; } = "";
    public string? AvatarUrl { get; set; }
}