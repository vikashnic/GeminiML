using MiniAIAssistant.Web.Models;

namespace MiniAIAssistant.Web.Services.Rag;

public interface IContextCompressionService
{
    Task<string> CompressContextAsync(
        string question,
        List<DocumentSearchResult> searchResults);
}