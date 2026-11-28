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

    [Theory]
    [InlineData("pending")]
    [InlineData("approved")]
    [InlineData("declined")]
    [InlineData("failed")]
    public async Task CreatePaymentUsesOfficialSandboxAndReturnsItsStatus(string scenario)
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub();
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();
        var requestId = Guid.NewGuid();

        using var response = await client.PostAsJsonAsync("/api/payments", new
        {
            productId = "agenda-clara",
            scenario,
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
        Assert.Equal(scenario, payment.GetProperty("status").GetString());
        Assert.Equal(GatewayStub.PaymentId, payment.GetProperty("gatewayPaymentId").GetString());
        Assert.Equal(GatewayStub.PixCode, payment.GetProperty("pixCode").GetString());
        Assert.True(payment.GetProperty("createdAt").TryGetDateTimeOffset(out _));

        var call = Assert.Single(gateway.Requests);
        Assert.Equal(HttpMethod.Post, call.Method);
        Assert.Equal("https://www.juntosefaz.com.br/gateway/api/v1/payments", call.Uri?.AbsoluteUri);
        Assert.Equal("Bearer", call.AuthorizationScheme);
        Assert.Equal(ApiTestHost.FictitiousToken, call.AuthorizationParameter);
        Assert.Equal(19m, call.Body.GetProperty("amount").GetDecimal());
        Assert.Equal("BRL", call.Body.GetProperty("currency").GetString());
        Assert.Equal("pix", call.Body.GetProperty("method").GetString());
        Assert.Equal(requestId.ToString("D"), call.Body.GetProperty("reference").GetString());
        Assert.Equal(scenario, call.Body.GetProperty("status").GetString());
        Assert.False(call.Body.TryGetProperty("name", out _));
        Assert.False(call.Body.TryGetProperty("email", out _));
        Assert.DoesNotContain(ApiTestHost.FictitiousToken, payment.GetRawText());
    }

    [Fact]
    public async Task PaymentRemainsAvailableAfterApiRestart()
    {
        using var database = new TestDatabase();
        Guid paymentId;

        using (var firstGateway = new GatewayStub())
        using (var firstHost = new ApiTestHost(database, firstGateway))
        using (var firstClient = firstHost.CreateClient())
        using (var response = await firstClient.PostAsJsonAsync("/api/payments", new
        {
            productId = "mesa-completa",
            scenario = "approved",
            requestId = Guid.NewGuid()
        }))
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var payment = await response.Content.ReadFromJsonAsync<JsonElement>();
            paymentId = payment.GetProperty("id").GetGuid();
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
            scenario = "pending",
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
