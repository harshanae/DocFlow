namespace DocFlow.Domain.Extraction
{
    public record ExtractedInvoice(int InvoiceId, 
        string VendorName,
        string InvoiceNumber,
        DateOnly IssueDate,
        DateOnly DueDate,
        string Currency,
        decimal GrossTotal,
        decimal NetTotal,
        decimal VatTotal,
        IReadOnlyList<ExtractedLineItem> Lines,
        decimal ConfidenceScore
        );

    public record ExtractedLineItem(
        int LineNumber, 
        int InvoiceId, 
        string CreditAccountNumber, 
        decimal CreditAmount, 
        string DebitAccountNumber, 
        decimal DebitAmount, 
        decimal VatPercentage, 
        string Description, 
        decimal ConfidenceScore
        );
}
