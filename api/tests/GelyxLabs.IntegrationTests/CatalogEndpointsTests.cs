using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace GelyxLabs.IntegrationTests;

[Collection("Database")]
public sealed class CatalogEndpointsTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _fixture;

    public CatalogEndpointsTests(DatabaseFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task PublicCatalog_ReturnsActiveSeedItemsGroupedByKind()
    {
        using var client = _fixture.Factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/catalog/public");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        var landing = root.GetProperty("packages").EnumerateArray()
            .Single(item => item.GetProperty("id").GetString() == "landing");
        landing.GetProperty("name").GetString().Should().Be("Landing Express");
        landing.GetProperty("price").GetDecimal().Should().Be(2990);

        root.GetProperty("extras").EnumerateArray()
            .Should().Contain(item => item.GetProperty("id").GetString() == "seo");
        root.GetProperty("supportPlans").EnumerateArray()
            .Should().Contain(item => item.GetProperty("id").GetString() == "premium");
    }

    [Fact]
    public async Task Soporte_IsForbiddenFromCatalog()
    {
        using var client = await CreateAuthenticatedClientAsync("Soporte");
        using var response = await client.GetAsync("/api/v1/catalog");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Admin_CanInsertUpdateAndRemoveCatalogItems()
    {
        using var admin = await CreateAuthenticatedClientAsync("Admin");
        var original = await GetCatalogAsync(admin);

        try
        {
            var added = AsInputs(original)
                .Append(new
                {
                    kind = "extra",
                    key = "test-promo",
                    name = "Promo de prueba",
                    price = 123m,
                    isActive = false,
                    sortOrder = 999
                })
                .ToArray();

            (await PutCatalogAsync(admin, added)).StatusCode.Should().Be(HttpStatusCode.OK);

            var afterInsert = await GetCatalogAsync(admin);
            var inserted = afterInsert.Single(item => item.GetProperty("key").GetString() == "test-promo");
            inserted.GetProperty("name").GetString().Should().Be("Promo de prueba");
            inserted.GetProperty("price").GetDecimal().Should().Be(123);

            using (var publicClient = _fixture.Factory.CreateClient())
            using (var publicResponse = await publicClient.GetAsync("/api/v1/catalog/public"))
            {
                using var publicDocument = JsonDocument.Parse(await publicResponse.Content.ReadAsStringAsync());
                publicDocument.RootElement.GetProperty("extras").EnumerateArray()
                    .Should().NotContain(item => item.GetProperty("id").GetString() == "test-promo");
            }

            var edited = afterInsert
                .Select(item => item.GetProperty("key").GetString() == "test-promo"
                    ? new
                    {
                        kind = "extra",
                        key = "test-promo",
                        name = "Promo editada",
                        price = 456m,
                        isActive = false,
                        sortOrder = 999
                    }
                    : (object)new
                    {
                        kind = item.GetProperty("kind").GetString(),
                        key = item.GetProperty("key").GetString(),
                        name = item.GetProperty("name").GetString(),
                        price = item.GetProperty("price").GetDecimal(),
                        isActive = item.GetProperty("isActive").GetBoolean(),
                        sortOrder = item.GetProperty("sortOrder").GetInt32()
                    })
                .ToArray();

            (await PutCatalogAsync(admin, edited)).StatusCode.Should().Be(HttpStatusCode.OK);

            var afterEdit = await GetCatalogAsync(admin);
            var updated = afterEdit.Single(item => item.GetProperty("key").GetString() == "test-promo");
            updated.GetProperty("name").GetString().Should().Be("Promo editada");
            updated.GetProperty("price").GetDecimal().Should().Be(456);
        }
        finally
        {
            (await PutCatalogAsync(admin, AsInputs(original))).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var restored = await GetCatalogAsync(admin);
        restored.Should().NotContain(item => item.GetProperty("key").GetString() == "test-promo");
        restored.Length.Should().Be(original.Length);
    }

    [Fact]
    public async Task UpdatingCatalog_WithDuplicatedKindAndKey_Returns422()
    {
        using var admin = await CreateAuthenticatedClientAsync("Admin");
        var original = AsInputs(await GetCatalogAsync(admin));
        var duplicated = original.Concat(original.Take(1)).ToArray();

        using var response = await PutCatalogAsync(admin, duplicated);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("code").GetString().Should().Be("catalog_key_duplicated");
    }

    [Fact]
    public async Task UpdatingCatalog_WithoutActivePackage_Returns422()
    {
        using var admin = await CreateAuthenticatedClientAsync("Admin");
        var withoutActivePackages = (await GetCatalogAsync(admin))
            .Where(item => item.GetProperty("kind").GetString() == "package")
            .Select(item => new
            {
                kind = "package",
                key = item.GetProperty("key").GetString(),
                name = item.GetProperty("name").GetString(),
                price = item.GetProperty("price").GetDecimal(),
                isActive = false,
                sortOrder = item.GetProperty("sortOrder").GetInt32()
            })
            .ToArray();

        using var response = await PutCatalogAsync(admin, withoutActivePackages);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("code").GetString().Should().Be("catalog_package_required");
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string role)
    {
        var client = _fixture.Factory.CreateClient();
        var user = await TestUserFactory.CreateAsync(_fixture.Factory, role: role);
        using var loginResponse = await client.PostAsync("/api/v1/auth/login", JsonContent(new { email = user.Email, password = user.Password }));
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var login = JsonDocument.Parse(await loginResponse.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.RootElement.GetProperty("accessToken").GetString());
        return client;
    }

    private static async Task<JsonElement[]> GetCatalogAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/catalog");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.EnumerateArray().Select(element => element.Clone()).ToArray();
    }

    private static object[] AsInputs(IEnumerable<JsonElement> items) =>
        items.Select<JsonElement, object>(item => new
        {
            kind = item.GetProperty("kind").GetString(),
            key = item.GetProperty("key").GetString(),
            name = item.GetProperty("name").GetString(),
            price = item.GetProperty("price").GetDecimal(),
            isActive = item.GetProperty("isActive").GetBoolean(),
            sortOrder = item.GetProperty("sortOrder").GetInt32()
        }).ToArray();

    private static Task<HttpResponseMessage> PutCatalogAsync(HttpClient client, object[] items) =>
        client.PutAsync("/api/v1/catalog", JsonContent(new { items }));

    private static StringContent JsonContent<T>(T value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");
}
