using GelyxLabs.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GelyxLabs.Infrastructure.Persistence.Configurations;

public sealed class NpsSurveyConfiguration : IEntityTypeConfiguration<NpsSurvey>
{
    public void Configure(EntityTypeBuilder<NpsSurvey> builder)
    {
        builder.ToTable("nps_surveys");
        builder.HasKey(survey => survey.Id);
        builder.Property(survey => survey.Token).HasMaxLength(100).IsRequired();
        builder.Property(survey => survey.Email).HasMaxLength(200).IsRequired();
        builder.Property(survey => survey.Name).HasMaxLength(200);
        builder.Property(survey => survey.Status).HasMaxLength(20).IsRequired();
        builder.Property(survey => survey.Comment).HasMaxLength(2000);
        builder.Property(survey => survey.CreatedAt).IsRequired();
        builder.HasIndex(survey => survey.Token).IsUnique();
        builder.HasIndex(survey => survey.ClientProjectId).IsUnique();
        builder.HasIndex(survey => survey.AnsweredAt);
    }
}
