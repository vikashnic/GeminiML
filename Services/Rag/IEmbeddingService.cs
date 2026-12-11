
namespace MiniAIAssistant.Web.Services.Rag;

public interface IEmbeddingService
{
    Task<float[]> GenerateEmbeddingAsync(string text, string taskType = "RETRIEVAL_DOCUMENT");
}
