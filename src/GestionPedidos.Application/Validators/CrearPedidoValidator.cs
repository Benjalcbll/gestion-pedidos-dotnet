using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using FluentValidation;
using GestionPedidos.Application.DTOs;

namespace GestionPedidos.Application.Validators;

public class CrearPedidoValidator : AbstractValidator<CrearPedidoRequest>
{
    public CrearPedidoValidator()
    {
        RuleFor(x => x.Cliente)
            .NotEmpty().WithMessage("El nombre del cliente es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre del cliente no puede superar los 150 caracteres.");

        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("El pedido debe incluir al menos un ítem.");

        RuleForEach(x => x.Items).SetValidator(new ItemPedidoValidator());
    }
}

public class ItemPedidoValidator : AbstractValidator<ItemPedidoRequest>
{
    public ItemPedidoValidator()
    {
        RuleFor(x => x.Producto)
            .NotEmpty().WithMessage("El nombre del producto es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre del producto no puede superar los 150 caracteres.");

        RuleFor(x => x.Cantidad)
            .GreaterThan(0).WithMessage("La cantidad debe ser mayor a 0.");

        RuleFor(x => x.PrecioUnitario)
            .GreaterThan(0).WithMessage("El precio unitario debe ser mayor a 0.");
    }
}
