using GelyxLabs.Application.Abstractions.Settings;
using Microsoft.Extensions.Configuration;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Domain.Entities;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class PublicContractHandlerTests
{
    [Fact]
    public async Task GetPublicContract_IncludesLeadQuoteScopeAndClientIdentity()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        var quote = new FinalQuote
        {
            Id = Guid.NewGuid(),
            ClientProjectId = Guid.NewGuid(),
            Token = "tok",
            Status = FinalQuoteStatuses.Sent,
            Folio = "GLX-P-2026-0001",
            Version = 1,
            Subtotal = 10000m,
            Tax = 1600m,
            Total = 11600m,
            DepositAmount = 5800m,
            ItemsJson = "[{\"concept\":\"Diseno\",\"quantity\":1,\"unitPrice\":10000}]",
            EstimatedDeliveryAt = DateTimeOffset.UtcNow.AddDays(20)
        };
        var project = new ClientProject { Id = quote.ClientProjectId, LeadId = Guid.NewGuid(), Name = "Acme" };
        var lead = new Lead
        {
            Id = project.LeadId!.Value,
            Name = "Ana Perez",
            Email = "ana@example.com",
            Company = "Acme",
            QuoteJson = "{\"packageName\":\"Paquete A\",\"basePrice\":10000,\"subtotal\":10000,\"scope\":[\"Diseno\"]}"
        };
        repository.FindFinalQuoteByTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(quote);
        repository.FindProjectAsync(quote.ClientProjectId, Arg.Any<CancellationToken>()).Returns(project);
        repository.FindLeadAsync(project.LeadId!.Value, Arg.Any<CancellationToken>()).Returns(lead);
        repository.GetMilestonesByQuoteAsync(quote.Id, Arg.Any<CancellationToken>()).Returns(new List<PaymentMilestone>());
        repository.GetSignaturesAsync(quote.Id, Arg.Any<CancellationToken>()).Returns(new List<QuoteSignature>());

        var settings = Substitute.For<IAppSettingsService>();
        settings.GetAsync("payments.bankName", Arg.Any<CancellationToken>()).Returns(new AppSettingValue("payments.bankName", "\"BBVA\"", "string", DateTimeOffset.UtcNow, null));
        var handler = new GetPublicContractHandler(repository, settings, Substitute.For<IConfiguration>());
        var result = await handler.Handle(new GetPublicContractQuery("tok"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Contains("Ana Perez", result.Value.Html);
        Assert.Contains("Acme", result.Value.Html);
        Assert.Contains("Diseno", result.Value.Html);
        Assert.Contains("GLX-P-2026-0001", result.Value.Html);
        Assert.Contains("Anexo informativo", result.Value.Html);
        Assert.Contains("Banco: BBVA", result.Value.Html);
        Assert.Contains("+52 56 6507 6883", result.Value.Html);
        Assert.Contains("no forma parte de la huella", result.Value.Html);
    }

    [Fact]
    public async Task GetPublicContract_FailsWhenQuoteNotFound()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        repository.FindFinalQuoteByTokenAsync("missing", Arg.Any<CancellationToken>()).Returns((FinalQuote?)null);

        var handler = new GetPublicContractHandler(repository, Substitute.For<IAppSettingsService>(), Substitute.For<IConfiguration>());
        var result = await handler.Handle(new GetPublicContractQuery("missing"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("final_quote_not_found", result.Error.Code);
    }
}
