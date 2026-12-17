namespace GestionPedidos.Infrastructure.Messaging;

public class RabbitMqSettings
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string Username { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string ExchangeName { get; set; } = "pedidos.exchange";
    public string QueueName { get; set; } = "pedidos.creados.queue";
    public string DeadLetterExchange { get; set; } = "pedidos.dlx";
    public string DeadLetterQueue { get; set; } = "pedidos.dlq";
}
