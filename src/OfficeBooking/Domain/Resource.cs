namespace OfficeBooking.Domain;

public enum ResourceType
{
    MeetingRoom = 0,
    Workstation = 1,
    SharedResource = 2,

    /// <summary>A private office, taken by the month (<see cref="Membership"/>), not by the hour.</summary>
    Office = 3,

    /// <summary>A mail service, by the month, with no limit on members.</summary>
    VirtualMail = 4,

    /// <summary>Desk access for one day.</summary>
    DayPass = 5,

    /// <summary>Desk access valid for seven days.</summary>
    WeekPass = 6,

    /// <summary>A monthly desk plan, hot or dedicated.</summary>
    DeskPlan = 7,
}

public static class ResourceTypeExtensions
{
    /// <summary>Types that are taken as a <see cref="Membership"/> and never booked by the hour.</summary>
    public static readonly ResourceType[] MembershipTypes =
        [ResourceType.Office, ResourceType.VirtualMail, ResourceType.DayPass, ResourceType.WeekPass, ResourceType.DeskPlan];

    public static bool IsMembership(this ResourceType type) => MembershipTypes.Contains(type);

    /// <summary>Meeting rooms are charged by the hour, memberships by the month or pass; nothing else has a price.</summary>
    public static bool HasPrice(this ResourceType type) => type == ResourceType.MeetingRoom || type.IsMembership();

    /// <summary>Passes and plans that each occupy one of the shared desks.</summary>
    public static readonly ResourceType[] DeskTypes = [ResourceType.DayPass, ResourceType.WeekPass, ResourceType.DeskPlan];

    public static bool UsesDesk(this ResourceType type) => DeskTypes.Contains(type);

    /// <summary>The length of a pass in days, or null for a type that is taken by the month.</summary>
    public static int? PassDays(this ResourceType type) => type switch
    {
        ResourceType.DayPass => 1,
        ResourceType.WeekPass => 7,
        _ => null,
    };
}

public sealed class Resource
{
    public int Id { get; set; }

    public required string Name { get; set; }

    /// <summary>Shown instead of <see cref="Name"/> to people who use Chinese; null shows the name. The same for the other Zh texts.</summary>
    public string? NameZh { get; set; }

    public string? LocationZh { get; set; }

    public string? DescriptionZh { get; set; }

    public ResourceType Type { get; set; }

    /// <summary>Where the resource is, for example "2nd floor, east wing".</summary>
    public string? Location { get; set; }

    public string? Description { get; set; }

    /// <summary>Number of people the resource is meant for (1 for a workstation or most shared resources).</summary>
    public int Capacity { get; set; } = 1;

    /// <summary>Longest allowed booking in minutes, or null for no limit other than the opening hours.</summary>
    /// <summary>In Canadian dollars: per hour for hourly resources, per month or per pass for memberships.</summary>
    public decimal? Price { get; set; }

    public int? MaxBookingMinutes { get; set; }

    public bool IsActive { get; set; } = true;

    public List<EquipmentItem> Equipment { get; set; } = [];

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Added by the Business Suite demo data, which removes it again.</summary>
    public bool IsDemo { get; set; }
}

/// <summary>Equipment that a resource can have, for example a projector or a height-adjustable desk.</summary>
public sealed class EquipmentItem
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public string? NameZh { get; set; }

    /// <summary>Added by the Business Suite demo data, which removes it again.</summary>
    public bool IsDemo { get; set; }

    public List<Resource> Resources { get; set; } = [];
}
