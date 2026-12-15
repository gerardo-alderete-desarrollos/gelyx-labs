using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using GelyxLabs.Domain.Entities;

namespace GelyxLabs.Infrastructure.Persistence.Configurations;

public class MeetingConfiguration : IEntityTypeConfiguration<Meeting>
{
    public void Configure(EntityTypeBuilder<Meeting> builder)
    {
        builder.ToTable("meetings");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.MeetingTypeKey).HasMaxLength(50).IsRequired();
        builder.Property(m => m.Status).HasMaxLength(30).IsRequired();
        builder.Property(m => m.AttendeeName).HasMaxLength(200).IsRequired();
        builder.Property(m => m.AttendeeEmail).HasMaxLength(200).IsRequired();
        builder.Property(m => m.AttendeePhone).HasMaxLength(50);
        builder.Property(m => m.GoogleEventId).HasMaxLength(200);
        builder.Property(m => m.AttendeeToken).HasMaxLength(100);
        builder.HasIndex(m => m.AttendeeToken).IsUnique();
        builder.Property(m => m.StartsAt).IsRequired();
        builder.Property(m => m.CreatedAt).IsRequired();
        builder.HasIndex(m => m.StartsAt);
        builder.HasIndex(m => m.LeadId);
    }
}

public class MeetingInvitationConfiguration : IEntityTypeConfiguration<MeetingInvitation>
{
    public void Configure(EntityTypeBuilder<MeetingInvitation> builder)
    {
        builder.ToTable("meeting_invitations");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.MeetingTypeKey).HasMaxLength(50).IsRequired();
        builder.Property(i => i.Token).HasMaxLength(100).IsRequired();
        builder.HasIndex(i => i.Token).IsUnique();
        builder.HasIndex(i => i.LeadId);
    }
}

public class HolidayConfiguration : IEntityTypeConfiguration<Holiday>
{
    public void Configure(EntityTypeBuilder<Holiday> builder)
    {
        builder.ToTable("holidays");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Name).HasMaxLength(200).IsRequired();
        builder.HasIndex(h => h.Date).IsUnique();

        // Official Mexican holidays (plus bridges) for 2026 and 2027.
        builder.HasData(
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2601", "2026-01-01", "Año Nuevo"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2602", "2026-02-02", "Día de la Constitución (puente)"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2603", "2026-03-16", "Natalicio de Benito Juárez (puente)"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2604", "2026-05-01", "Día del Trabajo"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2605", "2026-09-16", "Día de la Independencia"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2606", "2026-11-16", "Revolución Mexicana (puente)"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2607", "2026-12-25", "Navidad"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2701", "2027-01-01", "Año Nuevo"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2702", "2027-02-01", "Día de la Constitución (puente)"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2703", "2027-03-15", "Natalicio de Benito Juárez (puente)"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2704", "2027-05-01", "Día del Trabajo"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2705", "2027-09-16", "Día de la Independencia"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2706", "2027-11-15", "Revolución Mexicana (puente)"),
            Holiday("3f0c9a52-1b2d-4e77-8a44-0d9f6c1e2707", "2027-12-25", "Navidad"));
    }

    private static Holiday Holiday(string id, string date, string name) => new()
    {
        Id = Guid.Parse(id),
        Date = DateOnly.Parse(date),
        Name = name,
        IsBridge = name.Contains("puente")
    };
}

public class AdvisorConfiguration : IEntityTypeConfiguration<Advisor>
{
    public void Configure(EntityTypeBuilder<Advisor> builder)
    {
        builder.ToTable("advisors");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Name).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Email).HasMaxLength(200).IsRequired();
        builder.Property(a => a.CalendarId).HasMaxLength(300);
        builder.HasIndex(a => a.UserId).IsUnique();

        // Default advisor placeholder; the admin can add/remove advisors.
        builder.HasData(new Advisor
        {
            Id = Guid.Parse("7a1f0c96-2f4b-4a63-9d0e-3c5b8f2a1e01"),
            Name = "GELYX Labs",
            Email = "gelyxlabs@gmail.com",
            CalendarId = null,
            IsActive = true,
            SortOrder = 10
        });
    }
}

public class MeetingTypeConfiguration : IEntityTypeConfiguration<MeetingType>
{
    public void Configure(EntityTypeBuilder<MeetingType> builder)
    {
        builder.ToTable("meeting_types");
        builder.HasKey(t => t.Key);
        builder.Property(t => t.Key).HasMaxLength(50);
        builder.Property(t => t.Name).HasMaxLength(200).IsRequired();

        builder.HasData(
            new MeetingType { Key = "discovery", Name = "Videollamada inicial", DurationMinutes = 60, ExtensionMinutes = 30, RequiresSupportPlan = false, IsActive = true, SortOrder = 10 },
            new MeetingType { Key = "first_review", Name = "Primera revisión", DurationMinutes = 45, ExtensionMinutes = 0, RequiresSupportPlan = false, IsActive = true, SortOrder = 20 },
            new MeetingType { Key = "delivery", Name = "Entrega de proyecto", DurationMinutes = 60, ExtensionMinutes = 0, RequiresSupportPlan = false, IsActive = true, SortOrder = 30 },
            new MeetingType { Key = "support_report", Name = "Reporte mensual de soporte", DurationMinutes = 30, ExtensionMinutes = 0, RequiresSupportPlan = true, IsActive = true, SortOrder = 40 });
    }
}

public class MeetingReminderConfiguration : IEntityTypeConfiguration<MeetingReminder>
{
    public void Configure(EntityTypeBuilder<MeetingReminder> builder)
    {
        builder.ToTable("meeting_reminders");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Kind).HasMaxLength(10).IsRequired();
        builder.Property(r => r.Status).HasMaxLength(20).IsRequired();
        builder.HasIndex(r => new { r.Status, r.SendAt });
        builder.HasIndex(r => r.MeetingId);
    }
}
