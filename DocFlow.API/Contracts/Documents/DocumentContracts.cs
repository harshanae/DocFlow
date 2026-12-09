namespace DocFlow.API.Contracts.Documents;

public sealed record UploadDocumentResponse(
    Guid DocumentId,
    string Status,
    bool Duplicate);

public sealed record DocumentStatusResponse(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Status,
    string? FailureReason,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);
