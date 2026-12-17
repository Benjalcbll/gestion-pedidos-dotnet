using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GestionPedidos.Application.DTOs;

public record CrearPedidoRequest(
    string Cliente,
    List<ItemPedidoRequest> Items);

public record ItemPedidoRequest(
    string Producto,
    int Cantidad,
    decimal PrecioUnitario);

