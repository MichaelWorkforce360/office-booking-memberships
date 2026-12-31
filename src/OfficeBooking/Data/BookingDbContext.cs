using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OfficeBooking.Domain;

namespace OfficeBooking.Data;

/// <summary>
/// The application's database. Each provider has its own subclass with its own migrations
/// (<see cref="SqliteBookingDbContext"/>, <see cref="PostgresBookingDbContext"/>), because migrations are
/// provider-specific; the model is the same.
/// </summary>
public class BookingDbContext(DbContextOptions options) : DbContext(options)
{
    /// <summary>Name of the database constraint (PostgreSQL) or trigger error (SQLite) that rejects overlaps.</summary>
    public const string OverlapConstraint = "booking_overlap";

    public DbSet<User> Users => Set<User>();

    public DbSet<Resource> Resources => Set<Resource>();

    public DbSet<EquipmentItem> Equipment => Set<EquipmentItem>();

    public DbSet<Booking> Bookings => Set<Booking>();

    public DbSet<Membership> Memberships => Set<Membership>();

    public DbSet<BookingSeries> BookingSeries => Set<BookingSeries>();

    public DbSet<OpeningHours> OpeningHours => Set<OpeningHours>();

    public DbSet<UnavailablePeriod> UnavailablePeriods => Set<UnavailablePeriod>();

    public DbSet<Settings> Settings => Set<Settings>();

    public DbSet<EndedSession> EndedSessions => Set<EndedSession>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Every DateTime in the model is UTC. SQLite does not store the kind, so it is restored on reading.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcConverter>();
    }

    /// <summary>Keeps the price of the day on each new booking and membership, so that reports of past months stay put.</summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var bookings = ChangeTracker.Entries<Booking>()
            .Where(e => e.State == EntityState.Added && e.Entity.Rate is null
                || e.State == EntityState.Modified && e.Property(b => b.ResourceId).IsModified)
            .Select(e => e.Entity).ToList();
        var memberships = ChangeTracker.Entries<Membership>()
            .Where(e => e.State == EntityState.Added && e.Entity.Price is null).Select(e => e.Entity).ToList();
        if (bookings.Count > 0 || memberships.Count > 0)
        {
            var ids = bookings.Select(b => b.ResourceId).Concat(memberships.Select(m => m.ResourceId)).Distinct().ToList();
            var prices = await Resources.AsNoTracking().Where(r => ids.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, r => r.Price, cancellationToken);
            foreach (var booking in bookings)
            {
                booking.Rate = prices.GetValueOrDefault(booking.ResourceId);
            }
            foreach (var membership in memberships)
            {
                membership.Price = prices.GetValueOrDefault(membership.ResourceId);
            }
        }
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Resource>().Property(r => r.Price).HasPrecision(10, 2);
        modelBuilder.Entity<Booking>().Property(b => b.Rate).HasPrecision(10, 2);
        modelBuilder.Entity<Membership>().Property(m => m.Price).HasPrecision(10, 2);

        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.Name).HasMaxLength(100);
            user.Property(u => u.Email).HasMaxLength(255);
            user.Property(u => u.Phone).HasMaxLength(30);
            user.Property(u => u.Company).HasMaxLength(100);
            user.Property(u => u.PasswordHash).HasMaxLength(200);
            user.Property(u => u.Locale).HasMaxLength(5);
            user.Property(u => u.SecurityStamp).HasMaxLength(64);
            user.Property(u => u.CalendarFeedToken).HasMaxLength(64);
            user.Property(u => u.OidcSubject).HasMaxLength(255);
            user.HasIndex(u => u.Email).IsUnique();
            user.HasIndex(u => u.CalendarFeedToken).IsUnique();
            user.HasIndex(u => u.OidcSubject).IsUnique();
            user.Ignore(u => u.IsAdmin);
            user.Ignore(u => u.HasPassword);
        });

        modelBuilder.Entity<Resource>(resource =>
        {
            resource.Property(r => r.Name).HasMaxLength(100);
            resource.Property(r => r.Location).HasMaxLength(150);
            resource.Property(r => r.Description).HasMaxLength(1000);
            resource.Property(r => r.NameZh).HasMaxLength(100);
            resource.Property(r => r.LocationZh).HasMaxLength(150);
            resource.Property(r => r.DescriptionZh).HasMaxLength(1000);
            resource.HasIndex(r => r.Name).IsUnique();
            resource.HasMany(r => r.Equipment).WithMany(e => e.Resources).UsingEntity("ResourceEquipment");
            resource.ToTable(t => t.HasCheckConstraint("CK_Resources_Capacity", "\"Capacity\" BETWEEN 1 AND 1000"));
        });

        modelBuilder.Entity<EquipmentItem>(item =>
        {
            item.Property(e => e.Name).HasMaxLength(60);
            item.Property(e => e.NameZh).HasMaxLength(60);
            item.HasIndex(e => e.Name).IsUnique();
        });

        modelBuilder.Entity<Booking>(booking =>
        {
            booking.Property(b => b.Title).HasMaxLength(150);
            booking.Property(b => b.Notes).HasMaxLength(1000);
            booking.HasIndex(b => new { b.ResourceId, b.StartUtc });
            booking.HasIndex(b => new { b.OrganizerId, b.StartUtc });
            booking.HasIndex(b => b.Uid).IsUnique();
            booking.Property(b => b.SourceApp).HasMaxLength(40);
            booking.Property(b => b.SourceTitle).HasMaxLength(200);
            booking.Property(b => b.SourceUrl).HasMaxLength(500);
            booking.Property(b => b.SuiteKey).HasMaxLength(80);
            booking.Property(b => b.SuiteFingerprint).HasMaxLength(64);
            // NULLs are distinct in a unique index, so bookings without a key never collide.
            // No foreign key: on SQLite it would rebuild the table and lose the overlap triggers. User ids are never
            // reused, and deleting a user clears their keys (AdminService.DeleteUserAsync).
            booking.HasIndex(b => new { b.SuiteKeyOwnerId, b.SuiteKey }).IsUnique();
            booking.HasOne(b => b.Resource).WithMany().OnDelete(DeleteBehavior.Restrict);
            booking.HasOne(b => b.Organizer).WithMany().HasForeignKey(b => b.OrganizerId).OnDelete(DeleteBehavior.Cascade);
            booking.HasOne(b => b.CancelledBy).WithMany().HasForeignKey(b => b.CancelledById).OnDelete(DeleteBehavior.SetNull);
            booking.HasOne(b => b.Series).WithMany(s => s.Bookings).OnDelete(DeleteBehavior.SetNull);
            booking.Ignore(b => b.IsActive);
            booking.Ignore(b => b.Duration);
            booking.ToTable(t => t.HasCheckConstraint("CK_Bookings_Time", "\"EndUtc\" > \"StartUtc\""));
        });

        modelBuilder.Entity<Membership>(membership =>
        {
            membership.HasIndex(m => new { m.ResourceId, m.StartDate });
            membership.HasOne(m => m.Resource).WithMany().OnDelete(DeleteBehavior.Restrict);
            membership.HasOne(m => m.Member).WithMany().HasForeignKey(m => m.MemberId).OnDelete(DeleteBehavior.Cascade);
            membership.ToTable(t => t.HasCheckConstraint("CK_Memberships_Dates", "\"EndDate\" >= \"StartDate\""));
        });

        modelBuilder.Entity<OpeningHours>(hours =>
        {
            hours.HasKey(h => h.Day);
            hours.Property(h => h.Day).ValueGeneratedNever();
            hours.ToTable(t => t.HasCheckConstraint(
                "CK_OpeningHours_Minutes", "\"OpensMinute\" >= 0 AND \"ClosesMinute\" <= 1440 AND \"OpensMinute\" < \"ClosesMinute\""));
            hours.HasData(DefaultOpeningHours());
        });

        modelBuilder.Entity<UnavailablePeriod>(period =>
        {
            period.Property(p => p.Reason).HasMaxLength(150);
            period.HasIndex(p => new { p.ResourceId, p.StartUtc });
            period.HasOne(p => p.Resource).WithMany().OnDelete(DeleteBehavior.Cascade);
            period.ToTable(t => t.HasCheckConstraint("CK_UnavailablePeriods_Time", "\"EndUtc\" > \"StartUtc\""));
        });

        modelBuilder.Entity<EndedSession>(ended =>
        {
            ended.Property(e => e.SessionId).HasMaxLength(255);
            ended.Property(e => e.Subject).HasMaxLength(255);
            ended.HasIndex(e => e.SessionId);
            ended.HasIndex(e => e.Subject);
        });

        modelBuilder.Entity<Settings>(settings =>
        {
            settings.Property(s => s.Id).ValueGeneratedNever();
            settings.Property(s => s.OrganizationName).HasMaxLength(150);
            settings.Property(s => s.TimeZoneId).HasMaxLength(64);
            settings.Property(s => s.LastImportId).HasMaxLength(100);
            settings.HasData(new Settings { Id = 1 });
        });
    }

    /// <summary>Monday to Friday 7:00–18:00, closed at weekends.</summary>
    public static OpeningHours[] DefaultOpeningHours() =>
        Enum.GetValues<DayOfWeek>().Select(day => new OpeningHours
        {
            Day = day,
            IsOpen = day is not (DayOfWeek.Saturday or DayOfWeek.Sunday),
            OpensMinute = 7 * 60,
            ClosesMinute = 18 * 60,
        }).ToArray();

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private sealed class NullableUtcConverter() : ValueConverter<DateTime?, DateTime?>(
        v => v == null ? null : v.Value.Kind == DateTimeKind.Utc ? v : v.Value.ToUniversalTime(),
        v => v == null ? null : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc));
}

public sealed class SqliteBookingDbContext(DbContextOptions<SqliteBookingDbContext> options) : BookingDbContext(options);

public sealed class PostgresBookingDbContext(DbContextOptions<PostgresBookingDbContext> options) : BookingDbContext(options);
