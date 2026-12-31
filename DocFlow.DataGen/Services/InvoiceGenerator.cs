using Bogus;
using DocFlow.DataGen.Models;

namespace DocFlow.DataGen.Services;

public sealed class InvoiceGenerator(int seed = 42)
{
    private static readonly string[] Layouts = ["classic", "modern", "compact"];
    private static readonly string[] ServiceDescriptions =
    [
        "Cloud hosting & infrastructure",
        "Software maintenance retainer",
        "Accounting & bookkeeping advisory",
        "ERP integration consulting",
        "Managed database operations",
        "Security audit & compliance review",
        "SSL certificates & DNS management",
        "Quarterly tax filing support"
    ];

    public IReadOnlyList<SyntheticInvoice> Generate(int count, double defectRate = 0.15)
    {
        Randomizer.Seed = new Random(seed);
        var faker = new Faker("en");
        var results = new List<SyntheticInvoice>(count);

        for (var i = 1; i <= count; i++)
        {
            var isSlovenia = faker.Random.Bool(0.75f);
            var currency = isSlovenia ? "EUR" : "RSD";
            var vatRate = isSlovenia ? 22m : 20m;
            var vatPrefix = isSlovenia ? "SI" : "RS";

            var issueDate = DateOnly.FromDateTime(faker.Date.Recent(90));
            var dueDate = issueDate.AddDays(faker.PickRandom(15, 30, 45));
            var layout = Layouts[(i - 1) % Layouts.Length];

            var lineCount = faker.Random.Int(1, 5);
            var lines = new List<SyntheticLineItem>(lineCount);
            
            for (var lineNo = 1; lineNo <= lineCount; lineNo++)
            {
                var qty = faker.Random.Int(1, 10);
                var unitPrice = Math.Round(faker.Random.Decimal(25m, 800m), 2);
                var net = Math.Round(qty * unitPrice, 2);
                var vat = Math.Round(net * (vatRate / 100m), 2);
                var gross = net + vat;

                lines.Add(new SyntheticLineItem(
                    LineNumber: lineNo,
                    Description: faker.PickRandom(ServiceDescriptions),
                    Quantity: qty,
                    UnitPrice: unitPrice,
                    VatPercentage: vatRate,
                    NetAmount: net,
                    VatAmount: vat,
                    GrossAmount: gross));
            }

            var netTotal = lines.Sum(l => l.NetAmount);
            var vatTotal = lines.Sum(l => l.VatAmount);
            var grossTotal = netTotal + vatTotal;

            var invoice = new SyntheticInvoice(
                SequenceId: i,
                VendorName: $"{faker.Company.CompanyName()} d.o.o.",
                VendorAddress: $"{faker.Address.StreetAddress()}, {faker.Address.ZipCode()} {faker.Address.City()}",
                VatId: $"{vatPrefix}{faker.Random.Number(10000000, 99999999)}",
                InvoiceNumber: $"INV-{issueDate.Year}-{i:D4}",
                IssueDate: issueDate,
                DueDate: dueDate,
                Currency: currency,
                NetTotal: netTotal,
                VatTotal: vatTotal,
                GrossTotal: grossTotal,
                Lines: lines,
                Layout: layout);

            if (i > 1 && faker.Random.Double() < defectRate)
            {
                invoice = ApplyDefect(invoice, results[0], faker);
            }

            results.Add(invoice);
        }

        return results;
    }

    private static SyntheticInvoice ApplyDefect(SyntheticInvoice invoice, SyntheticInvoice firstInvoice, Faker faker)
    {
        var defect = faker.PickRandom(
            InvoiceDefectType.WrongTotals,
            InvoiceDefectType.MissingVatId,
            InvoiceDefectType.DueDateBeforeIssueDate,
            InvoiceDefectType.DuplicateInvoiceNumber);

        return defect switch
        {
            InvoiceDefectType.WrongTotals => invoice with
            {
                GrossTotal = invoice.GrossTotal + Math.Round(faker.Random.Decimal(1m, 50m), 2),
                DefectType = defect
            },
            InvoiceDefectType.MissingVatId => invoice with
            {
                VatId = null,
                DefectType = defect
            },
            InvoiceDefectType.DueDateBeforeIssueDate => invoice with
            {
                DueDate = invoice.IssueDate.AddDays(-7),
                DefectType = defect
            },
            InvoiceDefectType.DuplicateInvoiceNumber => invoice with
            {
                VendorName = firstInvoice.VendorName,
                VatId = firstInvoice.VatId,
                InvoiceNumber = firstInvoice.InvoiceNumber,
                DefectType = defect
            },
            _ => invoice
        };
    }
}