using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GestionPedidos.Domain.Events;

public record OrderCreatedEvent(
    Guid EventId,
    Guid PedidoId,
    string Cliente,
    decimal Total,
    DateTime FechaCreacion);

