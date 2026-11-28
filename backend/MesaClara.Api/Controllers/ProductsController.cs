using MesaClara.Api.Data;
using MesaClara.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace MesaClara.Api.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<Product>> List()
    {
        return Ok(ProductCatalog.Products);
    }
}
