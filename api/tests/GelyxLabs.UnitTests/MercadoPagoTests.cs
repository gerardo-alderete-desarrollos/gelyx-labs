using System.Security.Cryptography;
using System.Text;
using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Payments;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class MercadoPagoSignatureTests
{
    private static string Sign(string secret, string manifest) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(manifest))).ToLowerInvariant();

    [Fact]
    public void IsValid_AcceptsTheDocumentedManifest()
    {
        const string secret = "test-secret";
        const string dataId = "12345";
        const string requestId = "req-1";
        const string ts = "1704908010";
        var v1 = Sign(secret, $"id:{dataId};request-id:{requestId};ts:{ts};");

        Assert.True(MercadoPagoSignature.IsValid(secret, dataId, requestId, $"ts={ts},v1={v1}"));
        Assert.False(MercadoPagoSignature.IsValid(secret, "999", requestId, $"ts={ts},v1={v1}"));
        Assert.False(MercadoPagoSignature.IsValid(secret, dataId, requestId, $"ts={ts},v1=deadbeef"));
        Assert.False(MercadoPagoSignature.IsValid(null, dataId, requestId, $"ts={ts},v1={v1}"));
        Assert.False(MercadoPagoSignature.IsValid(secret, dataId, requestId, null));
    }
}

public sealed class MercadoPagoWebhookTests
{
    [Fact]
    public async Task ApprovedPayment_MarksMilestonePaidAndCreatesVerifiedReceipt()
    {
        var milestone = new PaymentMilestone { Concept = "Anticipo", Status = "due" };
        var provider = Substitute.For<IPaymentProvider>();
        provider.GetPaymentAsync("pay-1", Arg.Any<CancellationToken>())
            .Returns(new PaymentInfo("pay-1", "approved", milestone.Id.ToString(), 580m));
        var repository = Substitute.For<IFinalQuotesRepository>();
        repository.FindMilestoneAsync(milestone.Id, Arg.Any<CancellationToken>()).Returns(milestone);
        repository.GetReceiptsAsync(milestone.ClientProjectId, Arg.Any<CancellationToken>()).Returns([]);
        var notifications = Substitute.For<INotificationService>();

        var handler = new ProcessMercadoPagoPaymentHandler(provider, repository, Substitute.For<IProjectStatusAutomation>(), notifications, Substitute.For<IAuditLogger>());
        var result = await handler.Handle(new ProcessMercadoPagoPaymentCommand("pay-1"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
        Assert.Equal("paid", milestone.Status);
        Assert.NotNull(milestone.PaidAt);
        await repository.Received(1).AddReceiptAsync(
            Arg.Is<PaymentReceipt>(receipt => receipt.MilestoneId == milestone.Id && receipt.Reference == "pay-1" && receipt.Status == "verified" && receipt.Amount == 580m),
            Arg.Any<CancellationToken>());
        await repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await notifications.Received(1).NotifyAsync(
            Arg.Is<NotificationRequest>(notification => notification.Type == "payment.approved"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NonApprovedPayment_DoesNothing()
    {
        var provider = Substitute.For<IPaymentProvider>();
        provider.GetPaymentAsync("pay-2", Arg.Any<CancellationToken>())
            .Returns(new PaymentInfo("pay-2", "pending", Guid.NewGuid().ToString(), 580m));

        var handler = new ProcessMercadoPagoPaymentHandler(provider, Substitute.For<IFinalQuotesRepository>(),
            Substitute.For<IProjectStatusAutomation>(), Substitute.For<INotificationService>(), Substitute.For<IAuditLogger>());
        var result = await handler.Handle(new ProcessMercadoPagoPaymentCommand("pay-2"), CancellationToken.None);

        Assert.False(result.Value);
    }

    [Fact]
    public async Task AlreadyReconciledPayment_DoesNotDuplicateTheReceipt()
    {
        var milestone = new PaymentMilestone { Status = "due" };
        var provider = Substitute.For<IPaymentProvider>();
        provider.GetPaymentAsync("pay-3", Arg.Any<CancellationToken>())
            .Returns(new PaymentInfo("pay-3", "approved", milestone.Id.ToString(), 580m));
        var repository = Substitute.For<IFinalQuotesRepository>();
        repository.FindMilestoneAsync(milestone.Id, Arg.Any<CancellationToken>()).Returns(milestone);
        repository.GetReceiptsAsync(milestone.ClientProjectId, Arg.Any<CancellationToken>())
            .Returns([new PaymentReceipt { MilestoneId = milestone.Id, Reference = "pay-3" }]);

        var handler = new ProcessMercadoPagoPaymentHandler(provider, repository,
            Substitute.For<IProjectStatusAutomation>(), Substitute.For<INotificationService>(), Substitute.For<IAuditLogger>());
        var result = await handler.Handle(new ProcessMercadoPagoPaymentCommand("pay-3"), CancellationToken.None);

        Assert.False(result.Value);
        await repository.DidNotReceive().AddReceiptAsync(Arg.Any<PaymentReceipt>(), Arg.Any<CancellationToken>());
    }
}

public sealed class PaymentLinksTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Web:PublicBaseUrl"] = "https://web.test",
            ["MercadoPago:WebhookUrl"] = "https://api.test/api/v1/public/payments/mercadopago"
        })
        .Build();

    [Fact]
    public async Task PublicPaymentLink_ValidatesTheQuoteAndCreatesThePreference()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        var quote = new FinalQuote { Status = FinalQuoteStatuses.SignedBoth, Token = "tok" };
        var project = new ClientProject { LeadId = Guid.NewGuid() };
        quote.ClientProjectId = project.Id;
        var milestone = new PaymentMilestone { ClientProjectId = project.Id, FinalQuoteId = quote.Id, Concept = "Anticipo", Amount = 580m, Status = "due" };
        repository.FindFinalQuoteByTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(quote);
        repository.FindProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        repository.FindLeadAsync(project.LeadId!.Value, Arg.Any<CancellationToken>()).Returns(new Lead { Email = "ana@example.com" });
        repository.FindMilestoneAsync(milestone.Id, Arg.Any<CancellationToken>()).Returns(milestone);
        var provider = Substitute.For<IPaymentProvider>();
        provider.CreatePreferenceAsync(Arg.Any<PaymentPreferenceRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentPreferenceDto("pref-1", "https://mp.test/checkout"));

        var handler = new CreateQuoteMilestonePaymentHandler(repository, provider, Configuration, Substitute.For<IAuditLogger>());
        var result = await handler.Handle(new CreateQuoteMilestonePaymentCommand("tok", milestone.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("https://mp.test/checkout", result.Value.InitPoint);
        await provider.Received(1).CreatePreferenceAsync(
            Arg.Is<PaymentPreferenceRequest>(request =>
                request.MilestoneId == milestone.Id &&
                request.Amount == 580m &&
                request.PayerEmail == "ana@example.com" &&
                request.NotificationUrl == "https://api.test/api/v1/public/payments/mercadopago" &&
                request.SuccessUrl == "https://web.test/firma/tok?pago=exitoso"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PublicPaymentLink_RequiresBothSignatures()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        repository.FindFinalQuoteByTokenAsync("tok", Arg.Any<CancellationToken>())
            .Returns(new FinalQuote { Status = FinalQuoteStatuses.Sent, Token = "tok" });

        var handler = new CreateQuoteMilestonePaymentHandler(repository, Substitute.For<IPaymentProvider>(), Configuration, Substitute.For<IAuditLogger>());
        var result = await handler.Handle(new CreateQuoteMilestonePaymentCommand("tok", Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("final_quote_not_signed", result.Error.Code);
    }

    [Fact]
    public async Task PublicPaymentLink_RejectsMilestonesFromAnotherQuote()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        var quote = new FinalQuote { Status = FinalQuoteStatuses.SignedBoth, Token = "tok" };
        repository.FindFinalQuoteByTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(quote);
        var milestone = new PaymentMilestone { ClientProjectId = Guid.NewGuid() };
        repository.FindMilestoneAsync(milestone.Id, Arg.Any<CancellationToken>()).Returns(milestone);

        var handler = new CreateQuoteMilestonePaymentHandler(repository, Substitute.For<IPaymentProvider>(), Configuration, Substitute.For<IAuditLogger>());
        var result = await handler.Handle(new CreateQuoteMilestonePaymentCommand("tok", milestone.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("payment_milestone_not_found", result.Error.Code);
    }

    [Fact]
    public async Task PublicPaymentLink_ReturnsAProviderErrorWhenMercadoPagoFails()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        var quote = new FinalQuote { Status = FinalQuoteStatuses.SignedBoth, Token = "tok" };
        var project = new ClientProject();
        quote.ClientProjectId = project.Id;
        var milestone = new PaymentMilestone { ClientProjectId = project.Id, Status = "due", Amount = 100m };
        repository.FindFinalQuoteByTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(quote);
        repository.FindProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        repository.FindMilestoneAsync(milestone.Id, Arg.Any<CancellationToken>()).Returns(milestone);
        var provider = Substitute.For<IPaymentProvider>();
        provider.CreatePreferenceAsync(Arg.Any<PaymentPreferenceRequest>(), Arg.Any<CancellationToken>())
            .Returns<Task<PaymentPreferenceDto>>(_ => throw new HttpRequestException("boom"));

        var handler = new CreateQuoteMilestonePaymentHandler(repository, provider, Configuration, Substitute.For<IAuditLogger>());
        var result = await handler.Handle(new CreateQuoteMilestonePaymentCommand("tok", milestone.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("payment_provider_unavailable", result.Error.Code);
    }
}
