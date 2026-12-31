namespace DocFlow.DataGen.Models;

public enum InvoiceDefectType
{
    None = 0,
    WrongTotals = 1,
    MissingVatId = 2,
    DueDateBeforeIssueDate = 3,
    DuplicateInvoiceNumber = 4
}

public sealed record SyntheticLineItem(
    int LineNumber,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal VatPercentage,
    decimal NetAmount,
    decimal VatAmount,
    decimal GrossAmount);

public sealed record SyntheticInvoice(
    int SequenceId,
    string VendorName,
    string VendorAddress,
    string? VatId,
    string InvoiceNumber,
    DateOnly IssueDate,
    DateOnly DueDate,
    string Currency,
    decimal NetTotal,
    decimal VatTotal,
    decimal GrossTotal,
    IReadOnlyList<SyntheticLineItem> Lines,
    string Layout,
    InvoiceDefectType DefectType = InvoiceDefectType.None);
