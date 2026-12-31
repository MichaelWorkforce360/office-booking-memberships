using Microsoft.EntityFrameworkCore;
using OfficeBooking.Auth;
using OfficeBooking.Domain;
using OfficeBooking.Scheduling;

namespace OfficeBooking.Data;

/// <summary>
/// Fictional sample data for trying the application: users, equipment, ten resources and bookings around today.
/// All users have the password "demo-password". Never use it in production.
/// </summary>
public static class SampleData
{
    public const string Password = "demo-password";

    private static readonly string[] DeskCodes = ["A1", "A2", "A3", "A4"];

    public static async Task SeedAsync(BookingDbContext db, TimeProvider time, string language)
    {
        var zh = Localization.Text.Normalize(language) == "zh";
        string T(string chinese, string english) => zh ? chinese : english;

        var settings = await db.Settings.SingleAsync();
        settings.OrganizationName = T("示例公司", "Example Ltd");
        var clock = new OfficeClock(OfficeClock.FindZone(settings.TimeZoneId), time);

        User Person(string email, string chinese, string english, UserRole role = UserRole.Employee)
        {
            var user = new User { Name = T(chinese, english), Email = email, Role = role, Locale = zh ? "zh" : "en" };
            AccountService.SetPassword(user, Password);
            db.Users.Add(user);
            return user;
        }
        var admin = Person("admin@example.com", "王芳", "Helen Admin", UserRole.Admin);
        var employee = Person("employee@example.com", "李娜", "Emma Employee");
        var oliver = Person("oliver@example.com", "张伟", "Oliver Oak");
        var sofia = Person("sofia@example.com", "陈静", "Sofia Stone");
        var leo = Person("leo@example.com", "刘洋", "Leo Lake");

        EquipmentItem Item(string chinese, string english)
        {
            var item = new EquipmentItem { Name = T(chinese, english) };
            StandardChinese.Fill(item);
            db.Equipment.Add(item);
            return item;
        }
        var display = Item("显示屏", "Display screen");
        var video = Item("视频会议设备", "Video conferencing");
        var standing = Item("升降桌", "Height-adjustable desk");

        Resource Add(ResourceType type, string chinese, string english, int capacity, string? locationZh, string? locationEn,
            string? descriptionZh, string? descriptionEn, int? maxMinutes, params EquipmentItem[] equipment)
        {
            var resource = new Resource
            {
                Name = T(chinese, english),
                Type = type,
                Capacity = capacity,
                Location = locationZh is null ? null : T(locationZh, locationEn!),
                Description = descriptionZh is null ? null : T(descriptionZh, descriptionEn!),
                MaxBookingMinutes = maxMinutes,
                Equipment = [.. equipment],
            };
            StandardChinese.Fill(resource);
            db.Resources.Add(resource);
            return resource;
        }
        var spruce = Add(ResourceType.MeetingRoom, "会议室 A", "Meeting Room A", 8, "2 楼", "2nd floor",
            "朝向庭院的明亮会议室。", "Bright meeting room facing the courtyard.", null, display, video);
        var pine = Add(ResourceType.MeetingRoom, "松树会议室", "Meeting room Pine", 4, "2 楼", "2nd floor",
            null, null, null, display);
        var birch = Add(ResourceType.MeetingRoom, "会议室 B", "Meeting Room B", 14, "1 楼", "1st floor",
            "最大的房间：适合培训和客户活动。", "The largest room: training and customer events.", null, video);
        var quiet = Add(ResourceType.MeetingRoom, "静音室", "Quiet room", 1, "2 楼", "2nd floor",
            "适合打电话和专注工作。", "Phone calls and focused work.", 120, display);
        var desks = DeskCodes.Select((code, i) => Add(ResourceType.Workstation,
            $"流动工位 {code}", $"Hot Desk {code}", 1, "3 楼开放办公区", "3rd floor, open office", null, null, null,
            i < 2 ? [standing] : [])).ToArray();
        var van = Add(ResourceType.SharedResource, "公司货车", "Company van", 3, "院内 4 号车位", "Yard, space 4",
            "钥匙在前台领取，归还时请加满油。", "Keys from the reception. Refuel before returning.", 480);
        await db.SaveChangesAsync();

        var today = clock.Today;
        var monday = Recurrence.StartOfWeek(today);
        DateOnly Day(int weekOffset, DayOfWeek day) => monday.AddDays((weekOffset * 7) + (((int)day + 6) % 7));
        var now = clock.UtcNow;

        void Book(Resource resource, User organizer, DateOnly date, int startHour, int startMinute, int durationMinutes,
            string chinese, string english, bool isPrivate = false, int? attendees = null, BookingSeries? series = null)
        {
            var start = clock.ToUtc(date, (startHour * 60) + startMinute, GapHandling.ShiftForward)!.Value;
            db.Bookings.Add(new Booking
            {
                Resource = resource,
                Organizer = organizer,
                Title = T(chinese, english),
                StartUtc = start,
                EndUtc = start.AddMinutes(durationMinutes),
                IsPrivate = isPrivate,
                Attendees = attendees,
                Series = series,
                CreatedUtc = now.AddDays(-14),
                UpdatedUtc = now.AddDays(-14),
            });
        }

        // A weekly team meeting for eight weeks, from last week onwards.
        var weekly = new BookingSeries
        {
            Frequency = RecurrenceFrequency.Weekly,
            Interval = 1,
            Weekdays = WeekdaySet.Monday,
            UntilDate = Day(6, DayOfWeek.Monday),
        };
        for (var week = -1; week <= 6; week++)
        {
            Book(spruce, admin, Day(week, DayOfWeek.Monday), 9, 0, 60, "团队周会", "Weekly team meeting", attendees: 7, series: weekly);
        }

        for (var week = -1; week <= 1; week++)
        {
            Book(pine, employee, Day(week, DayOfWeek.Tuesday), 10, 0, 60, "客服团队会议", "Customer service team meeting", attendees: 4);
            Book(birch, oliver, Day(week, DayOfWeek.Wednesday), 13, 0, 120, "销售培训", "Sales training", attendees: 12);
            Book(desks[0], employee, Day(week, DayOfWeek.Wednesday), 8, 0, 480, "到办公室办公", "Office day");
            Book(desks[1], sofia, Day(week, DayOfWeek.Thursday), 8, 0, 480, "工位", "Desk");
            Book(quiet, leo, Day(week, DayOfWeek.Thursday), 14, 0, 60, "招聘面试", "Recruitment interview", isPrivate: true);
        }

        // This week and next week: a busy office with something for every resource.
        foreach (var week in new[] { 0, 1 })
        {
            Book(spruce, sofia, Day(week, DayOfWeek.Tuesday), 13, 0, 90, "产品规划", "Product planning", attendees: 6);
            Book(spruce, leo, Day(week, DayOfWeek.Thursday), 10, 0, 60, "发展面谈", "Development discussion", isPrivate: true, attendees: 2);
            Book(pine, oliver, Day(week, DayOfWeek.Monday), 13, 30, 60, "客户会面：会计事务所", "Customer meeting: accounting firm", attendees: 3);
            Book(pine, admin, Day(week, DayOfWeek.Friday), 9, 0, 45, "月度报告", "Monthly report");
            Book(birch, admin, Day(week, DayOfWeek.Friday), 14, 0, 120, "全员大会", "All-hands meeting", attendees: 14);
            Book(desks[2], oliver, Day(week, DayOfWeek.Monday), 8, 0, 480, "工位", "Desk");
            Book(desks[0], sofia, Day(week, DayOfWeek.Tuesday), 9, 0, 240, "工位", "Desk");
            Book(desks[3], leo, Day(week, DayOfWeek.Wednesday), 12, 0, 300, "工位", "Desk");
            Book(van, oliver, Day(week, DayOfWeek.Thursday), 8, 0, 240, "埃斯波安装任务", "Installation job in Espoo");
        }

        // Today is shown first in the calendar, so it gets a few bookings of its own (on working days).
        if (clock.LocalNow.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && today.DayOfWeek != DayOfWeek.Monday)
        {
            Book(quiet, employee, today, 11, 0, 30, "客户电话", "Customer call");
            Book(desks[2], employee, today, 8, 0, 300, "工位", "Desk");
        }

        db.UnavailablePeriods.Add(new UnavailablePeriod
        {
            Resource = birch,
            StartUtc = clock.ToUtc(Day(1, DayOfWeek.Thursday), 12 * 60)!.Value,
            EndUtc = clock.ToUtc(Day(1, DayOfWeek.Thursday), 16 * 60)!.Value,
            Reason = T("设备维护", "Equipment maintenance"),
        });
        var christmas = new DateOnly(today.Year, 12, 24);
        if (christmas < today)
        {
            christmas = christmas.AddYears(1);
        }
        db.UnavailablePeriods.Add(new UnavailablePeriod
        {
            StartUtc = clock.ToUtc(christmas, 0)!.Value,
            EndUtc = clock.ToUtc(christmas.AddDays(3), 0)!.Value,
            Reason = T("圣诞假期：办公室关闭", "Christmas holidays: office closed"),
        });

        await db.SaveChangesAsync();
    }
}
