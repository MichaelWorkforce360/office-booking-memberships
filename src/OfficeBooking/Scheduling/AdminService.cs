using Microsoft.EntityFrameworkCore;
using OfficeBooking.Auth;
using OfficeBooking.Data;
using OfficeBooking.Domain;

namespace OfficeBooking.Scheduling;

/// <summary>A rejected administrative change. Each key has a translation "admin.error.{key}".</summary>
public sealed class AdminException(string key, string? detail = null) : Exception($"Rejected: {key}")
{
    public string Key { get; } = key;

    public string? Detail { get; } = detail;
}

public sealed record ResourceForm
{
    public string Name { get; init; } = "";

    public ResourceType Type { get; init; }

    public string? Location { get; init; }

    public string? Description { get; init; }

    /// <summary>The Chinese texts. Null leaves what is stored unchanged, empty removes it.</summary>
    public string? NameZh { get; init; }

    public string? LocationZh { get; init; }

    public string? DescriptionZh { get; init; }

    public int Capacity { get; init; } = 1;

    public decimal? Price { get; init; }

    public int? MaxBookingMinutes { get; init; }

    public bool IsActive { get; init; } = true;

    public IReadOnlyCollection<int> EquipmentIds { get; init; } = [];
}

public sealed record UserForm
{
    /// <summary>Contact details. Null leaves what is stored unchanged.</summary>
    public string? Phone { get; init; }

    public string? Company { get; init; }

    public string Name { get; init; } = "";

    public string Email { get; init; } = "";

    public UserRole Role { get; init; }

    public string Locale { get; init; } = "en";

    public bool IsActive { get; init; } = true;

    /// <summary>Required for a new user; for an existing user, a new password or null to keep the current one.</summary>
    public string? Password { get; init; }
}

public sealed record PeriodForm
{
    /// <summary>The resource, or null for the whole office.</summary>
    public int? ResourceId { get; init; }

    public DateOnly StartDate { get; init; }

    public int StartMinute { get; init; }

    public DateOnly EndDate { get; init; }

    public int EndMinute { get; init; }

    public string Reason { get; init; } = "";

    /// <summary>Cancel the bookings that overlap the period.</summary>
    public bool CancelBookings { get; init; }
}

/// <summary>Administration: resources, equipment, opening hours, unavailable periods, users and settings.</summary>
public sealed class AdminService(
    IDbContextFactory<BookingDbContext> dbFactory,
    SettingsService settings,
    BookingEvents events,
    IBookingNotifier notifier)
{
    /// <summary>Adds those of the published plans and the private offices that do not exist yet.</summary>
    public async Task AddStandardPlansAsync(Actor actor, CancellationToken ct = default)
    {
        if (!actor.IsAdmin)
        {
            throw new UnauthorizedAccessException();
        }
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await WorkCommonsSetup.AddPlansAsync(db, ct);
        await db.SaveChangesAsync(ct);
        events.Publish(await db.Resources.Select(r => r.Id).ToListAsync(ct));
    }

    public async Task<Resource> SaveResourceAsync(int? id, ResourceForm form, CancellationToken ct = default)
    {
        var name = Required(form.Name, 100, "name");
        if (form.Capacity is < 1 or > 1000)
        {
            throw new AdminException("capacity");
        }
        if (form.MaxBookingMinutes is { } max && (max < BookingService.GridMinutes || max > 1440 || max % BookingService.GridMinutes != 0))
        {
            throw new AdminException("max_booking");
        }

        if (form.Price is < 0 or > 100_000)
        {
            throw new AdminException("price");
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var resource = id is null
            ? new Resource { Name = name }
            : await db.Resources.Include(r => r.Equipment).SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw new AdminException("not_found");
        if (await db.Resources.AnyAsync(r => r.Name == name && r.Id != resource.Id, ct))
        {
            throw new AdminException("name_taken");
        }

        // Hourly bookings and memberships cannot follow a resource to the other kind.
        if (id is not null && resource.Type != form.Type
            && (form.Type.IsMembership() && await db.Bookings.AnyAsync(b => b.ResourceId == resource.Id, ct)
                || resource.Type.IsMembership() && await db.Memberships.AnyAsync(m => m.ResourceId == resource.Id, ct)))
        {
            throw new AdminException("type_in_use");
        }

        resource.Name = name;
        resource.Type = form.Type;
        resource.Location = Optional(form.Location, 150);
        resource.Description = Optional(form.Description, 1000);
        resource.NameZh = form.NameZh is null ? resource.NameZh : Optional(form.NameZh, 100);
        resource.LocationZh = form.LocationZh is null ? resource.LocationZh : Optional(form.LocationZh, 150);
        resource.DescriptionZh = form.DescriptionZh is null ? resource.DescriptionZh : Optional(form.DescriptionZh, 1000);
        resource.Capacity = form.Capacity;
        resource.Price = form.Price;
        resource.MaxBookingMinutes = form.MaxBookingMinutes;
        resource.IsActive = form.IsActive;
        resource.Equipment = await db.Equipment.Where(e => form.EquipmentIds.Contains(e.Id)).ToListAsync(ct);
        if (id is null)
        {
            db.Resources.Add(resource);
        }
        await db.SaveChangesAsync(ct);
        events.Publish([resource.Id]);
        return resource;
    }

    /// <summary>
    /// Deletes a resource with all its bookings and memberships, past and coming. No email is sent about them.
    /// </summary>
    public async Task DeleteResourceAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var resource = await db.Resources.FindAsync([id], ct) ?? throw new AdminException("not_found");
        await db.Bookings.Where(b => b.ResourceId == id).ExecuteDeleteAsync(ct);
        await db.Memberships.Where(m => m.ResourceId == id).ExecuteDeleteAsync(ct);
        await db.BookingSeries.Where(s => !s.Bookings.Any()).ExecuteDeleteAsync(ct);
        db.Resources.Remove(resource);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        events.Publish([id]);
    }

    public async Task<int> UpcomingBookingCountAsync(int resourceId, CancellationToken ct = default)
    {
        var now = settings.Clock.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Bookings.CountAsync(b => b.ResourceId == resourceId && b.Status == BookingStatus.Active && b.EndUtc > now, ct);
    }

    public async Task AddEquipmentAsync(string name, string? nameZh = null, CancellationToken ct = default)
    {
        var clean = Required(name, 60, "name");
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.Equipment.AnyAsync(e => e.Name == clean, ct))
        {
            throw new AdminException("name_taken");
        }
        db.Equipment.Add(new EquipmentItem { Name = clean, NameZh = Optional(nameZh, 60) });
        await db.SaveChangesAsync(ct);
    }

    public async Task SetEquipmentChineseNameAsync(int id, string? nameZh, CancellationToken ct = default)
    {
        var clean = Optional(nameZh, 60);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.Equipment.Where(e => e.Id == id).ExecuteUpdateAsync(s => s.SetProperty(e => e.NameZh, clean), ct);
    }

    public async Task DeleteEquipmentAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.Equipment.Where(e => e.Id == id).ExecuteDeleteAsync(ct);
    }

    public async Task SaveOpeningHoursAsync(IReadOnlyCollection<OpeningHours> hours, CancellationToken ct = default)
    {
        if (hours.Count != 7 || hours.Select(h => h.Day).Distinct().Count() != 7)
        {
            throw new AdminException("opening_hours");
        }
        foreach (var h in hours.Where(h => h.IsOpen))
        {
            if (h.OpensMinute < 0 || h.ClosesMinute > 1440 || h.OpensMinute >= h.ClosesMinute
                || h.OpensMinute % BookingService.GridMinutes != 0 || h.ClosesMinute % BookingService.GridMinutes != 0)
            {
                throw new AdminException("opening_hours");
            }
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.OpeningHours.ToDictionaryAsync(h => h.Day, ct);
        foreach (var h in hours)
        {
            if (!existing.TryGetValue(h.Day, out var row))
            {
                row = new OpeningHours { Day = h.Day };
                db.OpeningHours.Add(row);
            }
            row.IsOpen = h.IsOpen;
            row.OpensMinute = h.IsOpen ? h.OpensMinute : row.OpensMinute;
            row.ClosesMinute = h.IsOpen ? h.ClosesMinute : row.ClosesMinute;
        }
        await db.SaveChangesAsync(ct);
        settings.Reload();
        events.Publish([]);
    }

    /// <summary>Bookings that overlap a planned unavailable period, so the administrator can see them first.</summary>
    public async Task<List<Booking>> OverlappingBookingsAsync(PeriodForm form, CancellationToken ct = default)
    {
        var (start, end) = PeriodRange(form);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Bookings.AsNoTracking().Include(b => b.Resource).Include(b => b.Organizer)
            .Where(b => b.Status == BookingStatus.Active && b.StartUtc < end && start < b.EndUtc)
            .Where(b => form.ResourceId == null || b.ResourceId == form.ResourceId)
            .OrderBy(b => b.StartUtc).ToListAsync(ct);
    }

    /// <summary>Adds an unavailable period. Returns the number of bookings cancelled because of it.</summary>
    public async Task<int> AddPeriodAsync(Actor actor, PeriodForm form, CancellationToken ct = default)
    {
        var reason = Required(form.Reason, 150, "reason");
        var (start, end) = PeriodRange(form);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (form.ResourceId is { } resourceId && !await db.Resources.AnyAsync(r => r.Id == resourceId, ct))
        {
            throw new AdminException("not_found");
        }
        db.UnavailablePeriods.Add(new UnavailablePeriod { ResourceId = form.ResourceId, StartUtc = start, EndUtc = end, Reason = reason });

        var cancelled = new List<Booking>();
        if (form.CancelBookings)
        {
            var now = settings.Clock.UtcNow;
            cancelled = await db.Bookings
                .Where(b => b.Status == BookingStatus.Active && b.StartUtc < end && start < b.EndUtc && b.EndUtc > now)
                .Where(b => form.ResourceId == null || b.ResourceId == form.ResourceId)
                .ToListAsync(ct);
            foreach (var booking in cancelled)
            {
                booking.Status = BookingStatus.Cancelled;
                booking.CancelledUtc = now;
                booking.CancelledById = actor.UserId;
                booking.Sequence++;
                booking.UpdatedUtc = now;
            }
        }
        await db.SaveChangesAsync(ct);

        events.Publish(form.ResourceId is { } id ? [id] : []);
        foreach (var booking in cancelled)
        {
            notifier.Enqueue(BookingChange.Cancelled, [booking.Id]);
        }
        return cancelled.Count;
    }

    public async Task DeletePeriodAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.UnavailablePeriods.Where(p => p.Id == id).ExecuteDeleteAsync(ct);
        events.Publish([]);
    }

    public async Task<List<UnavailablePeriod>> PeriodsAsync(CancellationToken ct = default)
    {
        var now = settings.Clock.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.UnavailablePeriods.AsNoTracking().Include(p => p.Resource)
            .Where(p => p.EndUtc > now).OrderBy(p => p.StartUtc).ToListAsync(ct);
    }

    public async Task<List<User>> UsersAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Users.AsNoTracking().OrderBy(u => u.Name).ToListAsync(ct);
    }

    /// <summary>
    /// Creates or updates a user. Without local sign-in (single sign-on only) users cannot be created here and
    /// passwords cannot be set.
    /// </summary>
    public async Task<User> SaveUserAsync(Actor actor, int? id, UserForm form, bool localLogin = true, CancellationToken ct = default)
    {
        if (!localLogin && (id is null || form.Password is not null))
        {
            throw new AdminException("sso_only");
        }
        var name = Required(form.Name, 100, "name");
        var email = AccountService.NormalizeEmail(form.Email);
        if (email.Length is < 3 or > 255 || !System.Net.Mail.MailAddress.TryCreate(email, out _))
        {
            throw new AdminException("email");
        }
        if ((id is null || form.Password is not null) && !AccountService.IsValidPassword(form.Password))
        {
            throw new AdminException("password", AccountService.MinPasswordLength.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = id is null
            ? new User { Name = name, Email = email }
            : await db.Users.FindAsync([id], ct) ?? throw new AdminException("not_found");
        if (await db.Users.AnyAsync(u => u.Email == email && u.Id != user.Id, ct))
        {
            throw new AdminException("email_taken");
        }
        if (user.Id == actor.UserId && (!form.IsActive || form.Role != UserRole.Admin))
        {
            throw new AdminException("self");
        }

        // Ending the user's sessions when their access changes makes the change take effect at once.
        if (id is not null && (user.Role != form.Role || (user.IsActive && !form.IsActive)))
        {
            user.SecurityStamp = AccountService.NewToken();
        }
        user.Name = name;
        user.Email = email;
        user.Phone = form.Phone is null ? user.Phone : Optional(form.Phone, 30, "phone");
        user.Company = form.Company is null ? user.Company : Optional(form.Company, 100, "company");
        user.Role = form.Role;
        user.Locale = Localization.Text.Normalize(form.Locale);
        user.IsActive = form.IsActive;
        if (form.Password is not null)
        {
            AccountService.SetPassword(user, form.Password);
        }
        if (id is null)
        {
            db.Users.Add(user);
        }
        await db.SaveChangesAsync(ct);
        await EnsureAdminAsync(db, ct);
        await tx.CommitAsync(ct);
        return user;
    }

    private static string Optional(string value, int maxLength, string field) =>
        value.Trim() is var trimmed && trimmed.Length <= maxLength ? trimmed : throw new AdminException(field);

    /// <summary>Everything a person has booked, past and coming, cancelled ones included. Newest first.</summary>
    public async Task<(List<Booking> Bookings, List<Membership> Memberships)> UserHistoryAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var bookings = await db.Bookings.AsNoTracking().Include(b => b.Resource)
            .Where(b => b.OrganizerId == id).OrderByDescending(b => b.StartUtc).ToListAsync(ct);
        var memberships = await db.Memberships.AsNoTracking().Include(m => m.Resource)
            .Where(m => m.MemberId == id).OrderByDescending(m => m.StartDate).ToListAsync(ct);
        return (bookings, memberships);
    }

    /// <summary>Deletes a user and all their bookings and memberships.</summary>
    public async Task DeleteUserAsync(Actor actor, int id, CancellationToken ct = default)
    {
        if (id == actor.UserId)
        {
            throw new AdminException("self");
        }
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.Users.FindAsync([id], ct) ?? throw new AdminException("not_found");
        var resourceIds = await db.Bookings.Where(b => b.OrganizerId == id).Select(b => b.ResourceId).Distinct().ToListAsync(ct);
        await db.Bookings.Where(b => b.OrganizerId == id).ExecuteDeleteAsync(ct);
        // The person's Idempotency-Keys on bookings that an administrator has since given to someone else.
        await db.Bookings.Where(b => b.SuiteKeyOwnerId == id).ExecuteUpdateAsync(s => s
            .SetProperty(b => b.SuiteKeyOwnerId, (int?)null)
            .SetProperty(b => b.SuiteKey, (string?)null)
            .SetProperty(b => b.SuiteFingerprint, (string?)null), ct);
        await db.Memberships.Where(m => m.MemberId == id).ExecuteDeleteAsync(ct);
        db.Users.Remove(user);
        await db.SaveChangesAsync(ct);
        await EnsureAdminAsync(db, ct);
        await tx.CommitAsync(ct);
        events.Publish(resourceIds);
    }

    public async Task SaveSettingsAsync(Settings form, CancellationToken ct = default)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(form.TimeZoneId, out _))
        {
            throw new AdminException("time_zone");
        }
        if (form.MaxDaysAhead is < 1 or > 730 || form.RetentionDays is < 30 or > 3650)
        {
            throw new AdminException("range");
        }
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await db.Settings.SingleOrDefaultAsync(ct);
        if (row is null)
        {
            row = new Settings();
            db.Settings.Add(row);
        }
        row.OrganizationName = Optional(form.OrganizationName, 150) ?? "";
        row.TimeZoneId = form.TimeZoneId;
        row.ShowOrganizerNames = form.ShowOrganizerNames;
        row.MaxDaysAhead = form.MaxDaysAhead;
        row.RetentionDays = form.RetentionDays;
        await db.SaveChangesAsync(ct);
        settings.Reload();
        events.Publish([]);
    }

    private static async Task EnsureAdminAsync(BookingDbContext db, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Role == UserRole.Admin && u.IsActive, ct))
        {
            throw new AdminException("last_admin");
        }
    }

    private (DateTime Start, DateTime End) PeriodRange(PeriodForm form)
    {
        var clock = settings.Clock;
        var start = clock.ToUtc(form.StartDate, form.StartMinute, GapHandling.ShiftForward);
        var end = clock.ToUtc(form.EndDate, form.EndMinute, GapHandling.ShiftForward);
        return start is null || end is null || end <= start ? throw new AdminException("period") : (start.Value, end.Value);
    }

    private static string Required(string? value, int max, string key)
    {
        var clean = (value ?? "").Trim();
        return clean.Length == 0 || clean.Length > max ? throw new AdminException(key) : clean;
    }

    private static string? Optional(string? value, int max)
    {
        var clean = value?.Trim();
        if (clean?.Length > max)
        {
            throw new AdminException("too_long");
        }
        return string.IsNullOrEmpty(clean) ? null : clean;
    }
}
