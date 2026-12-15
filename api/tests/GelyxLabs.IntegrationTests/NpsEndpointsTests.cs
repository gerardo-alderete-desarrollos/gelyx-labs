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
public sealed class NpsEndpointsTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _fixture;

    public NpsEndpointsTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task SendAnswerAndSummarizeNpsSurvey()
    {
        using var admin = await CreateAuthenticatedClientAsync();
        var lead = await JsonAsync(await admin.PostAsJsonAsync("/api/v1/leads", new
        {
            name = "Cliente NPS",
            email = $"nps.{Guid.NewGuid():N}@example.com",
            message = "Proyecto para encuesta NPS de integración",
            privacyAccepted = true
        }));
        var project = await JsonAsync(await admin.PostAsJsonAsync("/api/v1/client-projects", new { leadId = lead.GetProperty("id").GetString() }));
        var projectId = project.GetProperty("id").GetString();

        using var send = await admin.PostAsync($"/api/v1/client-projects/{projectId}/nps", null);
        send.StatusCode.Should().Be(HttpStatusCode.OK);

        var email = await _fixture.Factory.Services.GetRequiredService<RecordingEmailSender>()
            .WaitForAsync(message => message.Subject.StartsWith("¿Nos calificas?", StringComparison.Ordinal));
        var token = Regex.Match(email.HtmlBody, @"/nps/([a-z0-9]+)").Groups[1].Value;
        token.Should().NotBeEmpty();

        using var publicClient = _fixture.Factory.CreateClient();
        using var before = await publicClient.GetAsync($"/api/v1/public/nps/{token}");
        before.StatusCode.Should().Be(HttpStatusCode.OK);
        using var beforeDocument = JsonDocument.Parse(await before.Content.ReadAsStringAsync());
        beforeDocument.RootElement.GetProperty("status").GetString().Should().Be("pending");

        using var invalid = await publicClient.PostAsJsonAsync($"/api/v1/public/nps/{token}", new { score = 11, comment = (string?)null });
        invalid.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        using var answer = await publicClient.PostAsJsonAsync($"/api/v1/public/nps/{token}", new { score = 10, comment = "Excelente servicio" });
        answer.StatusCode.Should().Be(HttpStatusCode.OK);
        using var answerDocument = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
        answerDocument.RootElement.GetProperty("status").GetString().Should().Be("answered");
        answerDocument.RootElement.GetProperty("score").GetInt32().Should().Be(10);

        using var again = await publicClient.PostAsJsonAsync($"/api/v1/public/nps/{token}", new { score = 9, comment = (string?)null });
        again.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var summaryResponse = await admin.GetAsync("/api/v1/client-projects/nps");
        summaryResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var summary = JsonDocument.Parse(await summaryResponse.Content.ReadAsStringAsync());
        summary.RootElement.GetProperty("promoters").GetInt32().Should().BeGreaterThan(0);
        summary.RootElement.GetProperty("surveys").EnumerateArray()
            .Should().Contain(survey => survey.GetProperty("clientProjectId").GetString() == projectId
                && survey.GetProperty("status").GetString() == "answered"
                && survey.GetProperty("score").GetInt32() == 10);
    }

    [Fact]
    public async Task NpsAdminEndpoints_RequirePermission()
    {
        using var client = _fixture.Factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/client-projects/nps");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = _fixture.Factory.CreateClient();
        var user = await TestUserFactory.CreateAsync(_fixture.Factory, role: "Admin");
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
