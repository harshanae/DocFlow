using DocFlow.Domain.Extraction;

namespace DocFlow.Domain.Abstractions
{
    public interface IExtractor
    {
        Task<ExtractedInvoice> ExtractAsync(Stream content, string contentType, CancellationToken cancellationToken);
    }
}