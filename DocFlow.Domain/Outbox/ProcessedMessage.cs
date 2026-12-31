namespace DocFlow.Domain.Outbox
{
    public class ProcessedMessage
    {
        public Guid Id { get; private set; }
        public string ConsumerName { get; private set; } = string.Empty;
        public DateTimeOffset ProcessedAtUtc { get; private set; }

        public ProcessedMessage(Guid id, string consumerName, DateTimeOffset processedAtUtc)
        {
            Id = id;
            ConsumerName = consumerName;
            ProcessedAtUtc = processedAtUtc;
        }

        private ProcessedMessage () { ConsumerName = string.Empty; }
    }
}