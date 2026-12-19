using DocFlow.Domain.Abstractions;
using DocFlow.Domain.Extraction;
using Microsoft.Extensions.Logging;

namespace DocFlow.Infrastructure.Extraction;

public sealed class MockExtractor(ILogger<MockExtractor> logger) : IExtractor
{
    public Task<ExtractedInvoice> ExtractAsync(
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("MockExtractor simulating extraction for content type {ContentType}.", contentType);

        var issueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-7));
        var dueDate = issueDate.AddDays(30);

        IReadOnlyList<ExtractedLineItem> lines =
        [
            new ExtractedLineItem(
                LineNumber: 1,
                InvoiceId: 1,
                CreditAccountNumber: "2200",
                CreditAmount: 122.00m,
                DebitAccountNumber: "4000",
                DebitAmount: 100.00m,
                VatPercentage: 22.00m,
                Description: "Cloud hosting services (Mock)",
                ConfidenceScore: 0.98m)
        ];

        var invoice = new ExtractedInvoice(
            InvoiceId: 1,
            VendorName: "Koper Cloud d.o.o.",
            InvoiceNumber: $"INV-{issueDate.Year}-0001",
            IssueDate: issueDate,
            DueDate: dueDate,
            Currency: "EUR",
            GrossTotal: 122.00m,
            NetTotal: 100.00m,
            VatTotal: 22.00m,
            Lines: lines,
            ConfidenceScore: 0.97m);

        return Task.FromResult(invoice);
    }
}
