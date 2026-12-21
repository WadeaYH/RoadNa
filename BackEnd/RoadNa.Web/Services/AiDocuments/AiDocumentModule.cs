using RoadNa.Web.Infrastructure;
using RoadNa.Web.Services.AiDocuments.Extraction;

namespace RoadNa.Web.Services.AiDocuments;

/// <summary>Registers the AI documents feature. To read another kind of file, add one more <see cref="ITextExtractor"/> line.</summary>
public sealed class AiDocumentModule : IFeatureModule
{
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ITextExtractor, PlainTextExtractor>();
        services.AddSingleton<ITextExtractor, HtmlTextExtractor>();
        services.AddSingleton<ITextExtractor, PdfTextExtractor>();
        services.AddSingleton<ITextExtractor, DocxTextExtractor>();
        services.AddSingleton<ITextExtractor, XlsxTextExtractor>();
        services.AddSingleton<ITextExtractor, PptxTextExtractor>();
        services.AddSingleton<IDocumentTextReader, DocumentTextReader>();
        services.AddSingleton<IAiDocumentFileStore, AiDocumentFileStore>();

        // No client-wide limit (the default is 100 s): each call sets its own, and indexing a large file takes minutes.
        services.AddHttpClient<IAiDocumentClient, HttpAiDocumentClient>(http => http.Timeout = Timeout.InfiniteTimeSpan);
        services.AddSingleton<AiDocumentSyncState>();
        services.AddScoped<IAiDocumentSync, AiDocumentSync>();
        services.AddScoped<IAiDocumentService, AiDocumentService>();
        services.AddHostedService<AiDocumentSyncWorker>();
    }
}
