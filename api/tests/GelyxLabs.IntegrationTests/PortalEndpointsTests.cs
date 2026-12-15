using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GelyxLabs.IntegrationTests;

[Collection("Database")]
public sealed class PortalEndpointsTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _fixture;

    public PortalEndpointsTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Portal_RequiresAuthentication()
    {
        using var client = _fixture.Factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/portal/me");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task InvitedClient_CanSetPasswordLoginAndSeeOwnProjectsOnly()
    {
        using var admin = await CreateAuthenticatedClientAsync("Admin");
        var email = $"portal.{Guid.NewGuid():N}@example.com";
        var lead = await JsonAsync(await admin.PostAsJsonAsync("/api/v1/leads", new
        {
            name = "Cliente Portal",
            email,
            message = "Proyecto para el portal del cliente",
            privacyAccepted = true
        }));
        var project = await JsonAsync(await admin.PostAsJsonAsync("/api/v1/client-projects", new { leadId = lead.GetProperty("id").GetString() }));
        var projectId = project.GetProperty("id").GetString();

        using var invite = await admin.PostAsync($"/api/v1/portal/invite/{projectId}", null);
        invite.StatusCode.Should().Be(HttpStatusCode.OK);

        var mail = await _fixture.Factory.Services.GetRequiredService<RecordingEmailSender>()
            .WaitForAsync(message => message.Subject.StartsWith("Tu acceso al portal", StringComparison.Ordinal));
        mail.HtmlBody.Should().Contain("/reset-password?email=");

        // The reset token is a protected payload: generate it with Identity instead of scraping the email.
        using var scope = _fixture.Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<GelyxLabs.Domain.Entities.AppUser>>();
        var clientUser = await userManager.FindByEmailAsync(email);
        clientUser.Should().NotBeNull();
        (await userManager.IsInRoleAsync(clientUser!, "Cliente")).Should().BeTrue();
        var token = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(await userManager.GeneratePasswordResetTokenAsync(clientUser!)));

        using var publicClient = _fixture.Factory.CreateClient();
        using var reset = await publicClient.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email,
            token,
            newPassword = "ClientPortal123!"
        });
        reset.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var client = _fixture.Factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "ClientPortal123!" });
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        using var loginDocument = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginDocument.RootElement.GetProperty("accessToken").GetString());

        var me = await JsonAsync(await client.GetAsync("/api/v1/portal/me"));
        me.GetProperty("email").GetString().Should().Be(email);
        me.GetProperty("projects").EnumerateArray()
            .Should().Contain(projectItem => projectItem.GetProperty("id").GetString() == projectId);

        using var internalResponse = await client.GetAsync("/api/v1/client-projects");
        internalResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string role)
    {
        var client = _fixture.Factory.CreateClient();
        var user = await TestUserFactory.CreateAsync(_fixture.Factory, role: role);
        using var loginResponse = await client.PostAsync("/api/v1/auth/login", new StringContent(
            JsonSerializer.Serialize(new { email = user.Email, password = user.Password }),
            Encoding.UTF8,
            "application/json"));
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var login = JsonDocument.Parse(await loginResponse.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
