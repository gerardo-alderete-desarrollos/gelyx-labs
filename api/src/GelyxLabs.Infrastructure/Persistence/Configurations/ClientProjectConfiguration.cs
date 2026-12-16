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
        builder.Property(p => p.Folio).HasMaxLength(30);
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
        builder.Property(i => i.ReminderCount).HasDefaultValue(0);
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

public class FinalQuoteConfiguration : IEntityTypeConfiguration<FinalQuote>
{
    public void Configure(EntityTypeBuilder<FinalQuote> builder)
    {
        builder.ToTable("final_quotes");
        builder.HasKey(q => q.Id);
        builder.Property(q => q.ItemsJson).HasColumnType("jsonb").IsRequired();
        builder.Property(q => q.Folio).HasMaxLength(30);
        builder.Property(q => q.Subtotal).HasPrecision(12, 2);
        builder.Property(q => q.Tax).HasPrecision(12, 2);
        builder.Property(q => q.Total).HasPrecision(12, 2);
        builder.Property(q => q.DepositAmount).HasPrecision(12, 2);
        builder.Property(q => q.Conditions);
        builder.Property(q => q.Status).HasMaxLength(30).IsRequired();
        builder.Property(q => q.Token).HasMaxLength(100).IsRequired();
        builder.Property(q => q.DocumentHash).HasMaxLength(100);
        builder.Property(q => q.ReceiptReminderCount).HasDefaultValue(0);
        builder.Property(q => q.OtpHash).HasMaxLength(100);
        builder.Property(q => q.OtpAttempts).HasDefaultValue(0);
        builder.HasIndex(q => q.Token).IsUnique();
        builder.HasIndex(q => q.ClientProjectId);
    }
}

public class QuoteSignatureConfiguration : IEntityTypeConfiguration<QuoteSignature>
{
    public void Configure(EntityTypeBuilder<QuoteSignature> builder)
    {
        builder.ToTable("quote_signatures");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.SignerType).HasMaxLength(20).IsRequired();
        builder.Property(s => s.SignerName).HasMaxLength(200).IsRequired();
        builder.Property(s => s.SignerEmail).HasMaxLength(200);
        builder.Property(s => s.SignerRfc).HasMaxLength(20);
        builder.Property(s => s.SignerPosition).HasMaxLength(100);
        builder.Property(s => s.Ip).HasMaxLength(64);
        builder.Property(s => s.UserAgent).HasMaxLength(400);
        builder.Property(s => s.DocumentHash).HasMaxLength(100).IsRequired();
        builder.Property(s => s.DocumentSnapshot);
        builder.HasIndex(s => s.FinalQuoteId);
    }
}

public class PaymentReceiptConfiguration : IEntityTypeConfiguration<PaymentReceipt>
{
    public void Configure(EntityTypeBuilder<PaymentReceipt> builder)
    {
        builder.ToTable("payment_receipts");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Amount).HasPrecision(12, 2);
        builder.Property(r => r.Reference).HasMaxLength(200);
        builder.Property(r => r.Link).HasMaxLength(500);
        builder.Property(r => r.Status).HasMaxLength(20).IsRequired();
        builder.HasIndex(r => r.ClientProjectId);
        builder.HasIndex(r => r.MilestoneId);
    }
}

public class PaymentMilestoneConfiguration : IEntityTypeConfiguration<PaymentMilestone>
{
    public void Configure(EntityTypeBuilder<PaymentMilestone> builder)
    {
        builder.ToTable("payment_milestones");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Concept).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Percentage).HasPrecision(8, 4);
        builder.Property(m => m.Amount).HasPrecision(12, 2);
        builder.Property(m => m.TriggerType).HasMaxLength(20).IsRequired();
        builder.Property(m => m.TriggerStatus).HasMaxLength(50);
        builder.Property(m => m.Status).HasMaxLength(20).IsRequired();
        builder.Property(m => m.WaivedReason).HasMaxLength(500);
        builder.HasIndex(m => m.ClientProjectId);
        builder.HasIndex(m => m.FinalQuoteId);
    }
}

public class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> builder)
    {
        builder.ToTable("stored_files");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.FileName).HasMaxLength(255).IsRequired();
        builder.Property(f => f.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(f => f.Scope).HasMaxLength(30).IsRequired();
        builder.Property(f => f.AccessToken).HasMaxLength(100);
        builder.Property(f => f.Content).HasColumnType("bytea").IsRequired();
        builder.HasIndex(f => f.AccessToken);
    }
}
