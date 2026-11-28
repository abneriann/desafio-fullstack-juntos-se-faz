using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MesaClara.Api.Tests.Support;
using Xunit;

namespace MesaClara.Api.Tests;

public sealed class PaymentFlowTests
{
    [Fact]
    public async Task CatalogReturnsAvailableProductsAndPrices()
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub();
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();

        using var response = await client.GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var products = await response.Content.ReadFromJsonAsync<JsonElement>();
        var prices = products.EnumerateArray().ToDictionary(
            product => product.GetProperty("id").GetString()!,
            product => product.GetProperty("priceInCents").GetInt32());
        Assert.Equal(3, prices.Count);
        Assert.Equal(1900, prices["agenda-clara"]);
        Assert.Equal(2900, prices["ritmo-semanal"]);
        Assert.Equal(3900, prices["mesa-completa"]);
        Assert.Empty(gateway.Requests);
    }

    [Fact]
    public async Task CreatePaymentSendsOnlyTrustedAmountAndReferenceToSandbox()
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub();
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();
        var requestId = Guid.NewGuid();

        using var response = await client.PostAsJsonAsync("/api/payments", new
        {
            productId = "agenda-clara",
            scenario = "approved",
            requestId,
            // Price and buyer data from the browser must never reach the gateway.
            amountInCents = 1,
            name = "Nome fictício",
            email = "test@example.invalid"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var payment = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(Guid.Empty, payment.GetProperty("id").GetGuid());
        Assert.Equal("agenda-clara", payment.GetProperty("productId").GetString());
        Assert.Equal(1900, payment.GetProperty("amountInCents").GetInt32());
        Assert.Equal("pending", payment.GetProperty("status").GetString());
        Assert.Equal(GatewayStub.PaymentId, payment.GetProperty("gatewayPaymentId").GetString());
        Assert.Equal(GatewayStub.PixCode, payment.GetProperty("pixCode").GetString());
        Assert.Equal("payzu", payment.GetProperty("provider").GetString());
        Assert.True(payment.GetProperty("statusSynced").GetBoolean());
        Assert.True(payment.GetProperty("createdAt").TryGetDateTimeOffset(out _));

        var call = Assert.Single(gateway.Requests);
        Assert.Equal(HttpMethod.Post, call.Method);
        Assert.Equal("https://pix.sandbox.payzu.dev/v1/pix", call.Uri?.AbsoluteUri);
        Assert.Equal("Bearer", call.AuthorizationScheme);
        Assert.Equal(ApiTestHost.FictitiousToken, call.AuthorizationParameter);
        Assert.Equal(19m, call.Body.GetProperty("amount").GetDecimal());
        Assert.Equal(requestId.ToString("D"), call.Body.GetProperty("clientReference").GetString());
        Assert.Equal(2, call.Body.EnumerateObject().Count());
        Assert.DoesNotContain(ApiTestHost.FictitiousToken, payment.GetRawText());
    }

    [Fact]
    public async Task CompletedStatusIsPersistedAndDoesNotCallGatewayAgainAfterRestart()
    {
        using var database = new TestDatabase();
        Guid paymentId;

        using (var firstGateway = new GatewayStub())
        using (var firstHost = new ApiTestHost(database, firstGateway))
        using (var firstClient = firstHost.CreateClient())
        using (var response = await firstClient.PostAsJsonAsync("/api/payments", new
        {
            productId = "mesa-completa",
            requestId = Guid.NewGuid()
        }))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var payment = await response.Content.ReadFromJsonAsync<JsonElement>();
            paymentId = payment.GetProperty("id").GetGuid();
            Assert.Equal("pending", payment.GetProperty("status").GetString());

            using var firstLookup = await firstClient.GetAsync($"/api/payments/{paymentId:D}");
            Assert.Equal(HttpStatusCode.OK, firstLookup.StatusCode);
            var updated = await firstLookup.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("approved", updated.GetProperty("status").GetString());
            Assert.True(updated.GetProperty("statusSynced").GetBoolean());

            var query = Assert.Single(firstGateway.Requests, call => call.Method == HttpMethod.Get);
            Assert.Equal($"https://pix.sandbox.payzu.dev/v1/pix?id={GatewayStub.PaymentId}", query.Uri?.AbsoluteUri);
            Assert.Equal("Bearer", query.AuthorizationScheme);
            Assert.Equal(ApiTestHost.FictitiousToken, query.AuthorizationParameter);
        }

        Assert.True(File.Exists(database.FilePath));
        using var secondGateway = new GatewayStub();
        using var secondHost = new ApiTestHost(database, secondGateway);
        using var secondClient = secondHost.CreateClient();

        using var lookup = await secondClient.GetAsync($"/api/payments/{paymentId:D}");

        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        var saved = await lookup.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(paymentId, saved.GetProperty("id").GetGuid());
        Assert.Equal("approved", saved.GetProperty("status").GetString());
        Assert.Equal(3900, saved.GetProperty("amountInCents").GetInt32());
        Assert.Equal(GatewayStub.PaymentId, saved.GetProperty("gatewayPaymentId").GetString());
        Assert.Empty(secondGateway.Requests);
    }

    [Theory]
    [InlineData("CANCELED", "declined")]
    [InlineData("EXPIRED", "failed")]
    public async Task LookupRecordsTerminalOutcomesReportedByPayZu(string providerStatus, string appStatus)
    {
        using var database = new TestDatabase();
        GatewayRequest? creation = null;
        using var gateway = new GatewayStub((request, _) =>
        {
            if (request.Method == HttpMethod.Post)
            {
                creation = request;
                return Task.FromResult(GatewayStub.Charge(request));
            }

            return Task.FromResult(GatewayStub.Charge(creation!, status: providerStatus, qrCodeText: null));
        });
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();

        using var created = await client.PostAsJsonAsync("/api/payments", new
        {
            productId = "agenda-clara",
            requestId = Guid.NewGuid()
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var payment = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = payment.GetProperty("id").GetGuid();

        using var firstLookup = await client.GetAsync($"/api/payments/{id:D}");
        using var secondLookup = await client.GetAsync($"/api/payments/{id:D}");

        Assert.Equal(HttpStatusCode.OK, firstLookup.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondLookup.StatusCode);
        var refreshed = await firstLookup.Content.ReadFromJsonAsync<JsonElement>();
        var persisted = await secondLookup.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(appStatus, refreshed.GetProperty("status").GetString());
        Assert.True(refreshed.GetProperty("statusSynced").GetBoolean());
        Assert.Equal(appStatus, persisted.GetProperty("status").GetString());
        Assert.Equal(2, gateway.Requests.Count);
    }

    [Fact]
    public async Task PreviousVersionDatabaseMigratesAndPreservesItsPayments()
    {
        using var database = new TestDatabase();
        var paymentId = await database.InsertLegacyPaymentAsync();
        using var gateway = new GatewayStub();
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();

        using var response = await client.GetAsync($"/api/payments/{paymentId:D}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payment = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(paymentId, payment.GetProperty("id").GetGuid());
        Assert.Equal("juntos-se-faz", payment.GetProperty("provider").GetString());
        Assert.Equal("approved", payment.GetProperty("status").GetString());
        Assert.Equal("legacy-payment-id", payment.GetProperty("gatewayPaymentId").GetString());
        Assert.Equal(1900, payment.GetProperty("amountInCents").GetInt32());
        Assert.Empty(gateway.Requests);

        using var newPayment = await client.PostAsJsonAsync("/api/payments", new
        {
            productId = "agenda-clara",
            requestId = Guid.NewGuid()
        });
        Assert.Equal(HttpStatusCode.Created, newPayment.StatusCode);
        var created = await newPayment.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("payzu", created.GetProperty("provider").GetString());
    }

    [Fact]
    public async Task RepeatedRequestReturnsSamePaymentWithoutCreatingAnother()
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub();
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();
        var request = new
        {
            productId = "agenda-clara",
            requestId = Guid.NewGuid()
        };

        using var first = await client.PostAsJsonAsync("/api/payments", request);
        using var repeat = await client.PostAsJsonAsync("/api/payments", request);
        using var conflict = await client.PostAsJsonAsync("/api/payments", request with { productId = "mesa-completa" });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var firstPayment = await first.Content.ReadFromJsonAsync<JsonElement>();
        var repeatedPayment = await repeat.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(firstPayment.GetProperty("id").GetGuid(), repeatedPayment.GetProperty("id").GetGuid());
        Assert.Single(gateway.Requests);
    }
}
