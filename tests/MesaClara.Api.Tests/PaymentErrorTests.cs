using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MesaClara.Api.Tests.Support;
using Xunit;

namespace MesaClara.Api.Tests;

public sealed class PaymentErrorTests
{
    [Theory]
    [InlineData("fora-do-catalogo", "d00563ae-3611-43d6-ac64-5f4aa24f8dde")]
    [InlineData("agenda-clara", "00000000-0000-0000-0000-000000000000")]
    [InlineData("agenda-clara", "not-a-guid")]
    public async Task InvalidInputDoesNotReachSandbox(string productId, string requestId)
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub();
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/payments", new { productId, requestId });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Empty(gateway.Requests);
    }

    [Fact]
    public async Task UnknownPaymentReturnsNotFound()
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub();
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();

        using var response = await client.GetAsync($"/api/payments/{Guid.NewGuid():D}");

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
        Assert.Empty(gateway.Requests);
    }

    [Theory]
    [InlineData("")]
    [InlineData("non-sandbox-token")]
    public async Task InvalidSandboxTokenDoesNotSendRequest(string token)
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub();
        using var host = new ApiTestHost(database, gateway, sandboxToken: token);
        using var client = host.CreateClient();

        using var response = await CreatePaymentAsync(client);

        await AssertProblemAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Empty(gateway.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GatewayFailureKeepsProviderContentsPrivate(HttpStatusCode providerStatus)
    {
        const string providerMessage = "private response from upstream";
        using var database = new TestDatabase();
        using var gateway = new GatewayStub((_, _) => Task.FromResult(new HttpResponseMessage(providerStatus)
        {
            Content = JsonContent.Create(new { error = providerMessage, token = ApiTestHost.FictitiousToken })
        }));
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();

        using var response = await CreatePaymentAsync(client);

        var problem = await AssertProblemAsync(response, HttpStatusCode.BadGateway);
        Assert.DoesNotContain(providerMessage, problem.GetRawText());
        Assert.DoesNotContain(ApiTestHost.FictitiousToken, problem.GetRawText());
        Assert.Single(gateway.Requests);
    }

    [Theory]
    [InlineData("type")]
    [InlineData("reference")]
    [InlineData("amount")]
    [InlineData("id")]
    [InlineData("pixCode")]
    [InlineData("status")]
    public async Task RejectsInvalidCreateResponseFromGateway(string invalidField)
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub((request, _) => Task.FromResult(invalidField switch
        {
            "type" => GatewayStub.Charge(request, type: "WITHDRAW"),
            "reference" => GatewayStub.Charge(request, reference: Guid.NewGuid().ToString("D")),
            "amount" => GatewayStub.Charge(request, amount: 1m),
            "id" => GatewayStub.Charge(request, id: ""),
            "pixCode" => GatewayStub.Charge(request, qrCodeText: null),
            "status" => GatewayStub.Charge(request, status: "UNKNOWN"),
            _ => throw new ArgumentOutOfRangeException(nameof(invalidField))
        }));
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();

        using var response = await CreatePaymentAsync(client);

        await AssertProblemAsync(response, HttpStatusCode.BadGateway);
        Assert.Single(gateway.Requests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedOrMismatchedLookupPreservesPendingPayment(bool mismatched)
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

            return Task.FromResult(mismatched
                ? GatewayStub.Charge(creation!, status: "COMPLETED", id: "other-payment-id")
                : new HttpResponseMessage(HttpStatusCode.BadGateway));
        });
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();

        using var creationResponse = await CreatePaymentAsync(client);
        Assert.Equal(HttpStatusCode.Created, creationResponse.StatusCode);
        var created = await creationResponse.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();

        using var lookup = await client.GetAsync($"/api/payments/{id:D}");

        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        var saved = await lookup.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, saved.GetProperty("id").GetGuid());
        Assert.Equal("pending", saved.GetProperty("status").GetString());
        Assert.Equal(GatewayStub.PixCode, saved.GetProperty("pixCode").GetString());
        Assert.False(saved.GetProperty("statusSynced").GetBoolean());
        Assert.Equal(2, gateway.Requests.Count);
    }

    [Fact]
    public async Task GatewayTimeoutReturnsReadableErrorWithoutRetrying()
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var host = new ApiTestHost(database, gateway, gatewayTimeout: TimeSpan.FromSeconds(1));
        using var client = host.CreateClient();

        using var response = await CreatePaymentAsync(client);

        await AssertProblemAsync(response, HttpStatusCode.GatewayTimeout);
        Assert.Single(gateway.Requests);
    }

    private static Task<HttpResponseMessage> CreatePaymentAsync(HttpClient client)
    {
        return client.PostAsJsonAsync("/api/payments", new
        {
            productId = "agenda-clara",
            requestId = Guid.NewGuid()
        });
    }

    private static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("title").GetString()));
        return problem;
    }
}
