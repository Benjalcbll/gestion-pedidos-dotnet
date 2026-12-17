using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using GestionPedidos.Domain.Enums;

namespace GestionPedidos.Domain.Entities;

public class Pedido
{
    private readonly List<ItemPedido> _items = [];

    public Guid Id { get; private set; }
    public string Cliente { get; private set; } = string.Empty;
    public DateTime FechaCreacion { get; private set; }
    public EstadoPedido Estado { get; private set; }
    public decimal Total { get; private set; }
    public IReadOnlyCollection<ItemPedido> Items => _items.AsReadOnly();

    // Constructor privado requerido por EF Core
    private Pedido() { }

    public Pedido(string cliente, IEnumerable<ItemPedido> items)
    {
        if (string.IsNullOrWhiteSpace(cliente))
            throw new ArgumentException("El cliente es obligatorio.", nameof(cliente));

        var listaItems = items?.ToList() ?? [];
        if (listaItems.Count == 0)
            throw new ArgumentException("El pedido debe contener al menos un ítem.", nameof(items));

        Id = Guid.NewGuid();
        Cliente = cliente.Trim();
        FechaCreacion = DateTime.UtcNow;
        Estado = EstadoPedido.Pendiente;
        _items.AddRange(listaItems);
        Total = _items.Sum(i => i.Subtotal);
    }

    public void Confirmar()
    {
        if (Estado == EstadoPedido.Cancelado)
            throw new InvalidOperationException("No se puede confirmar un pedido cancelado.");

        Estado = EstadoPedido.Confirmado;
    }
}

