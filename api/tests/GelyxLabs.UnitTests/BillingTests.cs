using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Application.Abstractions.Settings;
using GelyxLabs.Application.Features.Billing;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Common;
using GelyxLabs.Domain.Entities;
using GelyxLabs.Infrastructure.Services.Billing;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class BillingTests
{
    [Fact]
    public void Calculator_SplitsTheGrossAmountAndAppliesRetentions()
    {
        var plain = BillingCalculator.FromGross(11600m, applyRetentions: false);
        Assert.Equal(10000m, plain.Subtotal);
        Assert.Equal(1600m, plain.Tax);
        Assert.Equal(0m, plain.RetentionIsr);
        Assert.Equal(11600m, plain.Total);

        var retained = BillingCalculator.FromGross(11600m, applyRetentions: true);
        Assert.Equal(125m, retained.RetentionIsr);
        Assert.Equal(1066.67m, retained.RetentionIva);
        Assert.Equal(10408.33m, retained.Total);

        var edited = BillingCalculator.FromGross(11600m, applyRetentions: true, isrOverride: 0m, ivaRetentionOverride: 0m);
        Assert.Equal(11600m, edited.Total);
    }

    [Fact]
    public void Calculator_AppliesRetentionsOnlyToMoralPersons()
    {
        Assert.True(BillingCalculator.RetentionsApplyTo("ACM010101ABC"));
        Assert.False(BillingCalculator.RetentionsApplyTo("XAXX010101000"));
        Assert.False(BillingCalculator.RetentionsApplyTo(null));
    }

    private static IAppSettingsService IssuerSettings()
    {
        var settings = Substitute.For<IAppSettingsService>();
        var values = new Dictionary<string, string>
        {
            ["billing.rfc"] = "\"SACL890420DD7\"",
            ["billing.legalName"] = "\"Lynda Angelica Sandoval Cortes\"",
            ["billing.taxRegime"] = "\"626\"",
            ["billing.postalCode"] = "\"52924\"",
            ["billing.email"] = "\"facturacion@example.com\"",
            ["billing.series"] = "\"A\""
        };
        foreach (var (key, value) in values)
            settings.GetAsync(key, Arg.Any<CancellationToken>()).Returns(new AppSettingValue(key, value, "string", DateTimeOffset.UtcNow, null));
        return settings;
    }

    private static (IBillingRepository Billing, IFinalQuotesRepository Quotes, PaymentReceipt Receipt, IPacService Pac) SetupReceipt(string receiptStatus = "verified")
    {
        var billing = Substitute.For<IBillingRepository>();
        var quotes = Substitute.For<IFinalQuotesRepository>();
        var pac = Substitute.For<IPacService>();
        pac.Name.Returns("sandbox");
        pac.StampAsync(Arg.Any<CfdiDocument>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new PacStampResult("UUID-1", "<cfdi/>", DateTimeOffset.UtcNow, "sandbox")));
        pac.CancelAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result.Success());

        var lead = new Lead { Name = "Cliente" };
        var project = new ClientProject { LeadId = lead.Id };
        var receipt = new PaymentReceipt { ClientProjectId = project.Id, Amount = 11600m, Status = receiptStatus };
        quotes.FindReceiptAsync(receipt.Id, Arg.Any<CancellationToken>()).Returns(receipt);
        quotes.FindProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        quotes.FindLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        billing.NextInvoiceFolioAsync("A", Arg.Any<CancellationToken>()).Returns(1);
        return (billing, quotes, receipt, pac);
    }

    [Fact]
    public async Task CreateInvoice_StampsVerifiedReceipts()
    {
        var (billing, quotes, receipt, pac) = SetupReceipt();
        Invoice? saved = null;
        await billing.AddInvoiceAsync(Arg.Do<Invoice>(invoice => saved = invoice), Arg.Any<CancellationToken>());
        var handler = new CreateInvoiceHandler(billing, quotes, IssuerSettings(), pac, Substitute.For<ICurrentUserService>(), Substitute.For<IAuditLogger>());

        var result = await handler.Handle(new CreateInvoiceCommand(receipt.Id,
            new ReceiverInput("ACM010101ABC", "Acme SA", "601", "06000", "G03", "pagos@acme.example")), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(saved);
        Assert.Equal("stamped", saved!.Status);
        Assert.Equal("UUID-1", saved.Uuid);
        Assert.Equal(10000m, saved.Subtotal);
        Assert.Equal(saved.Subtotal + saved.Tax - saved.RetentionIsr - saved.RetentionIva, saved.Total);
        Assert.Equal(10408.33m, saved.Total);
        await billing.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateInvoice_RejectsUnverifiedReceiptsAndDuplicates()
    {
        var (billing, quotes, receipt, pac) = SetupReceipt(receiptStatus: "pending");
        var handler = new CreateInvoiceHandler(billing, quotes, IssuerSettings(), pac, Substitute.For<ICurrentUserService>(), Substitute.For<IAuditLogger>());
        var receiver = new ReceiverInput("ACM010101ABC", "Acme SA", "601", "06000", "G03", "pagos@acme.example");

        var notVerified = await handler.Handle(new CreateInvoiceCommand(receipt.Id, receiver), CancellationToken.None);
        Assert.Equal("payment_receipt_not_verified", notVerified.Error.Code);

        receipt.Status = "verified";
        billing.ReceiptHasInvoiceAsync(receipt.Id, Arg.Any<CancellationToken>()).Returns(true);
        var duplicated = await handler.Handle(new CreateInvoiceCommand(receipt.Id, receiver), CancellationToken.None);
        Assert.Equal("invoice_already_exists", duplicated.Error.Code);
    }

    [Fact]
    public async Task CreateInvoice_FailsWhenTheIssuerIsNotConfigured()
    {
        var (billing, quotes, receipt, pac) = SetupReceipt();
        var handler = new CreateInvoiceHandler(billing, quotes, Substitute.For<IAppSettingsService>(), pac, Substitute.For<ICurrentUserService>(), Substitute.For<IAuditLogger>());

        var result = await handler.Handle(new CreateInvoiceCommand(receipt.Id,
            new ReceiverInput("ACM010101ABC", "Acme SA", "601", "06000", "G03", "pagos@acme.example")), CancellationToken.None);

        Assert.Equal("billing_issuer_not_configured", result.Error.Code);
        await pac.DidNotReceive().StampAsync(Arg.Any<CfdiDocument>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelInvoice_OnlyWorksForStampedInvoices()
    {
        var billing = Substitute.For<IBillingRepository>();
        var pac = Substitute.For<IPacService>();
        pac.CancelAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result.Success());
        var invoice = new Invoice { Status = "stamped", Uuid = "UUID-1" };
        billing.FindInvoiceAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);
        var handler = new CancelInvoiceHandler(billing, pac, Substitute.For<IAuditLogger>());

        var result = await handler.Handle(new CancelInvoiceCommand(invoice.Id, "02"), CancellationToken.None);
        Assert.True(result.IsSuccess);
        Assert.Equal("cancelled", invoice.Status);
        Assert.Equal("02", invoice.CancelReason);

        invoice.Status = "cancelled";
        var again = await handler.Handle(new CancelInvoiceCommand(invoice.Id, "02"), CancellationToken.None);
        Assert.Equal("invoice_invalid_status", again.Error.Code);
    }

    [Fact]
    public async Task SandboxPac_ReturnsAUuidAndCfdiShapedXml()
    {
        var pac = new SandboxPacService();
        var document = new CfdiDocument("A", 7, DateTimeOffset.UtcNow, "SACL890420DD7", "Lynda", "626", "52924",
            "ACM010101ABC", "Acme SA", "601", "06000", "G03",
            [new CfdiConcept("Sitio web", 1, 10000m)], 10000m, 1600m, 125m, 1066.67m, 10408.33m, "03", "PUE", "MXN", null);

        var result = await pac.StampAsync(document, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(36, result.Value.Uuid.Length);
        Assert.Contains("cfdi:Comprobante", result.Value.Xml);
        Assert.Contains("RegimenFiscal=\"626\"", result.Value.Xml);
        Assert.Contains("Rfc=\"ACM010101ABC\"", result.Value.Xml);
        Assert.Contains("UUID=", result.Value.Xml);
        Assert.True((await pac.CancelAsync(result.Value.Uuid, "02", CancellationToken.None)).IsSuccess);
    }
}
