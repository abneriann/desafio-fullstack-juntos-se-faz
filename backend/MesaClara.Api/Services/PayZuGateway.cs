using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using MesaClara.Api.Models;

namespace MesaClara.Api.Services;

public sealed class PayZuGateway(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<PayZuGateway> logger)
{
    public const string ClientName = "PayZuGateway";
    public const string Provider = "payzu";
    public const string BaseUrl = "https://pix.sandbox.payzu.dev/v1/";

    public async Task<GatewayPayment> CreatePaymentAsync(
        int amountInCents, Guid requestId, CancellationToken cancellationToken)
    {
        var reference = requestId.ToString("D");
        using var request = new HttpRequestMessage(HttpMethod.Post, "pix")
        {
            Content = JsonContent.Create(new { amount = amountInCents / 100m, clientReference = reference })
        };

        var response = await SendAsync(request, cancellationToken);
        var status = ValidatePayment(response, reference, amountInCents);
        if (status == PaymentStatus.Pending && string.IsNullOrWhiteSpace(response.QrCodeText))
        {
            throw InvalidResponse();
        }

        var pixCode = response.QrCodeText ?? string.Empty;
        if (pixCode.Length > 4096 || pixCode.Any(char.IsControl))
        {
            throw InvalidResponse();
        }

        return new GatewayPayment(response.Id!, status, pixCode);
    }

    public async Task<string> GetPaymentStatusAsync(Payment payment, CancellationToken cancellationToken)
    {
        var query = $"pix?id={Uri.EscapeDataString(payment.GatewayPaymentId)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, query);
        var response = await SendAsync(request, cancellationToken);
        if (response.Id != payment.GatewayPaymentId)
        {
            throw InvalidResponse();
        }

        return ValidatePayment(response, payment.RequestId.ToString("D"), payment.AmountInCents);
    }

    private async Task<PixResponse> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = configuration["PayZu:SandboxToken"]?.Trim();
        if (token is not { Length: > 4 and <= 2048 }
            || !token.StartsWith("sbx_", StringComparison.Ordinal)
            || !token.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '.' or '~' or '+' or '/' or '='))
        {
            throw new GatewayException(
                "Configure uma credencial de sandbox da PayZu para criar pagamentos de teste.",
                StatusCodes.Status503ServiceUnavailable);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var client = httpClientFactory.CreateClient(ClientName);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Sandbox PayZu respondeu HTTP {StatusCode}.", (int)response.StatusCode);
                var message = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                    ? "A PayZu recusou a credencial de teste. Confira se o token ainda está válido."
                    : "A PayZu não conseguiu concluir a operação de teste. Tente novamente em instantes.";
                throw new GatewayException(message, StatusCodes.Status502BadGateway);
            }

            return await response.Content.ReadFromJsonAsync<PixResponse>(cancellationToken)
                ?? throw InvalidResponse();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Sandbox PayZu excedeu o tempo limite.");
            throw new GatewayException(
                "O sandbox demorou para responder. Tente novamente.", StatusCodes.Status504GatewayTimeout);
        }
        catch (HttpRequestException)
        {
            logger.LogWarning("Falha de comunicação com o sandbox PayZu.");
            throw new GatewayException(
                "Não foi possível conectar ao sandbox. Tente novamente em instantes.", StatusCodes.Status502BadGateway);
        }
        catch (JsonException)
        {
            throw InvalidResponse();
        }
    }

    private string ValidatePayment(PixResponse response, string reference, int amountInCents)
    {
        if (response.Type != "DEPOSIT" || response.ClientReference != reference
            || response.Amount != amountInCents / 100m
            || response.Id is not { Length: > 0 and <= 128 }
            || !response.Id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
        {
            throw InvalidResponse();
        }

        return response.Status switch
        {
            "PENDING" => PaymentStatus.Pending,
            "COMPLETED" => PaymentStatus.Approved,
            "CANCELED" => PaymentStatus.Declined,
            "ERROR" or "EXPIRED" or "WAITING_FOR_REFUND" or "REFUNDED" => PaymentStatus.Failed,
            _ => throw InvalidResponse()
        };
    }

    private GatewayException InvalidResponse()
    {
        logger.LogWarning("Sandbox PayZu retornou uma cobrança fora do formato esperado.");
        return new GatewayException(
            "A PayZu devolveu uma resposta que não corresponde ao pedido.", StatusCodes.Status502BadGateway);
    }

    private sealed record PixResponse(
        string? Id, string? Status, decimal? Amount, string? Type, string? ClientReference, string? QrCodeText);
}

public sealed record GatewayPayment(string Id, string Status, string PixCode);
