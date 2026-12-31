using DocFlow.Domain.Documents;

namespace DocFlow.UnitTests;

public sealed class DocumentStateMachineTests
{
    private static Document CreateDocument() => Document.Create(
        tenantId: "tenant-a",
        fileName: "invoice.pdf",
        contentType: "application/pdf",
        sizeBytes: 1024,
        blobName: "tenant-a/abc/invoice.pdf",
        contentHashSha256: new string('a', 64),
        idempotencyKey: "key-1");

    [Fact]
    public void Create_InitializesDocumentAsReceived()
    {
        var doc = CreateDocument();

        Assert.NotEqual(Guid.Empty, doc.Id);
        Assert.Equal("tenant-a", doc.TenantId);
        Assert.Equal(DocumentStatus.Received, doc.Status);
        Assert.Null(doc.FailureReason);
    }

    [Fact]
    public void ValidLifecycle_ReceivedToQueuedToExtractingToExtracted_Succeeds()
    {
        var doc = CreateDocument();

        doc.MarkQueued();
        Assert.Equal(DocumentStatus.Queued, doc.Status);

        doc.MarkExtracting();
        Assert.Equal(DocumentStatus.Extracting, doc.Status);

        doc.MarkExtracted();
        Assert.Equal(DocumentStatus.Extracted, doc.Status);
        Assert.Null(doc.FailureReason);
    }

    [Fact]
    public void ExtractingToNeedsReview_StoresReason()
    {
        var doc = CreateDocument();
        doc.MarkExtracting();

        doc.MarkNeedsReview("Low confidence score");

        Assert.Equal(DocumentStatus.NeedsReview, doc.Status);
        Assert.Equal("Low confidence score", doc.FailureReason);
    }

    [Fact]
    public void ReceivedToFailed_StoresReason()
    {
        var doc = CreateDocument();

        doc.MarkFailed("Corrupt PDF");

        Assert.Equal(DocumentStatus.Failed, doc.Status);
        Assert.Equal("Corrupt PDF", doc.FailureReason);
    }

    [Fact]
    public void InvalidTransition_ExtractedToQueued_ThrowsInvalidOperationException()
    {
        var doc = CreateDocument();
        doc.MarkQueued();
        doc.MarkExtracting();
        doc.MarkExtracted();

        Assert.Throws<InvalidOperationException>(() => doc.MarkQueued());
    }

    [Fact]
    public void InvalidTransition_FailedToExtracted_ThrowsInvalidOperationException()
    {
        var doc = CreateDocument();
        doc.MarkFailed("Poison message");

        Assert.Throws<InvalidOperationException>(() => doc.MarkExtracted());
    }

    [Fact]
    public void InvalidTransition_NeedsReviewToExtracting_ThrowsInvalidOperationException()
    {
        var doc = CreateDocument();
        doc.MarkExtracting();
        doc.MarkNeedsReview("Totals mismatch");

        Assert.Throws<InvalidOperationException>(() => doc.MarkExtracting());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Create_WithNonPositiveSize_ThrowsArgumentOutOfRangeException(long sizeBytes)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Document.Create(
            "tenant-a", "invoice.pdf", "application/pdf", sizeBytes, "blob", new string('a', 64)));
    }
}
