using DocFlow.Domain.Abstractions;
using RabbitMQ.Client;
using System;
using System.Collections.Generic;
using System.Text;

namespace DocFlow.Infrastructure.Messaging
{
    public sealed class RabbitMqMessageBus(IConnection connection): IMessageBus
    {
        public const string QueueName = "docflow.documents";

        public async Task PublishAsync(Guid messageId, string messageType, string payload, CancellationToken ct = default)
        {
            await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

            await channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                cancellationToken: ct);

            var props = new BasicProperties
            {
                MessageId = messageId.ToString(),
                Type = messageType,
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent
            };

            var body = Encoding.UTF8.GetBytes(payload);

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: QueueName,
                mandatory: true,
                basicProperties: props,
                body: body,
                cancellationToken: ct);
        }
    }
}
