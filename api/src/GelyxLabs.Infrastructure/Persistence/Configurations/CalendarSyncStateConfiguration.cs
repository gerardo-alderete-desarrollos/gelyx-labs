using GelyxLabs.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GelyxLabs.Infrastructure.Persistence.Configurations;

public sealed class CalendarSyncStateConfiguration : IEntityTypeConfiguration<CalendarSyncState>
{
    public void Configure(EntityTypeBuilder<CalendarSyncState> builder)
    {
        builder.ToTable("calendar_sync_states");
        builder.HasKey(state => state.CalendarId);
        builder.Property(state => state.CalendarId).HasMaxLength(200);
        builder.Property(state => state.SyncToken).HasMaxLength(2000);
        builder.Property(state => state.UpdatedAt).IsRequired();
    }
}
