namespace SanTheThao.Api.Models;

public static class Pricing
{
    // Giá nền: cuối tuần, giờ cao điểm hoặc giá thường
    public static decimal HourPrice(Venue v, DateTime date, int hour)
    {
        var weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

        if (weekend && v.WeekendPricePerHour > 0) return v.WeekendPricePerHour;
        if (v.PeakPricePerHour > 0 && hour >= v.PeakStartHour && hour < v.PeakEndHour) return v.PeakPricePerHour;
        return v.PricePerHour;
    }

    // Giá sau khi áp các quy tắc giảm/tăng của chủ sân, làm tròn đến nghìn đồng
    public static (decimal Price, string Note) Adjusted(Venue v, DateTime date, int hour, IEnumerable<PriceRule> rules)
    {
        var basePrice = HourPrice(v, date, hour);
        var weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

        double mult = 1;
        var notes = new List<string>();
        foreach (var r in rules)
        {
            if (!r.IsActive || hour < r.FromHour || hour >= r.ToHour) continue;
            if (r.Days == "weekday" && weekend) continue;
            if (r.Days == "weekend" && !weekend) continue;
            if (r.DateFrom != null && date.Date < r.DateFrom.Value.Date) continue;
            if (r.DateTo != null && date.Date > r.DateTo.Value.Date) continue;

            mult *= 1 + r.Percent / 100.0;
            notes.Add($"{r.Name} {(r.Percent > 0 ? "+" : "")}{r.Percent}%");
        }

        mult = Math.Clamp(mult, 0.3, 3.0);
        var price = Math.Round(basePrice * (decimal)mult / 1000m, MidpointRounding.AwayFromZero) * 1000m;
        return (Math.Max(price, 1000m), string.Join(", ", notes));
    }
}