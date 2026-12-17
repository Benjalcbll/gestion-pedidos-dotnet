using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using FluentValidation;
using GestionPedidos.Application.DTOs;
using GestionPedidos.Application.Interfaces;
using GestionPedidos.Domain.Entities;
using GestionPedidos.Domain.Events;
using GestionPedidos.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace GestionPedidos.Application.Services;

public class PedidoService(
    IPedidoRepository repository,
    ICacheService cacheService,
    IEventPublisher eventPublisher,
    IValidator<CrearPedidoRequest> validator,
    ILogger<PedidoService> logger) : IPedidoService
{
    private const string CacheVersionKey = "pedidos:version";
    private const string OrderCreatedRoutingKey = "pedido.creado";

    public async Task<PedidoResponse> CrearPedidoAsync(CrearPedidoRequest request, CancellationToken cancellationToken = default)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var items = request.Items
            .Select(i => new ItemPedido(i.Producto, i.Cantidad, i.PrecioUnitario))
            .ToList();

        var pedido = new Pedido(request.Cliente, items);

        await repository.AddAsync(pedido, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Pedido creado exitosamente. PedidoId: {PedidoId}, Cliente: {Cliente}, Total: {Total}",
            pedido.Id, pedido.Cliente, pedido.Total);

        // Invalidación O(1) de caché paginada incrementando la versión
        await cacheService.IncrementVersionAsync(CacheVersionKey, cancellationToken);

        var evento = new OrderCreatedEvent(
            EventId: Guid.NewGuid(),
            PedidoId: pedido.Id,
            Cliente: pedido.Cliente,
            Total: pedido.Total,
            FechaCreacion: pedido.FechaCreacion);

        await eventPublisher.PublishAsync(evento, OrderCreatedRoutingKey, cancellationToken);

        logger.LogInformation("Evento OrderCreated publicado en RabbitMQ. EventId: {EventId}, PedidoId: {PedidoId}",
            evento.EventId, pedido.Id);

        return MapToResponse(pedido);
    }

    public async Task<PagedResult<PedidoResponse>> ObtenerPedidosAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 10 : pageSize;

        var version = await cacheService.GetVersionAsync(CacheVersionKey, cancellationToken);
        var cacheKey = $"pedidos:v{version}:p{page}:s{pageSize}";

        var cachedResult = await cacheService.GetAsync<PagedResult<PedidoResponse>>(cacheKey, cancellationToken);
        if (cachedResult is not null)
        {
            logger.LogInformation("Cache HIT para listado de pedidos. Key: {CacheKey}", cacheKey);
            return cachedResult;
        }

        logger.LogInformation("Cache MISS para listado de pedidos. Consultando Oracle. Key: {CacheKey}", cacheKey);

        var (pedidos, totalCount) = await repository.GetPagedAsync(page, pageSize, cancellationToken);
        var itemsDto = pedidos.Select(MapToResponse).ToList();
        var result = new PagedResult<PedidoResponse>(itemsDto, totalCount, page, pageSize);

        await cacheService.SetAsync(cacheKey, result, TimeSpan.FromMinutes(5), cancellationToken);

        return result;
    }

    public async Task ConfirmarPedidoAsync(Guid pedidoId, CancellationToken cancellationToken = default)
    {
        var pedido = await repository.GetByIdAsync(pedidoId, cancellationToken);
        if (pedido is null)
        {
            logger.LogWarning("No se encontró el pedido {PedidoId} para confirmar.", pedidoId);
            return;
        }

        pedido.Confirmar();
        await repository.SaveChangesAsync(cancellationToken);

        // Invalidar caché para que la tabla refleje el estado "Confirmado"
        await cacheService.IncrementVersionAsync(CacheVersionKey, cancellationToken);

        logger.LogInformation("Pedido {PedidoId} actualizado a estado Confirmado.", pedidoId);
    }

    private static PedidoResponse MapToResponse(Pedido pedido) =>
        new(
            pedido.Id,
            pedido.Cliente,
            pedido.FechaCreacion,
            pedido.Estado.ToString(),
            pedido.Total,
            pedido.Items.Select(i => new ItemPedidoResponse(
                i.Id,
                i.Producto,
                i.Cantidad,
                i.PrecioUnitario,
                i.Subtotal)).ToList()
        );
}
