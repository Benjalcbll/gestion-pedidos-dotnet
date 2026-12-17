using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using GestionPedidos.Domain.Entities;

namespace GestionPedidos.Domain.Repositories;

public interface IPedidoRepository
{
    Task AddAsync(Pedido pedido, CancellationToken cancellationToken = default);
    Task<Pedido?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<Pedido> Items, int TotalCount)> GetPagedAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

