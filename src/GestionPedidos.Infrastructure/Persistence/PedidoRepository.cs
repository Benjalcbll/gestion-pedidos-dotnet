using GestionPedidos.Domain.Entities;
using GestionPedidos.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace GestionPedidos.Infrastructure.Persistence;

public class PedidoRepository(AppDbContext context) : IPedidoRepository
{
    public async Task AddAsync(Pedido pedido, CancellationToken cancellationToken = default)
    {
        await context.Pedidos.AddAsync(pedido, cancellationToken);
    }

    public async Task<Pedido?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Pedidos
            .Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<(IReadOnlyList<Pedido> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.Pedidos
            .AsNoTracking()
            .Include(p => p.Items)
            .OrderByDescending(p => p.FechaCreacion);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await context.SaveChangesAsync(cancellationToken);
    }
}

