using GelyxLabs.Application.Abstractions.Audit;
using GelyxLabs.Application.Abstractions.Email;
using GelyxLabs.Application.Abstractions.Security;
using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Application.Features.Portal;
using GelyxLabs.Domain.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class PortalTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Leads:NotifyEmail"] = "gelyxlabs@gmail.com" })
        .Build();

    private sealed record Setup(
        RegisterPortalReceiptHandler Handler,
        IPortalRepository Portal,
        IFinalQuotesRepository Quotes,
        ClientProject Project,
        FinalQuote Quote);

    private static Setup Create()
    {
        var portal = Substitute.For<IPortalRepository>();
        var quotes = Substitute.For<IFinalQuotesRepository>();
        var currentUser = Substitute.For<ICurrentUserService>();
        var userId = Guid.NewGuid();
        currentUser.UserId.Returns(userId);
        portal.FindUserAsync(userId, Arg.Any<CancellationToken>()).Returns(new PortalUserInfo("ana@example.com", "Ana"));
        var project = new ClientProject();
        portal.GetProjectsForEmailAsync("ana@example.com", Arg.Any<CancellationToken>()).Returns([project]);
        var quote = new FinalQuote { ClientProjectId = project.Id, Status = FinalQuoteStatuses.SignedBoth };
        portal.FindLatestFinalQuoteAsync(project.Id, Arg.Any<CancellationToken>()).Returns(quote);

        var handler = new RegisterPortalReceiptHandler(
            portal, quotes, Substitute.For<IFileStorage>(), Substitute.For<IEmailQueue>(),
            Configuration, Substitute.For<IAuditLogger>(), currentUser);
        return new Setup(handler, portal, quotes, project, quote);
    }

    [Fact]
    public async Task RegisterReceipt_RejectsProjectsFromAnotherClient()
    {
        var setup = Create();

        var result = await setup.Handler.Handle(
            new RegisterPortalReceiptCommand(Guid.NewGuid(), null, 100, null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("client_project_not_found", result.Error.Code);
        await setup.Quotes.DidNotReceive().AddReceiptAsync(Arg.Any<PaymentReceipt>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterReceipt_RequiresASignedQuote()
    {
        var setup = Create();
        setup.Portal.FindLatestFinalQuoteAsync(setup.Project.Id, Arg.Any<CancellationToken>())
            .Returns(new FinalQuote { ClientProjectId = setup.Project.Id, Status = FinalQuoteStatuses.Sent });

        var result = await setup.Handler.Handle(
            new RegisterPortalReceiptCommand(setup.Project.Id, null, 100, null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("final_quote_not_signed", result.Error.Code);
    }

    [Fact]
    public async Task RegisterReceipt_LinksTheMilestoneAndSavesTheReceipt()
    {
        var setup = Create();
        var milestone = new PaymentMilestone { ClientProjectId = setup.Project.Id, Status = "due" };
        setup.Quotes.FindMilestoneAsync(milestone.Id, Arg.Any<CancellationToken>()).Returns(milestone);

        var result = await setup.Handler.Handle(
            new RegisterPortalReceiptCommand(setup.Project.Id, milestone.Id, 1500, "ref-1", null, null, null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("submitted", milestone.Status);
        await setup.Quotes.Received(1).AddReceiptAsync(
            Arg.Is<PaymentReceipt>(receipt => receipt.MilestoneId == milestone.Id && receipt.Amount == 1500 && receipt.Reference == "ref-1"),
            Arg.Any<CancellationToken>());
        await setup.Quotes.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterReceipt_RejectsPaidOrWaivedMilestones()
    {
        var setup = Create();
        var milestone = new PaymentMilestone { ClientProjectId = setup.Project.Id, Status = "paid" };
        setup.Quotes.FindMilestoneAsync(milestone.Id, Arg.Any<CancellationToken>()).Returns(milestone);

        var result = await setup.Handler.Handle(
            new RegisterPortalReceiptCommand(setup.Project.Id, milestone.Id, 1500, null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("invalid_status", result.Error.Code);
    }

    [Fact]
    public async Task RegisterReceipt_RejectsMilestonesFromAnotherQuote()
    {
        var setup = Create();
        var milestone = new PaymentMilestone { ClientProjectId = setup.Project.Id, FinalQuoteId = Guid.NewGuid(), Status = "due" };
        setup.Quotes.FindMilestoneAsync(milestone.Id, Arg.Any<CancellationToken>()).Returns(milestone);

        var result = await setup.Handler.Handle(
            new RegisterPortalReceiptCommand(setup.Project.Id, milestone.Id, 1500, null, null, null, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("payment_milestone_not_found", result.Error.Code);
    }
}
