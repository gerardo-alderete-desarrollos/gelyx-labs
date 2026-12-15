using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Application.Abstractions.Settings;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Application.Features.Notifications;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class FinalQuotesTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Leads:NotifyEmail"] = "gelyxlabs@gmail.com" })
        .Build();

    [Fact]
    public async Task SaveFinalQuote_ComputesTotalsAndHash()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        var project = new ClientProject { Name = "Acme" };
        repository.FindProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        repository.GetFinalQuotesAsync(project.Id, Arg.Any<CancellationToken>()).Returns([]);
        FinalQuote? saved = null;
        await repository.AddFinalQuoteAsync(Arg.Do<FinalQuote>(q => saved = q), Arg.Any<CancellationToken>());

        var handler = new SaveFinalQuoteHandler(repository, Substitute.For<IAuditLogger>());
        var result = await handler.Handle(new SaveFinalQuoteCommand(project.Id,
            [new FinalQuoteItemDto("Landing", 1, 5000), new FinalQuoteItemDto("SEO", 2, 500)],
            16, 3000, "50/30/20"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(saved);
        Assert.Equal(6000m, saved!.Subtotal);
        Assert.Equal(960m, saved.Tax);
        Assert.Equal(6960m, saved.Total);
        Assert.Equal(3000m, saved.DepositAmount);
        Assert.Equal(1, saved.Version);
        Assert.Equal("draft", saved.Status);
        Assert.False(string.IsNullOrWhiteSpace(saved.DocumentHash));
        Assert.Equal(64, saved.DocumentHash!.Length);
    }

    [Fact]
    public async Task SaveFinalQuote_RequiresItems()
    {
        var handler = new SaveFinalQuoteHandler(Substitute.For<IFinalQuotesRepository>(), Substitute.For<IAuditLogger>());
        var result = await handler.Handle(new SaveFinalQuoteCommand(Guid.NewGuid(), [], 16, 0, null), CancellationToken.None);
        Assert.True(result.IsFailure);
        Assert.Equal("final_quote_empty", result.Error.Code);
    }

    [Fact]
    public async Task ClientSign_MovesToSignedByClientAndNotifies()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        var emails = Substitute.For<IEmailQueue>();
        var quote = new FinalQuote { Status = FinalQuoteStatuses.Sent, Token = "tok", Total = 1000, DocumentHash = "hash", OtpExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5) };
        quote.OtpHash = SignatureOtp.Hash(quote.Id, "123456");
        var project = new ClientProject { LeadId = Guid.NewGuid() };
        repository.FindFinalQuoteByTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(quote);
        repository.GetSignaturesAsync(quote.Id, Arg.Any<CancellationToken>()).Returns([]);
        repository.FindProjectAsync(quote.ClientProjectId, Arg.Any<CancellationToken>()).Returns(project);
        repository.FindLeadAsync(project.LeadId!.Value, Arg.Any<CancellationToken>()).Returns(new Lead { Name = "Ana", Email = "ana@example.com" });

        var notifications = Substitute.For<INotificationService>();
        var handler = new SignClientQuoteHandler(repository, emails, Substitute.For<IAuditLogger>(), notifications);
        var result = await handler.Handle(new SignClientQuoteCommand("tok", "Ana Pérez", "XAXX010101000", null, "Directora", "1.2.3.4", "test-agent", "123456"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(FinalQuoteStatuses.SignedByClient, quote.Status);
        await repository.Received(1).AddSignatureAsync(Arg.Is<QuoteSignature>(s => s.SignerType == "client" && s.SignerRfc == "XAXX010101000" && s.Ip == "1.2.3.4"), Arg.Any<CancellationToken>());
        await emails.Received(1).EnqueueAsync(Arg.Is<EmailMessage>(m => m.To == "ana@example.com"), Arg.Any<CancellationToken>());
        await notifications.Received(1).NotifyAsync(
            Arg.Is<NotificationRequest>(request => request.Type == "quote.client-signed" && request.Permission == "client-projects.read"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ClientSign_FailsWhenAlreadySigned()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        var quote = new FinalQuote { Status = FinalQuoteStatuses.SignedByClient, Token = "tok" };
        repository.FindFinalQuoteByTokenAsync("tok", Arg.Any<CancellationToken>()).Returns(quote);
        repository.GetSignaturesAsync(quote.Id, Arg.Any<CancellationToken>()).Returns([new QuoteSignature { SignerType = "client", SignerName = "Ana", DocumentHash = "h" }]);

        var handler = new SignClientQuoteHandler(repository, Substitute.For<IEmailQueue>(), Substitute.For<IAuditLogger>(), Substitute.For<INotificationService>());
        var result = await handler.Handle(new SignClientQuoteCommand("tok", "Ana", "XAXX", null, null, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("final_quote_client_signed", result.Error.Code);
    }

    [Fact]
    public async Task GelyxSign_RequiresClientSignatureFirst()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        var quote = new FinalQuote { Status = FinalQuoteStatuses.Sent };
        repository.FindFinalQuoteAsync(quote.Id, Arg.Any<CancellationToken>()).Returns(quote);
        repository.GetSignaturesAsync(quote.Id, Arg.Any<CancellationToken>()).Returns([]);
        var currentUser = Substitute.For<ICurrentUserService>();
        currentUser.UserName.Returns("admin@gelyx.com");

        var handler = new SignFinalQuoteHandler(repository, currentUser, Substitute.For<IEmailQueue>(), Substitute.For<IAppSettingsService>(), Substitute.For<IAuditLogger>(), Configuration);
        var result = await handler.Handle(new SignFinalQuoteCommand(quote.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("final_quote_client_signature_required", result.Error.Code);
    }

    [Fact]
    public async Task VerifyReceipt_MovesProjectToDevelopment()
    {
        var repository = Substitute.For<IFinalQuotesRepository>();
        var receipt = new PaymentReceipt { Amount = 3000 };
        var project = new ClientProject { Status = "accepted" };
        receipt.ClientProjectId = project.Id;
        repository.FindReceiptAsync(receipt.Id, Arg.Any<CancellationToken>()).Returns(receipt);
        repository.FindProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);

        var handler = new VerifyReceiptHandler(repository, Substitute.For<IAuditLogger>(), Substitute.For<IEmailQueue>());
        var result = await handler.Handle(new VerifyReceiptCommand(receipt.Id, "verified"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("verified", receipt.Status);
        Assert.Equal("in_development", project.Status);
    }
}

public sealed class ReceiptRemindersTests
{
    [Fact]
    public void ShouldRemind_OnlyForSignedQuotesWithoutVerifiedReceipt()
    {
        var now = new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
        var quote = new FinalQuote { Status = FinalQuoteStatuses.SignedBoth, SentAt = now.AddDays(-4) };

        Assert.True(ReceiptReminders.ShouldRemind(quote, false, now));
        Assert.False(ReceiptReminders.ShouldRemind(quote, true, now));

        quote.ReceiptReminderCount = 1;
        quote.LastReceiptReminderAt = now.AddDays(-1);
        Assert.False(ReceiptReminders.ShouldRemind(quote, false, now));
        quote.LastReceiptReminderAt = now.AddDays(-3);
        Assert.True(ReceiptReminders.ShouldRemind(quote, false, now));

        quote.ReceiptReminderCount = 2;
        Assert.False(ReceiptReminders.ShouldRemind(quote, false, now));

        quote.ReceiptReminderCount = 0;
        quote.Status = FinalQuoteStatuses.Sent;
        Assert.False(ReceiptReminders.ShouldRemind(quote, false, now));
    }
}

public sealed class SignatureOtpTests
{
    [Fact]
    public void Otp_ValidatesCodeLifetimeAndAttempts()
    {
        var now = new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
        var quote = new FinalQuote { OtpExpiresAt = now.AddMinutes(5) };
        quote.OtpHash = SignatureOtp.Hash(quote.Id, "123456");

        Assert.True(SignatureOtp.IsValid(quote, "123456", now));
        Assert.False(SignatureOtp.IsValid(quote, "654321", now));
        Assert.False(SignatureOtp.IsValid(quote, null, now));
        Assert.False(SignatureOtp.IsValid(quote, "123456", now.AddMinutes(6)));

        quote.OtpAttempts = SignatureOtp.MaxAttempts;
        Assert.False(SignatureOtp.IsValid(quote, "123456", now));
    }

    [Fact]
    public void Generate_ProducesSixDigits()
    {
        var code = SignatureOtp.Generate();
        Assert.Equal(6, code.Length);
        Assert.True(int.TryParse(code, out _));
    }
}
