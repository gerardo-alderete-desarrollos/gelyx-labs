namespace GelyxLabs.Infrastructure.Persistence.Configurations;

using GelyxLabs.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

public sealed class BillingProfileConfiguration : IEntityTypeConfiguration<BillingProfile>
{
    public void Configure(EntityTypeBuilder<BillingProfile> builder)
    {
        builder.ToTable("billing_profiles");
        builder.HasKey(profile => profile.Id);
        builder.Property(profile => profile.Rfc).HasMaxLength(13).IsRequired();
        builder.Property(profile => profile.LegalName).HasMaxLength(300).IsRequired();
        builder.Property(profile => profile.TaxRegime).HasMaxLength(5).IsRequired();
        builder.Property(profile => profile.PostalCode).HasMaxLength(10).IsRequired();
        builder.Property(profile => profile.CfdiUse).HasMaxLength(5).IsRequired();
        builder.Property(profile => profile.Email).HasMaxLength(256).IsRequired();
        builder.HasIndex(profile => profile.LeadId).IsUnique();
    }
}

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices");
        builder.HasKey(invoice => invoice.Id);
        builder.Property(invoice => invoice.Status).HasMaxLength(20).IsRequired();
        builder.Property(invoice => invoice.Type).HasMaxLength(10).IsRequired();
        builder.Property(invoice => invoice.Series).HasMaxLength(10).IsRequired();
        builder.Property(invoice => invoice.Uuid).HasMaxLength(50);
        builder.Property(invoice => invoice.ReceiverRfc).HasMaxLength(13).IsRequired();
        builder.Property(invoice => invoice.ReceiverName).HasMaxLength(300).IsRequired();
        builder.Property(invoice => invoice.ReceiverTaxRegime).HasMaxLength(5).IsRequired();
        builder.Property(invoice => invoice.ReceiverPostalCode).HasMaxLength(10).IsRequired();
        builder.Property(invoice => invoice.CfdiUse).HasMaxLength(5).IsRequired();
        builder.Property(invoice => invoice.PaymentForm).HasMaxLength(3).IsRequired();
        builder.Property(invoice => invoice.PaymentMethod).HasMaxLength(3).IsRequired();
        builder.Property(invoice => invoice.Currency).HasMaxLength(3).IsRequired();
        builder.Property(invoice => invoice.PacName).HasMaxLength(100);
        builder.Property(invoice => invoice.ErrorCode).HasMaxLength(100);
        builder.Property(invoice => invoice.CancelReason).HasMaxLength(10);
        builder.Property(invoice => invoice.Subtotal).HasPrecision(14, 2);
        builder.Property(invoice => invoice.Tax).HasPrecision(14, 2);
        builder.Property(invoice => invoice.RetentionIsr).HasPrecision(14, 2);
        builder.Property(invoice => invoice.RetentionIva).HasPrecision(14, 2);
        builder.Property(invoice => invoice.Total).HasPrecision(14, 2);
        builder.HasIndex(invoice => new { invoice.Series, invoice.Folio }).IsUnique();
        builder.HasIndex(invoice => invoice.Uuid);
        builder.HasIndex(invoice => invoice.ClientProjectId);
        builder.HasIndex(invoice => invoice.PaymentReceiptId).IsUnique().HasFilter("payment_receipt_id IS NOT NULL");
    }
}
