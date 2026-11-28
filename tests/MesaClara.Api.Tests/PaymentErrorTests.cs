using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MesaClara.Api.Tests.Support;
using Xunit;

namespace MesaClara.Api.Tests;

public sealed class PaymentErrorTests
{
    [Theory]
    [InlineData("fora-do-catalogo", "pending", "d00563ae-3611-43d6-ac64-5f4aa24f8dde")]
    [InlineData("agenda-clara", "unknown", "d00563ae-3611-43d6-ac64-5f4aa24f8dde")]
    [InlineData("agenda-clara", "pending", "00000000-0000-0000-0000-000000000000")]
    [InlineData("agenda-clara", "pending", "not-a-guid")]
    public async Task InvalidInputDoesNotReachSandbox(string productId, string scenario, string requestId)
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub();
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/payments", new { productId, scenario, requestId });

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

    [Fact]
    public async Task MissingSandboxTokenDoesNotSendRequest()
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub();
        using var host = new ApiTestHost(database, gateway, sandboxToken: "");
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

    [Fact]
    public async Task RejectsGatewayResponseOutsideSandbox()
    {
        using var database = new TestDatabase();
        using var gateway = new GatewayStub((request, _) =>
            Task.FromResult(GatewayStub.Created(request, environment: "production", simulated: false)));
        using var host = new ApiTestHost(database, gateway);
        using var client = host.CreateClient();

        using var response = await CreatePaymentAsync(client);

        await AssertProblemAsync(response, HttpStatusCode.BadGateway);
        Assert.Single(gateway.Requests);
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
            scenario = "pending",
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
