namespace DocFlow.Domain.Documents;

/// <summary>
/// Explicit processing lifecycle states for an ingested document.
/// </summary>
public enum DocumentStatus
{
    Received = 0,
    Queued = 1,
    Extracting = 2,
    Extracted = 3,
    NeedsReview = 4,
    Failed = 5
}
