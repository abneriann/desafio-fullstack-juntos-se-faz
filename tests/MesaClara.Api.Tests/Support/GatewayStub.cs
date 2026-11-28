using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MesaClara.Api.Tests.Support;

internal sealed class GatewayStub(
    Func<GatewayRequest, CancellationToken, Task<HttpResponseMessage>>? respond = null) : HttpMessageHandler
{
    public const string PaymentId = "PAYZU20261128TEST000000";
    public const string PixCode = "SANDBOX_QR_CODE_TEST_123";
    public ConcurrentQueue<GatewayRequest> Requests { get; } = new();

    public static HttpResponseMessage Charge(
        GatewayRequest creation, string status = "PENDING", string type = "DEPOSIT",
        string? id = PaymentId, string? reference = null, decimal? amount = null, string? qrCodeText = PixCode)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                id,
                clientReference = reference ?? creation.Body.GetProperty("clientReference").GetString(),
                amount = amount ?? creation.Body.GetProperty("amount").GetDecimal(),
                type,
                status,
                qrCodeText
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

        if (respond is not null)
        {
            return await respond(capture, cancellationToken);
        }

        if (capture.Method == HttpMethod.Post)
        {
            return Charge(capture);
        }

        var creation = Requests.First(call => call.Method == HttpMethod.Post);
        return Charge(creation, status: "COMPLETED", qrCodeText: null);
    }
}

internal sealed record GatewayRequest(
    HttpMethod Method,
    Uri? Uri,
    string? AuthorizationScheme,
    string? AuthorizationParameter,
    JsonElement Body);
