using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MesaClara.Api.Tests.Support;

internal sealed class ApiTestHost(
    TestDatabase database,
    GatewayStub gateway,
    string sandboxToken = ApiTestHost.FictitiousToken,
    TimeSpan? gatewayTimeout = null) : WebApplicationFactory<Program>
{
    public const string FictitiousToken = "sbx_mesa-clara-integration-test-only";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Payments"] = database.ConnectionString,
                ["PayZu:SandboxToken"] = sandboxToken
            });
        });

        builder.ConfigureTestServices(services =>
        {
            // All requests from the gateway client stay in the test process.
            var client = services.AddHttpClient("PayZuGateway")
                .ConfigurePrimaryHttpMessageHandler(() => gateway);

            if (gatewayTimeout is { } timeout)
            {
                client.ConfigureHttpClient(httpClient => httpClient.Timeout = timeout);
            }
        });
    }
}
