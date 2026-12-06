namespace SanTheThao.Api.Models;

public class PriceRule
{
    public int Id { get; set; }
    public int VenueId { get; set; }
    public string Name { get; set; } = "";
    public int Percent { get; set; }                 // âm là giảm, dương là tăng
    public string Days { get; set; } = "all";        // all, weekday, weekend
    public int FromHour { get; set; } = 6;
    public int ToHour { get; set; } = 22;
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public class VenueClosure
{
    public int Id { get; set; }
    public int VenueId { get; set; }
    public DateTime Date { get; set; }
    public int FromHour { get; set; }
    public int ToHour { get; set; }
    public string Reason { get; set; } = "Khác";
    public string Note { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public record PriceRuleRequest(string Name, int Percent, string Days, int FromHour, int ToHour, DateTime? DateFrom, DateTime? DateTo);
public record ClosureRequest(DateTime Date, int FromHour, int ToHour, string Reason, string? Note);
public record ClosureResult(int Affected);
public record HourInfoDto(int Hour, decimal Price, string Note, bool Booked, bool Closed);
public record RescheduleRequest(DateTime Date, List<int> Hours);