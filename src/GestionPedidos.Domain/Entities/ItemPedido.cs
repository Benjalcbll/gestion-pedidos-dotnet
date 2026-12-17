using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GestionPedidos.Domain.Entities;

public class ItemPedido
{
    public Guid Id { get; private set; }
    public Guid PedidoId { get; private set; }
    public string Producto { get; private set; } = string.Empty;
    public int Cantidad { get; private set; }
    public decimal PrecioUnitario { get; private set; }
    public decimal Subtotal => Cantidad * PrecioUnitario;

    // Constructor privado requerido por EF Core
    private ItemPedido() { }

    public ItemPedido(string producto, int cantidad, decimal precioUnitario)
    {
        if (string.IsNullOrWhiteSpace(producto))
            throw new ArgumentException("El nombre del producto es obligatorio.", nameof(producto));
        if (cantidad <= 0)
            throw new ArgumentException("La cantidad debe ser mayor a cero.", nameof(cantidad));
        if (precioUnitario <= 0)
            throw new ArgumentException("El precio unitario debe ser mayor a cero.", nameof(precioUnitario));

        Id = Guid.NewGuid();
        Producto = producto.Trim();
        Cantidad = cantidad;
        PrecioUnitario = precioUnitario;
    }
}
