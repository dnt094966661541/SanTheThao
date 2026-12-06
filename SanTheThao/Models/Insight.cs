namespace SanTheThao.Models;

public class InsightItem
{
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public int? VenueId { get; set; }
    public string? VenueName { get; set; }
    public int Percent { get; set; }
    public string? Days { get; set; }
    public int FromHour { get; set; }
    public int ToHour { get; set; }
    public int Priority { get; set; }

    public string Icon => Kind switch { "rule" => Percent < 0 ? "📉" : "📈", "promo" => "🎁", _ => "💡" };
    public bool CanApply => Kind is "rule" or "promo";
    public string ApplyText => Kind == "promo"
        ? $"Tạo mã giảm {Percent}%"
        : $"Tạo quy tắc {(Percent < 0 ? "giảm" : "tăng")} {Math.Abs(Percent)}%";
}