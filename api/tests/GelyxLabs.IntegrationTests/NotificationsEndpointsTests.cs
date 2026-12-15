using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace GelyxLabs.IntegrationTests;

[Collection("Database")]
public sealed class NotificationsEndpointsTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _fixture;

    public NotificationsEndpointsTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Notifications_RequireAuthentication()
    {
        using var client = _fixture.Factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/notifications");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreatingALead_NotifiesStaffAndReadAllMarksItRead()
    {
        using var admin = await CreateAuthenticatedClientAsync("Admin");
        var leadName = $"Aviso {Guid.NewGuid():N}";
        await CreateLeadAsync(leadName);

        var notifications = await GetNotificationsAsync(admin);
        var created = notifications.First(item =>
            item.GetProperty("type").GetString() == "lead.created" &&
            item.GetProperty("data").GetProperty("name").GetString() == leadName);
        created.GetProperty("isRead").GetBoolean().Should().BeFalse();
        created.GetProperty("link").GetString().Should().Be("/dashboard/leads");

        using var readAll = await admin.PostAsync("/api/v1/notifications/read-all", null);
        readAll.StatusCode.Should().Be(HttpStatusCode.OK);
        using var readAllDocument = JsonDocument.Parse(await readAll.Content.ReadAsStringAsync());
        readAllDocument.RootElement.GetProperty("marked").GetInt32().Should().BeGreaterThan(0);

        var afterRead = await GetNotificationsAsync(admin);
        afterRead.Should().OnlyContain(item => item.GetProperty("isRead").GetBoolean());
    }

    [Fact]
    public async Task MarkRead_OfAnUnknownNotification_Returns404()
    {
        using var admin = await CreateAuthenticatedClientAsync("Admin");
        using var response = await admin.PostAsync($"/api/v1/notifications/{Guid.NewGuid()}/read", null);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Stream_PushesNewNotificationsInRealTime()
    {
        using var admin = await CreateAuthenticatedClientAsync("Admin");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/notifications/stream");
        using var response = await admin.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/event-stream");

        await using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);
        (await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10))).Should().Be(": connected");

        var leadName = $"SSE {Guid.NewGuid():N}";
        await CreateLeadAsync(leadName);

        string? dataLine = null;
        for (var attempt = 0; attempt < 5 && dataLine is null; attempt++)
        {
            var line = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10));
            if (line?.StartsWith("data: ", StringComparison.Ordinal) == true) dataLine = line;
        }

        dataLine.Should().NotBeNull();
        using var document = JsonDocument.Parse(dataLine!["data: ".Length..]);
        document.RootElement.GetProperty("type").GetString().Should().Be("lead.created");
        document.RootElement.GetProperty("data").GetProperty("name").GetString().Should().Be(leadName);
    }

    private async Task CreateLeadAsync(string name)
    {
        using var client = _fixture.Factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/leads", new
        {
            name,
            email = $"{Guid.NewGuid():N}@example.com",
            message = "Prueba de notificaciones internas en tiempo real",
            privacyAccepted = true
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    private static async Task<JsonElement[]> GetNotificationsAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/notifications");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.EnumerateArray().Select(item => item.Clone()).ToArray();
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
}
