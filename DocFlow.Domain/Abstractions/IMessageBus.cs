namespace DocFlow.Domain.Abstractions
{
    public interface IMessageBus
    {
        Task PublishAsync(Guid messageId, string messageType, string payload, CancellationToken ct = default);
    }
}