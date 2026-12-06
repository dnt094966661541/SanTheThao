using Microsoft.Maui.Graphics;

namespace SanTheThao.Models;

public class HourInfo
{
    public int Hour { get; set; }
    public decimal Price { get; set; }
    public string Note { get; set; } = "";
    public bool Booked { get; set; }
    public bool Closed { get; set; }
}

public class PriceRuleItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Percent { get; set; }
    public string Days { get; set; } = "all";
    public int FromHour { get; set; }
    public int ToHour { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public bool IsActive { get; set; }

    public string Title => $"{Name} · {(Percent > 0 ? "tăng" : "giảm")} {Math.Abs(Percent)}%";
    public string Detail =>
        $"{Days switch { "weekday" => "Ngày thường", "weekend" => "Cuối tuần", _ => "Mọi ngày" }} · {FromHour:00}:00-{ToHour:00}:00" +
        (DateFrom != null && DateTo != null ? $" · {DateFrom:dd/MM}-{DateTo:dd/MM/yyyy}" : "");
    public string StatusText => IsActive ? "Đang bật" : "Đã tắt";
    public string ToggleText => IsActive ? "Tắt" : "Bật";
    public Color StatusColor => Color.FromArgb(IsActive ? "#1B8A3A" : "#6B7280");
    public Color PercentColor => Color.FromArgb(Percent > 0 ? "#D32F2F" : "#1B8A3A");
}

public class ClosureItem
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public int FromHour { get; set; }
    public int ToHour { get; set; }
    public string Reason { get; set; } = "";
    public string Note { get; set; } = "";

    public string Title => $"{Date:dd/MM/yyyy} · {FromHour:00}:00-{ToHour:00}:00";
    public string Detail => (Reason switch { "Mưa" => "🌧️ Mưa", "Bảo trì" => "🔧 Bảo trì", _ => "⛔ Đóng cửa" }) +
                            (string.IsNullOrWhiteSpace(Note) ? "" : $" · {Note}");
}

public class ClosureResult
{
    public int Affected { get; set; }
}