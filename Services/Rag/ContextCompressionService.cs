using MiniAIAssistant.Web.Models;

namespace MiniAIAssistant.Web.Services.Rag;

public class ContextCompressionService : IContextCompressionService
{
    private readonly IGeminiService _geminiService;

    public ContextCompressionService(IGeminiService geminiService)
    {
        _geminiService = geminiService;
    }

    public Task<string> CompressContextAsync(
        string question,
        List<DocumentSearchResult> searchResults)
    {
        return _geminiService.CompressContextAsync(
            question,
            searchResults);
    }
}