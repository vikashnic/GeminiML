
using MiniAIAssistant.Web.Models;

namespace MiniAIAssistant.Web.Services.Rag;

public interface ISemanticSearchService
{
    Task<List<DocumentSearchResult>> SearchAsync(string question, int topK = 3);

    Task<List<DocumentSearchResult>> KeywordSearchAsync(string question, int topK = 10);    

    Task<List<DocumentSearchResult>> HybridSearchAsync(
    string question,
    int topK = 5);

    Task<List<DocumentSearchResult>> Bm25SearchAsync(
    string question,
    int topK = 10);
}
