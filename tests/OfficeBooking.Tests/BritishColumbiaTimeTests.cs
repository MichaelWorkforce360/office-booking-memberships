using OfficeBooking.Scheduling;

namespace OfficeBooking.Tests;

public sealed class BritishColumbiaTimeTests
{
    [Theory]
    [InlineData(2026, 12, 29)]
    [InlineData(2027, 1, 15)]
    [InlineData(2027, 7, 15)]
    public void Vancouver_is_seven_hours_behind_utc_all_year(int year, int month, int day)
    {
        // Needs time zone data of 2026b or newer.
        var zone = OfficeClock.FindZone("America/Vancouver");

        Assert.Equal(TimeSpan.FromHours(-7), zone.GetUtcOffset(new DateTime(year, month, day, 12, 0, 0, DateTimeKind.Utc)));
    }
}
