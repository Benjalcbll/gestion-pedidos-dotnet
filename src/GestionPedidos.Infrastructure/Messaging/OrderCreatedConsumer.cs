using GestionPedidos.Application.Interfaces;
using GestionPedidos.Domain.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace GestionPedidos.Infrastructure.Messaging;

/// <summary>
/// Consumidor en segundo plano BackgroundService con confirmación manual BasicAck, manejo de errores hacia la DLQ con BasicNack y creación de IServiceScope para resolver IPedidoService de forma segura)
/// </summary>
public class OrderCreatedConsumer(
    IServiceScopeFactory scopeFactory,
    IOptions<RabbitMqSettings> options,
    ILogger<OrderCreatedConsumer> logger) : BackgroundService
{
    private readonly RabbitMqSettings _settings = options.Value;
    private IConnection? _connection;
    private IModel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Pequeña espera inicial para asegurar que RabbitMQ esté listo en Docker
        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);

        var factory = new ConnectionFactory
        {
            HostName = _settings.Host,
            Port = _settings.Port,
            UserName = _settings.Username,
            Password = _settings.Password,
            DispatchConsumersAsync = true
        };

        _connection = factory.CreateConnection();
        _channel = _connection.CreateModel();

        RabbitMqTopologyHelper.ConfigureTopology(_channel, _settings);
        _channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.Received += async (_, ea) =>
        {
            var body = ea.Body.ToArray();
            var rawMessage = Encoding.UTF8.GetString(body);

            try
            {
                var evento = JsonSerializer.Deserialize<OrderCreatedEvent>(rawMessage);
                if (evento is null)
                {
                    logger.LogError("Mensaje inválido recibido en RabbitMQ. Enviando a DLQ.");
                    _channel.BasicNack(ea.DeliveryTag, multiple: false, requeue: false);
                    return;
                }

                logger.LogInformation("Consumiendo evento OrderCreated. EventId: {EventId}, PedidoId: {PedidoId}",
                    evento.EventId, evento.PedidoId);

                // Simulamos un breve procesamiento de negocio (ej. verificación antifraude/stock)
                await Task.Delay(500, stoppingToken);

                using var scope = scopeFactory.CreateScope();
                var pedidoService = scope.ServiceProvider.GetRequiredService<IPedidoService>();

                await pedidoService.ConfirmarPedidoAsync(evento.PedidoId, stoppingToken);

                _channel.BasicAck(ea.DeliveryTag, multiple: false);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error procesando mensaje de RabbitMQ. Enviando mensaje a DLQ ({DlqName}).",
                    _settings.DeadLetterQueue);

                // requeue: false envía el mensaje directamente al Dead-Letter Exchange configurado
                _channel.BasicNack(ea.DeliveryTag, multiple: false, requeue: false);
            }
        };

        _channel.BasicConsume(
            queue: _settings.QueueName,
            autoAck: false,
            consumer: consumer);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
        base.Dispose();
    }
}
