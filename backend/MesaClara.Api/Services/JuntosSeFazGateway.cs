using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using MesaClara.Api.Models;

namespace MesaClara.Api.Services;

public sealed class JuntosSeFazGateway(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<JuntosSeFazGateway> logger)
{
    public const string ClientName = "JuntosSeFazGateway";

    public async Task<GatewayPayment> CreatePaymentAsync(
        int amountInCents, string scenario, Guid requestId, CancellationToken cancellationToken)
    {
        var token = configuration["Gateway:Token"]?.Trim();
        if (string.IsNullOrEmpty(token))
        {
            throw new GatewayException(
                "O acesso ao sandbox ainda não foi configurado no servidor.",
                StatusCodes.Status503ServiceUnavailable);
        }

        var reference = requestId.ToString("D");
        using var client = httpClientFactory.CreateClient(ClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, "payments")
        {
            Content = JsonContent.Create(new
            {
                amount = amountInCents / 100m,
                currency = "BRL",
                method = "pix",
                reference,
                status = scenario
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            // Use the default buffered completion, so the timeout covers the response body too.
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Sandbox de pagamentos retornou HTTP {StatusCode}.", (int)response.StatusCode);
                throw new GatewayException(
                    "O sandbox recusou a comunicação com a API. Tente novamente em instantes.",
                    StatusCodes.Status502BadGateway);
            }

            var payment = await response.Content.ReadFromJsonAsync<SandboxPayment>(cancellationToken);
            if (!IsSandboxPayment(payment, reference))
            {
                throw InvalidResponse();
            }

            return new GatewayPayment(payment!.Id!, payment.Status!, payment.PixCode!);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("O sandbox de pagamentos excedeu o tempo limite.");
            throw new GatewayException(
                "O sandbox demorou para responder. Tente novamente.",
                StatusCodes.Status504GatewayTimeout);
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("Falha de comunicação com o sandbox de pagamentos.");
            throw new GatewayException(
                "Não foi possível conectar ao sandbox. Tente novamente em instantes.",
                StatusCodes.Status502BadGateway);
        }
        catch (JsonException)
        {
            throw InvalidResponse();
        }
    }

    private static bool IsSandboxPayment(SandboxPayment? payment, string reference)
    {
        return payment is
        {
            Environment: "staging",
            Simulated: true,
            Id.Length: > 0 and <= 128,
            PixCode.Length: > 0 and <= 512
        }
            && payment.Reference == reference
            && payment.Id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_')
            && PaymentStatus.IsValid(payment.Status)
            && payment.PixCode == $"SIMULATED_PIX_NOT_PAYABLE_{payment.Id}";
    }

    private GatewayException InvalidResponse()
    {
        logger.LogWarning("O sandbox de pagamentos retornou uma resposta fora do formato esperado.");
        return new GatewayException(
            "O sandbox devolveu uma resposta inesperada. Nenhum pagamento foi salvo.",
            StatusCodes.Status502BadGateway);
    }

    private sealed record SandboxPayment(
        string? Id,
        string? Reference,
        string? Status,
        string? Environment,
        bool Simulated,
        [property: JsonPropertyName("pix_code")] string? PixCode);
}

public sealed record GatewayPayment(string Id, string Status, string PixCode);
