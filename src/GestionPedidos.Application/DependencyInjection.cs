using FluentValidation;
using GestionPedidos.Application.Interfaces;
using GestionPedidos.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GestionPedidos.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<IPedidoService, PedidoService>();
        return services;
    }
}

