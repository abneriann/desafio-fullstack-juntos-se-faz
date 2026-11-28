namespace MesaClara.Api.Services;

internal sealed class GatewayException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
