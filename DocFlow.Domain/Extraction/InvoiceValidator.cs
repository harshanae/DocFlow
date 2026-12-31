namespace DocFlow.Domain.Extraction
{
    public static class InvoiceValidator
    {
        public const decimal MinConfidence = 0.85m;

        public static IReadOnlyList<string> Validate(ExtractedInvoice invoice)
        {
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(invoice.VendorName)) 
                errors.Add("Missing vendor name.");

            if (string.IsNullOrWhiteSpace(invoice.InvoiceNumber))
                errors.Add("Missing invoice number.");

            if (invoice.DueDate < invoice.IssueDate)
                errors.Add("Due date cannot be earlier than issue date.");

            if (Math.Abs((invoice.NetTotal + invoice.VatTotal) - invoice.GrossTotal) > 0.01m)
                errors.Add($"Totals mismatch: net ({invoice.NetTotal}) + VAT ({invoice.VatTotal}) != gross ({invoice.GrossTotal}).");

            if (invoice.ConfidenceScore < MinConfidence)
                errors.Add($"Low confidence score: {invoice.ConfidenceScore:F2} (< {MinConfidence:F2}).");

            return errors;
        } 
    }
}