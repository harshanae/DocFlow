using System.Collections.Frozen;

namespace DocFlow.Domain.Documents;

/// <summary>
/// Represents an uploaded invoice document and its processing state machine.
/// </summary>
public sealed class Document
{
    private static readonly FrozenDictionary<DocumentStatus, DocumentStatus[]> AllowedTransitions =
        new Dictionary<DocumentStatus, DocumentStatus[]>
        {
            [DocumentStatus.Received] = [DocumentStatus.Queued, DocumentStatus.Extracting, DocumentStatus.Failed],
            [DocumentStatus.Queued] = [DocumentStatus.Extracting, DocumentStatus.Failed],
            [DocumentStatus.Extracting] = [DocumentStatus.Extracted, DocumentStatus.NeedsReview, DocumentStatus.Failed],
            [DocumentStatus.Extracted] = [],
            [DocumentStatus.NeedsReview] = [],
            [DocumentStatus.Failed] = []
        }.ToFrozenDictionary();

    private Document() { } // Required by EF Core

    public Guid Id { get; private set; }
    public string TenantId { get; private set; } = string.Empty;
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string BlobName { get; private set; } = string.Empty;
    public string ContentHashSha256 { get; private set; } = string.Empty;
    public string? IdempotencyKey { get; private set; }
    public DocumentStatus Status { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Document Create(
        string tenantId,
        string fileName,
        string contentType,
        long sizeBytes,
        string blobName,
        string contentHashSha256,
        string? idempotencyKey = null,
        DateTimeOffset? nowUtc = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(blobName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentHashSha256);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeBytes);

        var timestamp = nowUtc ?? DateTimeOffset.UtcNow;

        return new Document
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FileName = fileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            BlobName = blobName,
            ContentHashSha256 = contentHashSha256,
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            Status = DocumentStatus.Received,
            CreatedAtUtc = timestamp,
            UpdatedAtUtc = timestamp
        };
    }

    public void MarkQueued(DateTimeOffset? nowUtc = null)
    {
        TransitionTo(DocumentStatus.Queued, nowUtc);
    }

    public void MarkExtracting(DateTimeOffset? nowUtc = null)
    {
        TransitionTo(DocumentStatus.Extracting, nowUtc);
    }

    public void MarkExtracted(DateTimeOffset? nowUtc = null)
    {
        TransitionTo(DocumentStatus.Extracted, nowUtc);
        FailureReason = null;
    }

    public void MarkNeedsReview(string? reason = null, DateTimeOffset? nowUtc = null)
    {
        TransitionTo(DocumentStatus.NeedsReview, nowUtc);
        FailureReason = reason;
    }

    public void MarkFailed(string reason, DateTimeOffset? nowUtc = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        TransitionTo(DocumentStatus.Failed, nowUtc);
        FailureReason = reason;
    }

    private void TransitionTo(DocumentStatus target, DateTimeOffset? nowUtc)
    {
        if (!AllowedTransitions.TryGetValue(Status, out var allowed) || !allowed.Contains(target))
            throw new InvalidOperationException($"Invalid document state transition from '{Status}' to '{target}'.");

        Status = target;
        UpdatedAtUtc = nowUtc ?? DateTimeOffset.UtcNow;
    }
}