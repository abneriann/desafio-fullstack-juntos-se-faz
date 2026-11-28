using MesaClara.Api.Data;
using MesaClara.Api.Models;
using MesaClara.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MesaClara.Api.Controllers;

[ApiController]
[Route("api/payments")]
public sealed class PaymentsController(PaymentService paymentService) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(16 * 1024)]
    [EnableRateLimiting("create-payment")]
    public async Task<ActionResult<PaymentResponse>> Create(
        CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        var product = ProductCatalog.FindById(request.ProductId);
        if (product is null)
        {
            ModelState.AddModelError("productId", "Selecione um produto disponível no catálogo.");
        }

        if (request.RequestId == Guid.Empty)
        {
            ModelState.AddModelError("requestId", "Informe um identificador de tentativa válido.");
        }

        if (!ModelState.IsValid || product is null)
        {
            return ValidationProblem(ModelState);
        }

        try
        {
            var result = await paymentService.CreateAsync(product, request.RequestId, cancellationToken);
            if (result.Payment is null)
            {
                return Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Tentativa já usada",
                    detail: "Este identificador já está vinculado a um pagamento com outros dados.");
            }

            var response = PaymentResponse.FromPayment(result.Payment);
            return result.Created
                ? CreatedAtAction(nameof(FindById), new { id = response.Id }, response)
                : Ok(response);
        }
        catch (GatewayException exception)
        {
            return Problem(
                statusCode: exception.StatusCode,
                title: "Sandbox indisponível",
                detail: exception.Message);
        }
    }

    [HttpGet("{id:guid}")]
    [EnableRateLimiting("find-payment")]
    public async Task<ActionResult<PaymentResponse>> FindById(Guid id, CancellationToken cancellationToken)
    {
        var result = await paymentService.FindByIdAsync(id, cancellationToken);
        if (result is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Pagamento não encontrado",
                detail: "Confira a referência e tente novamente.");
        }

        return Ok(PaymentResponse.FromPayment(result.Payment, result.StatusSynced));
    }
}
