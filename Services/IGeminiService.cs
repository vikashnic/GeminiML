namespace MiniAIAssistant.Web.Services;
using MiniAIAssistant.Web.Models;
public interface IGeminiService
{
    Task<GeminiResponse> GetResponseAsync(List<ChatMessage> messages, 
    string? conversationSummary = null, string? retrievedContext = null);

    Task<int> CountTokensAsync(List<ChatMessage> messages, string? conversationSummary = null);

    Task<string> SummarizeConversationAsync(string? existingSummary, List<ChatMessage> messages);

    Task<string> RewriteQueryAsync(
    string question,
    List<ChatMessage> conversationHistory);

    Task<string> CompressContextAsync(
    string question,
    List<DocumentSearchResult> searchResults);
}