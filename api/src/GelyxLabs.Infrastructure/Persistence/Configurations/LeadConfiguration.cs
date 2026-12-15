using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using GelyxLabs.Domain.Entities;

namespace GelyxLabs.Infrastructure.Persistence.Configurations;

public class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> builder)
    {
        builder.ToTable("leads");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.Name).HasMaxLength(200).IsRequired();
        builder.Property(l => l.Email).HasMaxLength(200).IsRequired();
        builder.Property(l => l.Phone).HasMaxLength(50);
        builder.Property(l => l.Company).HasMaxLength(200);
        builder.Property(l => l.Service).HasMaxLength(100);
        builder.Property(l => l.Budget).HasMaxLength(100);
        builder.Property(l => l.Message).HasMaxLength(4000).IsRequired();
        builder.Property(l => l.Status).HasMaxLength(50).IsRequired();
        builder.Property(l => l.Notes).HasMaxLength(4000);
        builder.Property(l => l.ResponseChannel).HasMaxLength(50);
        builder.Property(l => l.ProjectType).HasMaxLength(100);
        builder.Property(l => l.Timeline).HasMaxLength(100);
        builder.Property(l => l.PreferredContact).HasMaxLength(50);
        builder.Property(l => l.MeetingStatus).HasMaxLength(50);
        builder.Property(l => l.Source).HasMaxLength(100);
        builder.Property(l => l.QuoteJson).HasColumnType("jsonb");
        builder.Property(l => l.QuoteTotal).HasPrecision(12, 2);
        builder.Property(l => l.ResponseSubject).HasMaxLength(300);
        builder.Property(l => l.ResponseBody);
        builder.Property(l => l.CreatedAt).IsRequired();

        builder.HasIndex(l => l.Email);
        builder.HasIndex(l => l.Status);
        builder.HasIndex(l => l.CreatedAt);
    }
}

public class LeadActivityConfiguration : IEntityTypeConfiguration<LeadActivity>
{
    public void Configure(EntityTypeBuilder<LeadActivity> builder)
    {
        builder.ToTable("lead_activities");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Type).HasMaxLength(50).IsRequired();
        builder.Property(a => a.Description).HasMaxLength(1000).IsRequired();
        builder.HasIndex(a => a.LeadId);
        builder.HasIndex(a => a.CreatedAt);
    }
}
