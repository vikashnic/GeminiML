
using MiniAIAssistant.Web.Models;

namespace MiniAIAssistant.Web.Services.Rag;

public interface ISemanticSearchService
{
    Task<List<DocumentSearchResult>> SearchAsync(
        string question,
        int topK = 3);
}
