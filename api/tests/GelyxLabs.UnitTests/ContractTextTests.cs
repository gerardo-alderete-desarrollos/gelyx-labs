using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Domain.Entities;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class ContractTextTests
{
    private static FinalQuote CreateQuote(DateTimeOffset? deliveryAt = null) => new()
    {
        Id = Guid.NewGuid(),
        ClientProjectId = Guid.NewGuid(),
        Folio = "GLX-P-2026-0001",
        Version = 1,
        Status = FinalQuoteStatuses.Sent,
        Subtotal = 10000m,
        Tax = 1600m,
        Total = 11600m,
        DepositAmount = 5800m,
        Conditions = "Condiciones particulares",
        ItemsJson = "[{\"concept\":\"Diseno\",\"quantity\":1,\"unitPrice\":10000}]",
        EstimatedDeliveryAt = deliveryAt ?? DateTimeOffset.UtcNow.AddDays(30)
    };

    private static ContractData CreateData(FinalQuote quote, LeadQuoteDto? leadQuote, bool withSupport)
    {
        var milestones = new List<PaymentMilestone>
        {
            new() { Concept = "Anticipo al iniciar", Percentage = 50, Amount = 5800m, TriggerType = "status", TriggerStatus = "intake", Status = "paid", SortOrder = 1 }
        };
        return new ContractData(
            Quote: quote,
            Milestones: milestones,
            LeadQuote: leadQuote,
            ClientName: "Ana Perez",
            ClientRfc: "XAXX010101000",
            ClientCompany: "Acme",
            ClientEmail: "ana@acme.example",
            SupportPlanName: withSupport ? "Soporte Pro" : null,
            AnnualSupport: false,
            CompanyRfc: null,
            ContactEmail: ContractText.CompanyEmail,
            GeneratedAt: DateTimeOffset.UtcNow);
    }

    [Fact]
    public void Build_IncludesScopeExtrasDeliveryAndMilestones()
    {
        var quote = CreateQuote();
        var leadQuote = new LeadQuoteDto(
            null,
            "Paquete A",
            10000m,
            [new QuoteItemDto("extra-1", "Integracion de agentes de IA", 4900m)],
            ["Diseno", "Desarrollo de frontend"],
            null,
            null,
            false,
            10000m);
        var html = ContractText.Build(CreateData(quote, leadQuote, withSupport: false));

        Assert.Contains("Ana Perez", html);
        Assert.Contains("CLIENTE:", html);
        Assert.Contains("Acme", html);
        Assert.Contains("Diseno", html);
        Assert.Contains("Desarrollo de frontend", html);
        Assert.Contains("Integracion de agentes de IA", html);
        Assert.Contains("Anticipo al iniciar", html);
        Assert.Contains("Condiciones particulares", html);
        Assert.Contains("No se incluye plan de soporte", html);
        Assert.Contains("noventa (90) días naturales", html);
    }

    [Fact]
    public void Build_IncludesSupportPlanWhenProvided()
    {
        var quote = CreateQuote();
        var leadQuote = new LeadQuoteDto(
            null,
            "Paquete A",
            10000m,
            null,
            ["Diseño"],
            null,
            "Soporte Pro",
            true,
            10000m);
        var html = ContractText.Build(CreateData(quote, leadQuote, withSupport: true));

        Assert.Contains("plan de soporte «Soporte Pro»", html);
        Assert.DoesNotContain("90 días naturales", html);
    }

    [Fact]
    public void Build_IncludesInformationalAnnexWithoutAffectingDocumentHash()
    {
        var quote = CreateQuote();
        var data = CreateData(quote, null, false) with
        {
            BankLines = ["Banco: BBVA", "CLABE: 012345678901234567"],
            PrivacyUrl = "https://gelyxs-labs.vercel.app/privacidad",
            ContactWhatsapp = "+52 56 6507 6883"
        };
        var hashBefore = FinalQuoteText.DocumentHash(quote);
        var html = ContractText.Build(data);

        Assert.Contains("Anexo informativo", html);
        Assert.Contains("Banco: BBVA", html);
        Assert.Contains("CLABE: 012345678901234567", html);
        Assert.Contains("https://gelyxs-labs.vercel.app/privacidad", html);
        Assert.Contains("no forma parte de la huella", html);
        Assert.Equal(hashBefore, FinalQuoteText.DocumentHash(quote));
    }

    [Fact]
    public void DocumentHash_CoversEstimatedDeliveryDate()
    {
        var quote = CreateQuote();
        var hash = FinalQuoteText.DocumentHash(quote);
        var changed = FinalQuoteText.DocumentHash(CreateQuote(quote.EstimatedDeliveryAt!.Value.AddDays(1)));

        Assert.NotEqual(hash, changed);
    }
}
