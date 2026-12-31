namespace OfficeBooking.Domain;

public enum MembershipStatus
{
    Active = 0,
    Cancelled = 1,
}

/// <summary>
/// A commitment of 1 to 12 months to a private office or to virtual mail, in whole local days. An office has one
/// member at a time; virtual mail has no limit.
/// </summary>
public sealed class Membership
{
    public int Id { get; set; }

    public int ResourceId { get; set; }

    public Resource Resource { get; set; } = null!;

    public int MemberId { get; set; }

    public User Member { get; set; } = null!;

    public DateOnly StartDate { get; set; }

    /// <summary>Last day of the membership (inclusive).</summary>
    public DateOnly EndDate { get; set; }

    /// <summary>The committed term in months; an early end by an administrator does not change it.</summary>
    public int Months { get; set; }

    /// <summary>The price per month, or of the pass, when it was taken; null if the resource had none.</summary>
    public decimal? Price { get; set; }

    /// <summary>True for an office. The database refuses two active exclusive memberships of a resource on one day.</summary>
    public bool IsExclusive { get; set; }

    public MembershipStatus Status { get; set; } = MembershipStatus.Active;

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public DateTime? CancelledUtc { get; set; }
}
