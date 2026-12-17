using GestionPedidos.Application.DTOs;
using GestionPedidos.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GestionPedidos.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class PedidosController(IPedidoService pedidoService) : ControllerBase
{
    /// <summary>
    /// Crea un nuevo pedido, invalida la caché de listados y publica el evento OrderCreated.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(PedidoResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PedidoResponse>> CrearPedido(
        [FromBody] CrearPedidoRequest request,
        CancellationToken cancellationToken)
    {
        var pedidoCreado = await pedidoService.CrearPedidoAsync(request, cancellationToken);
        return Created($"/api/pedidos/{pedidoCreado.Id}", pedidoCreado);
    }

    /// <summary>
    /// Lista los pedidos existentes de forma paginada utilizando caché en Redis.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<PedidoResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<PedidoResponse>>> ObtenerPedidos(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var resultado = await pedidoService.ObtenerPedidosAsync(page, pageSize, cancellationToken);
        return Ok(resultado);
    }
}
