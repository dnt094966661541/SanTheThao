namespace SanTheThao.Api.Models;

public class MatchMessage
{
    public int Id { get; set; }
    public Guid MatchId { get; set; }                 // mã nhóm
    public Guid UserId { get; set; }
    public string Kind { get; set; } = "text";        // text, video, voice, location, session, system
    public Guid? SessionId { get; set; }
    public string Text { get; set; } = "";
    public string? ImageUrl { get; set; }
    public string? MediaUrl { get; set; }             // tệp video hoặc ghi âm
    public int DurationSec { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public bool IsPinned { get; set; }
    public DateTime? PinnedAt { get; set; }
    public DateTime? RecalledAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

// Xóa tin "với tôi"
public class MessageHide
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public Guid GroupId { get; set; }
    public int MessageId { get; set; }
}

// Đánh dấu quan trọng (riêng từng người)
public class MessageStar
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public Guid GroupId { get; set; }
    public int MessageId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public record SendChatRequest(string Text);
public record SendLocationRequest(double Latitude, double Longitude, string? Note);

public record ChatMessageDto(int Id, Guid UserId, string UserName, string Kind, Guid? SessionId, string Text,
    string? ImageUrl, string? MediaUrl, int DurationSec, double? Latitude, double? Longitude, DateTime CreatedAt,
    bool IsMine, bool IsRecalled, bool IsPinned, bool IsStarred, bool CanRecall);

public record ChatResponse(List<ChatMessageDto> Messages, bool CanSend, int ParticipantCount, string Title,
    List<ChatMessageDto> Pinned, string MyRole, string? AvatarUrl);