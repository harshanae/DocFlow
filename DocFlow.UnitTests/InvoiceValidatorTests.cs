using DocFlow.Domain.Extraction;

namespace DocFlow.UnitTests;

public sealed class InvoiceValidatorTests
{
    private static ExtractedInvoice CreateValidInvoice() => new(
        InvoiceId: 1,
        VendorName: "Koper Cloud d.o.o.",
        InvoiceNumber: "INV-2026-0001",
        IssueDate: new DateOnly(2026, 12, 1),
        DueDate: new DateOnly(2026, 12, 31),
        Currency: "EUR",
        GrossTotal: 122.00m,
        NetTotal: 100.00m,
        VatTotal: 22.00m,
        Lines: [],
        ConfidenceScore: 0.95m);

    [Fact]
    public void Validate_ValidInvoice_ReturnsNoErrors()
    {
        var errors = InvoiceValidator.Validate(CreateValidInvoice());

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_TotalsWithinOneCentRounding_ReturnsNoErrors()
    {
        var invoice = CreateValidInvoice() with { GrossTotal = 122.01m };

        var errors = InvoiceValidator.Validate(invoice);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_TotalsMismatch_ReturnsError()
    {
        var invoice = CreateValidInvoice() with { GrossTotal = 150.00m };

        var errors = InvoiceValidator.Validate(invoice);

        Assert.Contains(errors, e => e.Contains("Totals mismatch", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Validate_DueDateBeforeIssueDate_ReturnsError()
    {
        var invoice = CreateValidInvoice() with { DueDate = new DateOnly(2026, 11, 20) };

        var errors = InvoiceValidator.Validate(invoice);

        Assert.Contains(errors, e => e.Contains("Due date", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Validate_MissingVendorNameAndInvoiceNumber_ReturnsBothErrors()
    {
        var invoice = CreateValidInvoice() with { VendorName = "  ", InvoiceNumber = "" };

        var errors = InvoiceValidator.Validate(invoice);

        Assert.Contains(errors, e => e.Contains("vendor name", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("invoice number", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Validate_LowConfidence_ReturnsError()
    {
        var invoice = CreateValidInvoice() with { ConfidenceScore = 0.70m };

        var errors = InvoiceValidator.Validate(invoice);

        Assert.Contains(errors, e => e.Contains("confidence", StringComparison.OrdinalIgnoreCase));
    }
}
