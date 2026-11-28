using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MesaClara.Api.Tests.Support;

internal sealed class GatewayStub(
    Func<GatewayRequest, CancellationToken, Task<HttpResponseMessage>>? respond = null) : HttpMessageHandler
{
    public const string PaymentId = "payments_integration_123";
    public const string PixCode = $"SIMULATED_PIX_NOT_PAYABLE_{PaymentId}";
    public ConcurrentQueue<GatewayRequest> Requests { get; } = new();

    public static HttpResponseMessage Created(GatewayRequest request, string environment = "staging", bool simulated = true)
    {
        return new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = JsonContent.Create(new
            {
                id = PaymentId,
                reference = request.Body.GetProperty("reference").GetString(),
                status = request.Body.GetProperty("status").GetString(),
                environment,
                simulated,
                pix_code = PixCode
            })
        };
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var capture = new GatewayRequest(
            request.Method,
            request.RequestUri,
            request.Headers.Authorization?.Scheme,
            request.Headers.Authorization?.Parameter,
            request.Content is null
                ? default
                : await request.Content.ReadFromJsonAsync<JsonElement>(cancellationToken));
        Requests.Enqueue(capture);

        return respond is null
            ? Created(capture)
            : await respond(capture, cancellationToken);
    }
}

internal sealed record GatewayRequest(
    HttpMethod Method,
    Uri? Uri,
    string? AuthorizationScheme,
    string? AuthorizationParameter,
    JsonElement Body);
