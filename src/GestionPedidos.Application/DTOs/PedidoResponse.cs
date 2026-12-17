using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GestionPedidos.Application.DTOs;

public record PedidoResponse(
    Guid Id,
    string Cliente,
    DateTime FechaCreacion,
    string Estado,
    decimal Total,
    List<ItemPedidoResponse> Items);

public record ItemPedidoResponse(
    Guid Id,
    string Producto,
    int Cantidad,
    decimal PrecioUnitario,
    decimal Subtotal);
