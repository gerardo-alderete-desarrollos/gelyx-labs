using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using GelyxLabs.Domain.Entities;

namespace GelyxLabs.Infrastructure.Persistence.Configurations;

public class ClientProjectConfiguration : IEntityTypeConfiguration<ClientProject>
{
    public void Configure(EntityTypeBuilder<ClientProject> builder)
    {
        builder.ToTable("client_projects");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Status).HasMaxLength(50).IsRequired();
        builder.Property(p => p.SupportPlanName).HasMaxLength(100);
        builder.HasIndex(p => p.LeadId);
    }
}

public class ProjectIntakeConfiguration : IEntityTypeConfiguration<ProjectIntake>
{
    public void Configure(EntityTypeBuilder<ProjectIntake> builder)
    {
        builder.ToTable("project_intakes");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Token).HasMaxLength(100).IsRequired();
        builder.Property(i => i.Status).HasMaxLength(30).IsRequired();
        builder.HasIndex(i => i.Token).IsUnique();
        builder.HasIndex(i => i.ClientProjectId);
    }
}

public class ProjectIntakeItemConfiguration : IEntityTypeConfiguration<ProjectIntakeItem>
{
    public void Configure(EntityTypeBuilder<ProjectIntakeItem> builder)
    {
        builder.ToTable("project_intake_items");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Category).HasMaxLength(50).IsRequired();
        builder.Property(i => i.Key).HasMaxLength(100).IsRequired();
        builder.Property(i => i.Label).HasMaxLength(300).IsRequired();
        builder.Property(i => i.Value).HasMaxLength(2000);
        builder.Property(i => i.Status).HasMaxLength(30).IsRequired();
        builder.HasIndex(i => i.IntakeId);
    }
}
