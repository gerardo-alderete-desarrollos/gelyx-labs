using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Features.Leads;
using GelyxLabs.Application.Features.Meetings;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class LeadsBusinessRulesTests
{
    private static readonly LeadQuoteDto SampleQuote = new(
        "landing", "Landing Express", 2990,
        [new QuoteItemDto("seo", "SEO inicial + analítica", 1200)],
        ["Hasta 5 bloques", "Diseño responsive"],
        "esencial", "Esencial", false,
        4190,
        "MXN",
        DateTimeOffset.UtcNow);

    [Fact]
    public void Build_IncludesSelectionPricesAndScope()
    {
        var template = QuoteTemplateBuilder.Build("Ana", "landing", SampleQuote);

        Assert.Equal("Cotización GELYX Labs - Landing Express", template.Subject);
        Assert.Contains("Hola Ana", template.BodyText);
        Assert.Contains("Landing Express ($2,990 MXN)", template.BodyText);
        Assert.Contains("SEO inicial + analítica ($1,200 MXN)", template.BodyText);
        Assert.Contains("PRECIO ESTIMADO: $4,190 MXN + IVA", template.BodyText);
        Assert.Contains("COTIZACIÓN PRELIMINAR", template.BodyText);
        Assert.Contains("En la reunión que agendes revisamos tu proyecto a detalle", template.BodyText);
        Assert.Contains("Hasta 5 bloques", template.BodyText);
        Assert.Contains("Plan de mantenimiento mensual: Esencial", template.BodyText);
        Assert.DoesNotContain("[Incluye aquí", template.BodyText);
        Assert.Contains("PRÓXIMOS PASOS", template.BodyText);
        Assert.Contains("Aviso de privacidad", template.BodyText);
        Assert.Contains("+52 56 6507 6883", template.BodyText);
    }

    [Fact]
    public void Build_UsesAnnualWordingWhenAnnualSupportSelected()
    {
        var quote = SampleQuote with { AnnualSupport = true };
        var template = QuoteTemplateBuilder.Build("Ana", "landing", quote);
        Assert.Contains("Plan de soporte anual: Esencial", template.BodyText);
    }

    [Fact]
    public void ParseQuote_ReturnsNullForInvalidJson()
    {
        Assert.Null(QuoteTemplateBuilder.ParseQuote(null));
        Assert.Null(QuoteTemplateBuilder.ParseQuote(""));
        Assert.Null(QuoteTemplateBuilder.ParseQuote("not-json"));
    }

    [Fact]
    public void ParseQuote_RoundTripsSerializedQuote()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(SampleQuote, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        var parsed = QuoteTemplateBuilder.ParseQuote(json);
        Assert.NotNull(parsed);
        Assert.Equal(SampleQuote.Subtotal, parsed!.Subtotal);
        Assert.Equal("Landing Express", parsed.PackageName);
    }

    [Fact]
    public void ToHtml_EscapesAndKeepsParagraphs()
    {
        var html = QuoteTemplateBuilder.ToHtml("Hola <Ana>,\n\nLinea 1\nLinea 2");
        Assert.Equal("<p>Hola &lt;Ana&gt;,</p><p>Linea 1<br/>Linea 2</p>", html);
    }

    [Fact]
    public void ToHtml_KeepsExistingHtml()
    {
        Assert.Equal("<p>Ya es HTML</p>", QuoteTemplateBuilder.ToHtml("<p>Ya es HTML</p>"));
    }

    [Fact]
    public async Task Respond_WhenAlreadyResponded_ReturnsConflictError()
    {
        var repository = Substitute.For<ILeadsRepository>();
        var emailSender = Substitute.For<IEmailSender>();
        var audit = Substitute.For<IAuditLogger>();
        var lead = new Lead { Name = "Ana", Email = "ana@example.com", RespondedAt = DateTimeOffset.UtcNow };
        repository.FindByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);

        var handler = new RespondLeadHandler(repository, emailSender, audit, Substitute.For<GelyxLabs.Application.Abstractions.Messaging.IWhatsAppSender>());
        var result = await handler.Handle(new RespondLeadCommand(lead.Id, "email", "Asunto", "Cuerpo"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("lead_already_responded", result.Error.Code);
        await emailSender.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
        await repository.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Respond_SendsHtmlEmailAndStoresTheResponse()
    {
        var repository = Substitute.For<ILeadsRepository>();
        var emailSender = Substitute.For<IEmailSender>();
        var audit = Substitute.For<IAuditLogger>();
        var lead = new Lead { Name = "Ana", Email = "ana@example.com" };
        repository.FindByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        repository.GetLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(BuildDto(lead));

        var handler = new RespondLeadHandler(repository, emailSender, audit, Substitute.For<GelyxLabs.Application.Abstractions.Messaging.IWhatsAppSender>());
        var result = await handler.Handle(new RespondLeadCommand(lead.Id, "email", "Asunto", "Hola\n\nCuerpo"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("responded", lead.Status);
        Assert.NotNull(lead.RespondedAt);
        Assert.Equal("Asunto", lead.ResponseSubject);
        Assert.Equal("Hola\n\nCuerpo", lead.ResponseBody);
        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(m => m.To == "ana@example.com" && m.Subject == "Asunto" && m.HtmlBody.Contains("<p>Hola</p><p>Cuerpo</p>")),
            Arg.Any<CancellationToken>());
        await repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Build_IncludesBookingLinkWhenProvided()
    {
        var template = QuoteTemplateBuilder.Build("Ana", "landing", SampleQuote, "https://gelyxs-labs.vercel.app/agendar/tok123");
        Assert.Contains("AGENDA TU VIDEOLLAMADA", template.BodyText);
        Assert.Contains("https://gelyxs-labs.vercel.app/agendar/tok123", template.BodyText);
    }

    [Fact]
    public async Task QuoteTemplate_CreatesBookingInvitationWhenMissing()
    {
        var leads = Substitute.For<ILeadsRepository>();
        var meetings = Substitute.For<IMeetingsRepository>();
        var lead = new Lead { Name = "Ana", Email = "ana@example.com", QuoteJson = """{"packageName":"Landing Express","subtotal":2990}""" };
        leads.FindByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        meetings.FindOpenInvitationAsync(lead.Id, "discovery", Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns((MeetingInvitation?)null);
        meetings.FindMeetingTypeAsync("discovery", Arg.Any<CancellationToken>()).Returns(new MeetingType { Key = "discovery", Name = "Videollamada inicial" });
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Web:PublicBaseUrl"] = "https://gelyxs-labs.vercel.app" })
            .Build();

        var handler = new GetQuoteTemplateHandler(leads, meetings, Substitute.For<GelyxLabs.Application.Abstractions.Settings.IAppSettingsService>(), configuration);
        var result = await handler.Handle(new GetQuoteTemplateQuery(lead.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("https://gelyxs-labs.vercel.app/agendar/", result.Value!.BodyText);
        await meetings.Received(1).AddInvitationAsync(Arg.Any<MeetingInvitation>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QuoteTemplate_ReusesOpenInvitation()
    {
        var leads = Substitute.For<ILeadsRepository>();
        var meetings = Substitute.For<IMeetingsRepository>();
        var lead = new Lead { Name = "Ana", Email = "ana@example.com", QuoteJson = """{"packageName":"Landing Express","subtotal":2990}""" };
        leads.FindByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        meetings.FindOpenInvitationAsync(lead.Id, "discovery", Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new MeetingInvitation { LeadId = lead.Id, MeetingTypeKey = "discovery", Token = "tok-existente" });
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Web:PublicBaseUrl"] = "https://gelyxs-labs.vercel.app" })
            .Build();

        var handler = new GetQuoteTemplateHandler(leads, meetings, Substitute.For<GelyxLabs.Application.Abstractions.Settings.IAppSettingsService>(), configuration);
        var result = await handler.Handle(new GetQuoteTemplateQuery(lead.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("/agendar/tok-existente", result.Value!.BodyText);
        await meetings.DidNotReceiveWithAnyArgs().AddInvitationAsync(default!, default);
    }

    [Fact]
    public void BuildGeneral_IncludesBookingUrlAndNoPlaceholder()
    {
        var template = QuoteTemplateBuilder.BuildGeneral("Gerardo", "landing", "https://gelyxs-labs.vercel.app/agendar/tok123");

        Assert.Contains("Hola Gerardo", template.BodyText);
        Assert.Contains("https://gelyxs-labs.vercel.app/agendar/tok123", template.BodyText);
        Assert.DoesNotContain("[Incluye aquí", template.BodyText);
        Assert.Equal("https://gelyxs-labs.vercel.app/agendar/tok123", template.BookingUrl);
    }

    [Fact]
    public void BuildBookingMessage_IncludesBookingUrl()
    {
        var template = QuoteTemplateBuilder.BuildBookingMessage("Gerardo", "landing", "https://gelyxs-labs.vercel.app/agendar/tok123");

        Assert.Contains("AGENDA", template.Subject.ToUpperInvariant());
        Assert.Contains("https://gelyxs-labs.vercel.app/agendar/tok123", template.BodyText);
        Assert.DoesNotContain("[Incluye aquí", template.BodyText);
    }

    [Fact]
    public async Task ResponseTemplate_WithoutQuote_CreatesBookingInvitation()
    {
        var leads = Substitute.For<ILeadsRepository>();
        var meetings = Substitute.For<IMeetingsRepository>();
        var lead = new Lead { Name = "Gerardo", Email = "gerardo@example.com", Phone = "5562300984" };
        leads.FindByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        meetings.FindMeetingTypeAsync("discovery", Arg.Any<CancellationToken>()).Returns(new MeetingType { Key = "discovery", Name = "Videollamada inicial" });
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Web:PublicBaseUrl"] = "https://gelyxs-labs.vercel.app" })
            .Build();

        var handler = new GetLeadResponseTemplateHandler(leads, meetings,
            Substitute.For<GelyxLabs.Application.Abstractions.Settings.IAppSettingsService>(), configuration);
        var result = await handler.Handle(new GetLeadResponseTemplateQuery(lead.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Contains("https://gelyxs-labs.vercel.app/agendar/", result.Value!.BodyText);
        Assert.NotNull(result.Value.BookingUrl);
        Assert.DoesNotContain("[Incluye aquí", result.Value.BodyText);
        await meetings.Received(1).AddInvitationAsync(Arg.Any<MeetingInvitation>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendBookingLink_SendsEmailAndWhatsAppAndRecordsActivity()
    {
        var leads = Substitute.For<ILeadsRepository>();
        var meetings = Substitute.For<IMeetingsRepository>();
        var emailSender = Substitute.For<IEmailSender>();
        var whatsAppSender = Substitute.For<GelyxLabs.Application.Abstractions.Messaging.IWhatsAppSender>();
        whatsAppSender.IsConfigured.Returns(true);
        var audit = Substitute.For<IAuditLogger>();
        var lead = new Lead { Name = "Gerardo", Email = "gerardo@example.com", Phone = "5562300984" };
        leads.FindByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        meetings.FindOpenInvitationAsync(lead.Id, "discovery", Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new MeetingInvitation { LeadId = lead.Id, MeetingTypeKey = "discovery", Token = "tok-existente" });
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Web:PublicBaseUrl"] = "https://gelyxs-labs.vercel.app" })
            .Build();

        var handler = new SendLeadBookingLinkHandler(leads, meetings, emailSender, whatsAppSender, audit, configuration);
        var result = await handler.Handle(new SendLeadBookingLinkCommand(lead.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("https://gelyxs-labs.vercel.app/agendar/tok-existente", result.Value!.BookingUrl);
        Assert.True(result.Value.EmailSent);
        Assert.True(result.Value.WhatsAppSent);
        Assert.Contains(result.Value.BookingUrl, result.Value.BodyText);
        await emailSender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(m => m.To == "gerardo@example.com" && m.HtmlBody.Contains("/agendar/tok-existente")),
            Arg.Any<CancellationToken>());
        await whatsAppSender.Received(1).SendTextAsync("5562300984",
            Arg.Is<string>(s => s.Contains("/agendar/tok-existente")), Arg.Any<CancellationToken>());
        await leads.Received(1).AddActivityAsync(
            Arg.Is<LeadActivity>(a => a.Type == "booking_link_sent" && a.Description.Contains("/agendar/tok-existente")),
            Arg.Any<CancellationToken>());
        await audit.Received(1).LogAsync("lead.booking_link_sent", "lead", lead.Id.ToString(), Arg.Any<Dictionary<string, object?>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendBookingLink_WhenWhatsAppNotConfigured_ProvidesFallbackUrl()
    {
        var leads = Substitute.For<ILeadsRepository>();
        var meetings = Substitute.For<IMeetingsRepository>();
        var emailSender = Substitute.For<IEmailSender>();
        var whatsAppSender = Substitute.For<GelyxLabs.Application.Abstractions.Messaging.IWhatsAppSender>();
        whatsAppSender.IsConfigured.Returns(false);
        var lead = new Lead { Name = "Gerardo", Email = "gerardo@example.com", Phone = "5562300984" };
        leads.FindByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        meetings.FindOpenInvitationAsync(lead.Id, "discovery", Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new MeetingInvitation { LeadId = lead.Id, MeetingTypeKey = "discovery", Token = "tok-existente" });
        var configuration = new ConfigurationBuilder().Build();

        var handler = new SendLeadBookingLinkHandler(leads, meetings, emailSender, whatsAppSender,
            Substitute.For<IAuditLogger>(), configuration);
        var result = await handler.Handle(new SendLeadBookingLinkCommand(lead.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.EmailSent);
        Assert.False(result.Value.WhatsAppSent);
        Assert.StartsWith("https://wa.me/525562300984?text=", result.Value.WhatsAppFallbackUrl);
        await whatsAppSender.DidNotReceiveWithAnyArgs().SendTextAsync(default!, default!, default);
    }

    [Fact]
    public async Task Respond_BothChannels_SendsEmailAndWhatsApp()
    {
        var repository = Substitute.For<ILeadsRepository>();
        var emailSender = Substitute.For<IEmailSender>();
        var whatsAppSender = Substitute.For<GelyxLabs.Application.Abstractions.Messaging.IWhatsAppSender>();
        whatsAppSender.IsConfigured.Returns(true);
        var lead = new Lead { Name = "Ana", Email = "ana@example.com", Phone = "5562300984" };
        repository.FindByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        repository.GetLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(BuildDto(lead));

        var handler = new RespondLeadHandler(repository, emailSender, Substitute.For<IAuditLogger>(), whatsAppSender);
        var result = await handler.Handle(new RespondLeadCommand(lead.Id, "both", "Asunto", "Cuerpo"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.WhatsAppSentByApi);
        Assert.Equal("both", lead.ResponseChannel);
        await emailSender.Received(1).SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
        await whatsAppSender.Received(1).SendTextAsync("5562300984", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Respond_BothChannels_WhenWhatsAppApiConfiguredButFails_KeepsFallbackUrl()
    {
        var leads = Substitute.For<ILeadsRepository>();
        var emailSender = Substitute.For<IEmailSender>();
        var whatsAppSender = Substitute.For<GelyxLabs.Application.Abstractions.Messaging.IWhatsAppSender>();
        whatsAppSender.IsConfigured.Returns(true);
        whatsAppSender.SendTextAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string?>(new InvalidOperationException("boom")));
        var audit = Substitute.For<IAuditLogger>();
        var lead = new Lead { Name = "Ana", Email = "ana@example.com", Phone = "5562300984" };
        leads.FindByIdAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        leads.GetLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(BuildDto(lead));

        var handler = new RespondLeadHandler(leads, emailSender, audit, whatsAppSender);
        var result = await handler.Handle(new RespondLeadCommand(lead.Id, "both", "Asunto", "Cuerpo"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.WhatsAppSentByApi);
        Assert.NotNull(result.Value.WhatsAppFallbackUrl);
        Assert.StartsWith("https://wa.me/525562300984", result.Value.WhatsAppFallbackUrl);
    }

    private static LeadDto BuildDto(Lead lead) => new(
        lead.Id, lead.Name, lead.Email, lead.Phone, lead.Company, lead.Service, lead.Budget, lead.Message,
        lead.Status, lead.Notes, lead.CreatedAt, lead.ContactedAt, lead.RespondedAt, lead.ResponseChannel,
        lead.ProjectType, lead.Timeline, lead.PreferredContact, lead.MeetingRequested, lead.MeetingAt, lead.MeetingStatus, lead.Source,
        lead.QuoteJson, lead.QuoteTotal, lead.ResponseSubject, lead.ResponseBody);
}
