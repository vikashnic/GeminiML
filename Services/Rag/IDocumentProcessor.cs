namespace MiniAIAssistant.Web.Services.Rag;

public interface IDocumentProcessor
{
    List<string> SplitIntoChunks(
        string text,
        int chunkSize = 1000,
        int overlap = 150);
}