using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GelyxLabs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GelyxLabs.IntegrationTests;

[Collection("Database")]
public class BusinessFlowsIntegrationTests
{
    private readonly DatabaseFixture _fixture;

    public BusinessFlowsIntegrationTests(DatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<HttpClient> AdminClientAsync()
    {
        var client = _fixture.Factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "admin@test.com", password = "TestAdmin123!" });
        login.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = doc.RootElement.GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<JsonElement> CreateLeadAsync(HttpClient client, string name, string email, object? quote = null, string projectType = "web")
    {
        var response = await client.PostAsJsonAsync("/api/v1/leads", new
        {
            name,
            email,
            message = "Solicitud de prueba de integración",
            projectType,
            privacyAccepted = true,
            quote
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await JsonAsync(response);
    }

    [Fact]
    public async Task QuoteRequest_StoresServerSidePricesAndPagedListing()
    {
        var client = _fixture.Factory.CreateClient();
        var lead = await CreateLeadAsync(client, "Integración Precios", "integracion.precios@example.com", new
        {
            packageId = "landing",
            basePrice = 1,
            extras = new object[]
            {
                new { id = "seo", label = "hackeado", price = 1 },
                new { id = "inventado", label = "extra falso", price = 99999 }
            },
            subtotal = 2
        }, "landing");

        // Prices are recomputed from the server catalog: 2,990 + 1,200 (SEO), fake extra dropped.
        Assert.Equal(4190m, lead.GetProperty("quoteTotal").GetDecimal());

        var admin = await AdminClientAsync();
        var page = await JsonAsync(await admin.GetAsync("/api/v1/leads?page=1&pageSize=2&search=integracion.precios"));
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Equal(1, page.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task QuoteTemplate_IncludesPreliminaryNoticeAndBookingLink()
    {
        var admin = await AdminClientAsync();
        var lead = await CreateLeadAsync(admin, "Plantilla Integración", "plantilla.integracion@example.com", new { packageId = "web", extras = Array.Empty<object>() });

        var response = await admin.GetAsync($"/api/v1/leads/{lead.GetProperty("id").GetString()}/quote-template");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bodyText = (await JsonAsync(response)).GetProperty("bodyText").GetString();
        Assert.Contains("COTIZACIÓN PRELIMINAR", bodyText);
        Assert.Contains("/agendar/", bodyText);
    }

    [Fact]
    public async Task Meeting_BookingTwiceWithTheSameInvitationIsRejected()
    {
        var admin = await AdminClientAsync();
        var lead = await CreateLeadAsync(admin, "Agenda Integración", "agenda.integracion@example.com");
        var invitation = await JsonAsync(await admin.PostAsJsonAsync("/api/v1/meetings/invitations", new { leadId = lead.GetProperty("id").GetString(), meetingTypeKey = "discovery" }));
        var token = invitation.GetProperty("token").GetString();

        var publicClient = _fixture.Factory.CreateClient();
        var view = await JsonAsync(await publicClient.GetAsync($"/api/v1/public/meetings/{token}"));
        var slot = view.GetProperty("days").EnumerateArray().First().GetProperty("slots").EnumerateArray().First().GetProperty("startsAt").GetString();

        var first = await publicClient.PostAsJsonAsync($"/api/v1/public/meetings/{token}/book", new { name = "Cliente Integración", email = "cliente.integracion@example.com", startsAt = slot });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await publicClient.PostAsJsonAsync($"/api/v1/public/meetings/{token}/book", new { name = "Cliente Integración", email = "cliente.integracion@example.com", startsAt = slot });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task FinalQuote_RequiresClientSignatureBeforeGelyxAndAcceptsReceipt()
    {
        var admin = await AdminClientAsync();
        var lead = await CreateLeadAsync(admin, "Firma Integración", "firma.integracion@example.com");
        var project = await JsonAsync(await admin.PostAsJsonAsync("/api/v1/client-projects", new { leadId = lead.GetProperty("id").GetString() }));
        var projectId = project.GetProperty("id").GetString();
        Assert.StartsWith("GLX-P-", project.GetProperty("folio").GetString());

        var quoteResponse = await admin.PostAsJsonAsync($"/api/v1/client-projects/{projectId}/final-quotes", new
        {
            items = new[] { new { concept = "Sitio web", quantity = 1, unitPrice = 5000 } },
            taxRate = 16,
            depositAmount = 2000,
            conditions = (string?)null
        });
        Assert.Equal(HttpStatusCode.OK, quoteResponse.StatusCode);
        var quote = await JsonAsync(quoteResponse);
        var quoteId = quote.GetProperty("id").GetString();
        Assert.StartsWith("GLX-C-", quote.GetProperty("folio").GetString());

        var send = await admin.PostAsync($"/api/v1/client-projects/final-quotes/{quoteId}/send", null);
        Assert.Equal(HttpStatusCode.OK, send.StatusCode);

        using (var scope = _fixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var token = await db.FinalQuotes.Where(q => q.Id == Guid.Parse(quoteId!)).Select(q => q.Token).SingleAsync();
            var publicClient = _fixture.Factory.CreateClient();

            var gelyxTooEarly = await admin.PostAsync($"/api/v1/client-projects/final-quotes/{quoteId}/sign", null);
            Assert.Equal(HttpStatusCode.Conflict, gelyxTooEarly.StatusCode);

            var badRfc = await publicClient.PostAsJsonAsync($"/api/v1/public/quotes/{token}/sign", new { name = "Cliente", rfc = "NO-ES-RFC" });
            Assert.Equal(HttpStatusCode.BadRequest, badRfc.StatusCode);

            var otpRequest = await publicClient.PostAsync($"/api/v1/public/quotes/{token}/otp", null);
            Assert.Equal(HttpStatusCode.OK, otpRequest.StatusCode);

            // The code is emailed, not returned by the API: read it from the captured email.
            var otpEmail = await _fixture.Factory.Services.GetRequiredService<RecordingEmailSender>()
                .WaitForAsync(message => message.Subject.StartsWith("Código de firma", StringComparison.Ordinal)
                    && message.To == "firma.integracion@example.com");
            var code = System.Text.RegularExpressions.Regex.Match(otpEmail.Subject, @"\b(\d{6})\b").Groups[1].Value;
            Assert.Equal(6, code.Length);

            var wrongCode = code == "000000" ? "000001" : "000000";
            var invalidOtp = await publicClient.PostAsJsonAsync($"/api/v1/public/quotes/{token}/sign", new { name = "Cliente Integración", rfc = "XAXX010101000", code = wrongCode });
            Assert.Equal(HttpStatusCode.BadRequest, invalidOtp.StatusCode);

            var clientSign = await publicClient.PostAsJsonAsync($"/api/v1/public/quotes/{token}/sign", new { name = "Cliente Integración", rfc = "XAXX010101000", code });
            Assert.Equal(HttpStatusCode.OK, clientSign.StatusCode);

            var gelyxSign = await admin.PostAsync($"/api/v1/client-projects/final-quotes/{quoteId}/sign", null);
            Assert.Equal(HttpStatusCode.OK, gelyxSign.StatusCode);

            var receipt = await publicClient.PostAsJsonAsync($"/api/v1/public/quotes/{token}/receipt", new { amount = 2000, reference = "REF-INTEG" });
            Assert.Equal(HttpStatusCode.Created, receipt.StatusCode);
        }

        // Admin verifies the receipt and issues the (sandbox) CFDI invoice.
        var receipts = await JsonAsync(await admin.GetAsync($"/api/v1/client-projects/{projectId}/receipts"));
        var receiptId = receipts.EnumerateArray().Last().GetProperty("id").GetString();
        var verify = await admin.PutAsJsonAsync($"/api/v1/client-projects/payment-receipts/{receiptId}/status", new { status = "verified" });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);

        foreach (var (key, value) in new[]
        {
            ("billing.rfc", "SACL890420DD7"),
            ("billing.legalName", "Lynda Angelica Sandoval Cortes"),
            ("billing.taxRegime", "626"),
            ("billing.postalCode", "52924"),
            ("billing.email", "facturacion@example.com"),
            ("billing.series", "A"),
        })
        {
            var save = await admin.PutAsJsonAsync($"/api/v1/settings/{key}", new { value });
            Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        }

        var invoiceResponse = await admin.PostAsJsonAsync("/api/v1/billing/invoices", new
        {
            receiptId,
            receiver = new { rfc = "ACM010101ABC", legalName = "Acme SA de CV", taxRegime = "601", postalCode = "06000", cfdiUse = "G03", email = "pagos@acme.example" },
            paymentForm = "03"
        });
        Assert.Equal(HttpStatusCode.Created, invoiceResponse.StatusCode);
        var invoice = await JsonAsync(invoiceResponse);
        Assert.Equal("stamped", invoice.GetProperty("status").GetString());
        Assert.False(string.IsNullOrWhiteSpace(invoice.GetProperty("uuid").GetString()));
        // Moral person receiver: ISR/IVA retentions are applied by default.
        Assert.True(invoice.GetProperty("retentionIsr").GetDecimal() > 0);
        Assert.True(invoice.GetProperty("retentionIva").GetDecimal() > 0);

        // The same receipt cannot be invoiced twice.
        var duplicated = await admin.PostAsJsonAsync("/api/v1/billing/invoices", new
        {
            receiptId,
            receiver = new { rfc = "ACM010101ABC", legalName = "Acme SA de CV", taxRegime = "601", postalCode = "06000", cfdiUse = "G03", email = "pagos@acme.example" }
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicated.StatusCode);

        var xml = await admin.GetAsync($"/api/v1/billing/invoices/{invoice.GetProperty("id").GetString()}/xml");
        Assert.Equal(HttpStatusCode.OK, xml.StatusCode);
        Assert.Contains("cfdi:Comprobante", await xml.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Intake_BlocksSubmitUntilRequiredItemsAndAdminCanApprove()
    {
        var admin = await AdminClientAsync();
        var lead = await CreateLeadAsync(admin, "Insumos Integración", "insumos.integracion@example.com");
        var project = await JsonAsync(await admin.PostAsJsonAsync("/api/v1/client-projects", new { leadId = lead.GetProperty("id").GetString() }));
        var intake = project.GetProperty("intake");
        var token = intake.GetProperty("token").GetString();
        var items = intake.GetProperty("items").EnumerateArray().ToArray();

        var publicClient = _fixture.Factory.CreateClient();
        var early = await publicClient.PostAsync($"/api/v1/public/intake/{token}/submit", null);
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);

        foreach (var item in items.Where(i => i.GetProperty("isRequired").GetBoolean()))
        {
            var save = await publicClient.PutAsJsonAsync($"/api/v1/public/intake/{token}/items/{item.GetProperty("id").GetString()}", new { value = "https://drive.example/content" });
            Assert.Equal(HttpStatusCode.OK, save.StatusCode);
        }
        var submit = await publicClient.PostAsync($"/api/v1/public/intake/{token}/submit", null);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);

        var review = await admin.PutAsJsonAsync($"/api/v1/client-projects/{project.GetProperty("id").GetString()}/intake/review", new { approve = true });
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);

        // The approval must survive a reload: the project detail reports the approved intake.
        var reloaded = await JsonAsync(await admin.GetAsync($"/api/v1/client-projects/{project.GetProperty("id").GetString()}"));
        Assert.Equal("approved", reloaded.GetProperty("intake").GetProperty("status").GetString());
    }

    [Fact]
    public async Task Dashboard_ReturnsMetricsAndGlobalSearch()
    {
        var admin = await AdminClientAsync();
        var metrics = await JsonAsync(await admin.GetAsync("/api/v1/dashboard"));
        Assert.True(metrics.TryGetProperty("newLeads", out _));
        Assert.True(metrics.GetProperty("leadsByMonth").GetArrayLength() >= 1);

        await CreateLeadAsync(admin, "Búsqueda Única", "busqueda.unica@example.com");
        var search = await JsonAsync(await admin.GetAsync("/api/v1/dashboard/search?q=busqueda"));
        Assert.Contains(search.GetProperty("leads").EnumerateArray(), hit => hit.GetProperty("title").GetString() == "Búsqueda Única");
    }
}
