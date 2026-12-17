using GelyxLabs.Application.Features.ClientProjects;
using GelyxLabs.Application.Features.Portal;
using GelyxLabs.Domain.Entities;
using NSubstitute;
using Xunit;

namespace GelyxLabs.UnitTests;

public sealed class PortalAccessTests
{
    private static (IPortalRepository Portal, IClientProjectsRepository Projects, ClientProject Project, Lead Lead) Setup()
    {
        var portal = Substitute.For<IPortalRepository>();
        var projects = Substitute.For<IClientProjectsRepository>();
        var lead = new Lead { Name = "Ana", Email = "ana@example.com" };
        var project = new ClientProject { LeadId = lead.Id };
        projects.FindProjectAsync(project.Id, Arg.Any<CancellationToken>()).Returns(project);
        projects.FindLeadAsync(lead.Id, Arg.Any<CancellationToken>()).Returns(lead);
        return (portal, projects, project, lead);
    }

    [Fact]
    public async Task ReturnsAccountAndRoleFlagsWhenTheyExist()
    {
        var (portal, projects, project, lead) = Setup();
        portal.FindAccountByEmailAsync(lead.Email, Arg.Any<CancellationToken>())
            .Returns(new PortalAccountInfo(lead.Email, true));

        var result = await new GetPortalAccessHandler(portal, projects).Handle(new GetPortalAccessQuery(project.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(lead.Email, result.Value!.Email);
        Assert.True(result.Value.AccountExists);
        Assert.True(result.Value.HasPortalRole);
    }

    [Fact]
    public async Task ReturnsNoAccountWhenTheUserDoesNotExist()
    {
        var (portal, projects, project, lead) = Setup();
        portal.FindAccountByEmailAsync(lead.Email, Arg.Any<CancellationToken>()).Returns((PortalAccountInfo?)null);

        var result = await new GetPortalAccessHandler(portal, projects).Handle(new GetPortalAccessQuery(project.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.AccountExists);
        Assert.False(result.Value.HasPortalRole);
    }

    [Fact]
    public async Task ReturnsEmptyWhenTheLeadHasNoEmail()
    {
        var (portal, projects, project, lead) = Setup();
        lead.Email = "";

        var result = await new GetPortalAccessHandler(portal, projects).Handle(new GetPortalAccessQuery(project.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value!.Email);
        Assert.False(result.Value.AccountExists);
        await portal.DidNotReceive().FindAccountByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FailsWhenTheProjectDoesNotExist()
    {
        var portal = Substitute.For<IPortalRepository>();
        var projects = Substitute.For<IClientProjectsRepository>();

        var result = await new GetPortalAccessHandler(portal, projects).Handle(new GetPortalAccessQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("client_project_not_found", result.Error.Code);
    }
}
