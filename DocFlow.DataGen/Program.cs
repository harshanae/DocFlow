using System.Text.Json;
using System.Text.Json.Serialization;
using DocFlow.DataGen.Services;

var count = args.Length > 0 && int.TryParse(args[0], out var parsed) ? parsed : 30;
var outputDir = args.Length > 1 ? args[1] : Path.Combine(Directory.GetCurrentDirectory(), "output");

Directory.CreateDirectory(outputDir);

var generator = new InvoiceGenerator(seed: 42);
var renderer = new PdfInvoiceRenderer();
var jsonOptions = new JsonSerializerOptions
{
    WriteIndented = true,
    Converters = { new JsonStringEnumConverter() }
};

var invoices = generator.Generate(count, defectRate: 0.15);

foreach (var invoice in invoices)
{
    var baseName = $"inv-{invoice.SequenceId:D4}";
    var jsonPath = Path.Combine(outputDir, $"{baseName}.json");
    var pdfPath = Path.Combine(outputDir, $"{baseName}.pdf");

    await File.WriteAllTextAsync(jsonPath, JsonSerializer.Serialize(invoice, jsonOptions));
    renderer.Render(invoice, pdfPath);
}

var defectCount = invoices.Count(i => i.DefectType != DocFlow.DataGen.Models.InvoiceDefectType.None);
Console.WriteLine($"Generated {invoices.Count} synthetic invoices ({defectCount} with intentional defects) in '{outputDir}'.");
