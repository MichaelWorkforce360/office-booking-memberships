using System.Globalization;

namespace OfficeBooking.Localization;

/// <summary>Date and time formats for the current language.</summary>
public static class Formats
{
    private static CultureInfo Culture => Text.Culture(Text.CurrentLanguage);

    private static bool Chinese => Text.CurrentLanguage == "zh";

    /// <summary>"2026年12月7日" or "7 Dec 2026".</summary>
    public static string Date(DateOnly date) => Date(date, Text.CurrentLanguage);

    public static string Date(DateOnly date, string language) =>
        date.ToString(Text.Normalize(language) == "zh" ? "yyyy年M月d日" : "d MMM yyyy", Text.Culture(language));

    /// <summary>"12月7日 周一" or "Mon 7 Dec".</summary>
    public static string ShortDay(DateOnly date) => date.ToString(Chinese ? "M月d日 ddd" : "ddd d MMM", Culture);

    /// <summary>"2026年12月7日 星期一" or "Monday 7 December 2026".</summary>
    public static string LongDate(DateOnly date) => date.ToString(Chinese ? "yyyy年M月d日 dddd" : "dddd d MMMM yyyy", Culture);

    /// <summary>"2026年12月" or "December 2026".</summary>
    public static string Month(DateOnly date)
    {
        var text = date.ToString(Chinese ? "yyyy年M月" : "MMMM yyyy", Culture);
        return char.ToUpper(text[0], Culture) + text[1..];
    }

    public static string WeekdayShort(DayOfWeek day) => Culture.DateTimeFormat.GetAbbreviatedDayName(day);

    public static string Weekday(DayOfWeek day)
    {
        var name = Culture.DateTimeFormat.GetDayName(day);
        return char.ToUpper(name[0], Culture) + name[1..];
    }

    /// <summary>"09:30" (24-hour clock in both languages); 1440 is shown as 24:00.</summary>
    public static string Time(int minute) => $"{minute / 60:00}:{minute % 60:00}";

    public static string Time(DateTime local) => local.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static int IsoWeek(DateOnly date) => ISOWeek.GetWeekOfYear(date.ToDateTime(TimeOnly.MinValue));

    public static string Duration(int minutes)
    {
        var hours = minutes / 60;
        var rest = minutes % 60;
        if (Chinese)
        {
            return (hours, rest) switch
            {
                (0, _) => $"{rest}分钟",
                (_, 0) => $"{hours}小时",
                _ => $"{hours}小时{rest}分钟",
            };
        }
        return (hours, rest) switch
        {
            (0, _) => $"{rest} min",
            (_, 0) => $"{hours} h",
            _ => $"{hours} h {rest} min",
        };
    }
}
