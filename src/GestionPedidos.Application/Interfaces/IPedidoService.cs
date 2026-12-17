using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using GestionPedidos.Application.DTOs;

namespace GestionPedidos.Application.Interfaces;

public interface IPedidoService
{
    Task<PedidoResponse> CrearPedidoAsync(CrearPedidoRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<PedidoResponse>> ObtenerPedidosAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task ConfirmarPedidoAsync(Guid pedidoId, CancellationToken cancellationToken = default);
}

