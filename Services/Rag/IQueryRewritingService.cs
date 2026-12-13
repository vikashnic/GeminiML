namespace MiniAIAssistant.Web.Services.Rag;
using MiniAIAssistant.Web.Models;

public interface IQueryRewritingService
{
    Task<string> RewriteQueryAsync(
        string question,
        List<ChatMessage> conversationHistory);
}