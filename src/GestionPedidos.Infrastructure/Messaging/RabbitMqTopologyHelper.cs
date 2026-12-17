using RabbitMQ.Client;

namespace GestionPedidos.Infrastructure.Messaging;
/// <summary>
/// Centraliza la declaración de exchanges, colas durables y la configuración de Dead-Letter Queue.
/// </summary>
public static class RabbitMqTopologyHelper
{
    public static void ConfigureTopology(IModel channel, RabbitMqSettings settings)
    {
        // 1. Configurar Dead-Letter Exchange y Dead-Letter Queue (DLQ)
        channel.ExchangeDeclare(settings.DeadLetterExchange, ExchangeType.Fanout, durable: true);
        channel.QueueDeclare(settings.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        channel.QueueBind(settings.DeadLetterQueue, settings.DeadLetterExchange, routingKey: string.Empty);

        // 2. Configurar Exchange principal
        channel.ExchangeDeclare(settings.ExchangeName, ExchangeType.Direct, durable: true);

        // 3. Configurar Cola principal enlazada a la DLX ante rechazos (BasicNack)
        var queueArgs = new Dictionary<string, object>
        {
            { "x-dead-letter-exchange", settings.DeadLetterExchange }
        };

        channel.QueueDeclare(
            queue: settings.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: queueArgs);

        channel.QueueBind(
            queue: settings.QueueName,
            exchange: settings.ExchangeName,
            routingKey: "pedido.creado");
    }
}
