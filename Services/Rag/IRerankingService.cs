using MiniAIAssistant.Web.Models;

namespace MiniAIAssistant.Web.Services.Rag;

public interface IRerankingService
{
    Task<List<DocumentSearchResult>> RerankAsync(
        string question,
        List<DocumentSearchResult> candidates,
        int topK = 5);
}