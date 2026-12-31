using DocFlow.DataGen.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DocFlow.DataGen.Services;

public sealed class PdfInvoiceRenderer
{
    static PdfInvoiceRenderer()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public void Render(SyntheticInvoice invoice, string outputPath)
    {
        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(invoice.Layout == "compact" ? 28 : 40);
                page.DefaultTextStyle(x => x.FontSize(invoice.Layout == "compact" ? 9 : 10));

                switch (invoice.Layout)
                {
                    case "modern":
                        RenderModern(page, invoice);
                        break;
                    case "compact":
                        RenderCompact(page, invoice);
                        break;
                    default:
                        RenderClassic(page, invoice);
                        break;
                }

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span($"Generated synthetic invoice ({invoice.Layout} layout) · Page ").FontSize(8).FontColor(Colors.Grey.Darken1);
                    text.CurrentPageNumber().FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf(outputPath);
    }

    private static void RenderClassic(PageDescriptor page, SyntheticInvoice invoice)
    {
        page.Header().Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem().Column(left =>
                {
                    left.Item().Text(invoice.VendorName).Bold().FontSize(18);
                    left.Item().Text(invoice.VendorAddress).FontColor(Colors.Grey.Darken2);
                    
                    if (!string.IsNullOrWhiteSpace(invoice.VatId))
                        left.Item().Text($"VAT ID: {invoice.VatId}");
                });

                row.ConstantItem(180).AlignRight().Column(right =>
                {
                    right.Item().Text("INVOICE").Bold().FontSize(22).FontColor(Colors.Grey.Darken3);
                    right.Item().Text($"No: {invoice.InvoiceNumber}").Bold();
                    right.Item().Text($"Issued: {invoice.IssueDate:yyyy-MM-dd}");
                    right.Item().Text($"Due: {invoice.DueDate:yyyy-MM-dd}");
                });
            });

            col.Item().PaddingTop(10).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
        });

        page.Content().PaddingVertical(20).Column(col =>
        {
            col.Spacing(16);
            col.Item().Element(c => RenderLineItemsTable(c, invoice, Colors.Grey.Lighten3));
            col.Item().AlignRight().Element(c => RenderTotalsBox(c, invoice, Colors.Grey.Lighten4));
        });
    }

    private static void RenderModern(PageDescriptor page, SyntheticInvoice invoice)
    {
        page.Header().Background(Colors.Blue.Darken3).Padding(18).Row(row =>
        {
            row.RelativeItem().Column(left =>
            {
                left.Item().Text(invoice.VendorName).Bold().FontSize(18).FontColor(Colors.White);
                left.Item().Text(invoice.VendorAddress).FontColor(Colors.Grey.Lighten3);
                if (!string.IsNullOrWhiteSpace(invoice.VatId))
                    left.Item().Text($"VAT: {invoice.VatId}").FontColor(Colors.Grey.Lighten3);
            });

            row.ConstantItem(180).AlignRight().Column(right =>
            {
                right.Item().Text(invoice.InvoiceNumber).Bold().FontSize(16).FontColor(Colors.White);
                right.Item().Text($"Issue Date: {invoice.IssueDate:dd.MM.yyyy}").FontColor(Colors.Grey.Lighten3);
                right.Item().Text($"Due Date: {invoice.DueDate:dd.MM.yyyy}").FontColor(Colors.Grey.Lighten3);
            });
        });

        page.Content().PaddingVertical(20).Column(col =>
        {
            col.Spacing(18);
            col.Item().Text($"Amount Due: {invoice.GrossTotal:N2} {invoice.Currency}")
                .Bold().FontSize(14).FontColor(Colors.Blue.Darken3);
            col.Item().Element(c => RenderLineItemsTable(c, invoice, Colors.Blue.Lighten5));
            col.Item().AlignRight().Element(c => RenderTotalsBox(c, invoice, Colors.Blue.Lighten5));
        });
    }

    private static void RenderCompact(PageDescriptor page, SyntheticInvoice invoice)
    {
        page.Header().Row(row =>
        {
            row.RelativeItem().Text($"{invoice.VendorName} | {invoice.VendorAddress}" +
                (string.IsNullOrWhiteSpace(invoice.VatId) ? "" : $" | VAT: {invoice.VatId}"))
                .Bold().FontSize(10);
            row.ConstantItem(160).AlignRight().Text($"{invoice.InvoiceNumber}").Bold().FontSize(11);
        });

        page.Content().PaddingVertical(12).Column(col =>
        {
            col.Spacing(10);
            col.Item().Background(Colors.Grey.Lighten4).Padding(8).Row(r =>
            {
                r.RelativeItem().Text($"Issue Date: {invoice.IssueDate:yyyy-MM-dd}");
                r.RelativeItem().Text($"Due Date: {invoice.DueDate:yyyy-MM-dd}");
                r.RelativeItem().AlignRight().Text($"Currency: {invoice.Currency}").Bold();
            });
            col.Item().Element(c => RenderLineItemsTable(c, invoice, Colors.Grey.Lighten2));
            col.Item().AlignRight().Element(c => RenderTotalsBox(c, invoice, Colors.White));
        });
    }

    private static void RenderLineItemsTable(IContainer container, SyntheticInvoice invoice, string headerBg)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(28);
                columns.RelativeColumn(4);
                columns.ConstantColumn(45);
                columns.ConstantColumn(70);
                columns.ConstantColumn(45);
                columns.ConstantColumn(75);
            });

            table.Header(header =>
            {
                header.Cell().Background(headerBg).Padding(5).Text("#").Bold();
                header.Cell().Background(headerBg).Padding(5).Text("Description").Bold();
                header.Cell().Background(headerBg).Padding(5).AlignRight().Text("Qty").Bold();
                header.Cell().Background(headerBg).Padding(5).AlignRight().Text("Unit").Bold();
                header.Cell().Background(headerBg).Padding(5).AlignRight().Text("VAT %").Bold();
                header.Cell().Background(headerBg).Padding(5).AlignRight().Text("Net").Bold();
            });

            foreach (var line in invoice.Lines)
            {
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(line.LineNumber.ToString());
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(line.Description);
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignRight().Text(line.Quantity.ToString("0.##"));
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignRight().Text(line.UnitPrice.ToString("N2"));
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignRight().Text($"{line.VatPercentage:0}%");
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignRight().Text(line.NetAmount.ToString("N2"));
            }
        });
    }

    private static void RenderTotalsBox(IContainer container, SyntheticInvoice invoice, string bg)
    {
        container.Width(220).Background(bg).Padding(10).Column(col =>
        {
            col.Spacing(4);
            col.Item().Row(r =>
            {
                r.RelativeItem().Text("Net Total:");
                r.ConstantItem(100).AlignRight().Text($"{invoice.NetTotal:N2} {invoice.Currency}");
            });
            col.Item().Row(r =>
            {
                r.RelativeItem().Text("VAT Total:");
                r.ConstantItem(100).AlignRight().Text($"{invoice.VatTotal:N2} {invoice.Currency}");
            });
            col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Darken1);
            col.Item().Row(r =>
            {
                r.RelativeItem().Text("Gross Total:").Bold().FontSize(11);
                r.ConstantItem(100).AlignRight().Text($"{invoice.GrossTotal:N2} {invoice.Currency}").Bold().FontSize(11);
            });
        });
    }
}