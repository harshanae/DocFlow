using System;
using System.Collections.Generic;
using System.Text;

namespace DocFlow.Domain.Outbox
{
    public class OutboxMessage
    {
        public Guid Id { get; private set; }
        public string Type { get; private set; }
        public string Payload { get; private set; }
        public DateTimeOffset OccurredAtUtc { get; private set; }
        public DateTimeOffset? ProcessedAtUtc {  get; private set; }
        public int RetryCount { get; private set; }
        public string? Error { get; private set; }

        private OutboxMessage() 
        { 
            Type = string.Empty;
            Payload = string.Empty;
        }

        public OutboxMessage(string type, string payload)
        {
           ArgumentException.ThrowIfNullOrWhiteSpace(type);

            Id = Guid.CreateVersion7();
            Type = type;
            Payload = payload;
            OccurredAtUtc = DateTimeOffset.UtcNow;
        }

        public void MarkProcessed()
        {
            ProcessedAtUtc = DateTimeOffset.UtcNow;
            Error = null;
        }

        public void RecordFailure(Exception ex)
        {
            RetryCount++;
            Error = ex.Message;
        }
    }
}