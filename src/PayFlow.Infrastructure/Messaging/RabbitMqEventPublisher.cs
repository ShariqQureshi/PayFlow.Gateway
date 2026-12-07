using System.Text;
using Microsoft.Extensions.Configuration;
using PayFlow.Application.Abstractions;
using RabbitMQ.Client;

namespace PayFlow.Infrastructure.Messaging;

public sealed class RabbitMqEventPublisher : IEventPublisher, IDisposable
{
    private const string ExchangeName = "payflow.payments.events";
    private readonly IConnection _connection;

    public RabbitMqEventPublisher(IConfiguration configuration)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMQ:Host"] ?? "localhost",
            Port = int.TryParse(configuration["RabbitMQ:Port"], out var port) ? port : 5672,
            UserName = configuration["RabbitMQ:Username"] ?? "guest",
            Password = configuration["RabbitMQ:Password"] ?? "guest"
        };

        _connection = factory.CreateConnection();
    }

    public Task PublishAsync(string eventType, string payloadJson, CancellationToken cancellationToken = default)
    {
        using var channel = _connection.CreateModel();
        channel.ExchangeDeclare(exchange: ExchangeName, type: ExchangeType.Topic, durable: true);

        var props = channel.CreateBasicProperties();
        props.Persistent = true;
        props.ContentType = "application/json";

        var body = Encoding.UTF8.GetBytes(payloadJson);
        channel.BasicPublish(
            exchange: ExchangeName,
            routingKey: eventType,
            basicProperties: props,
            body: body);

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
