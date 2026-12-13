
using MiniAIAssistant.Web.Models;

namespace MiniAIAssistant.Web.Services.Rag;

public class QueryRewritingService : IQueryRewritingService
{
    private readonly IGeminiService _geminiService;
    private readonly ILogger<QueryRewritingService> _logger;

    public QueryRewritingService(
        IGeminiService geminiService,
        ILogger<QueryRewritingService> logger)
    {
        _geminiService = geminiService;
        _logger = logger;
    }

    public async Task<string> RewriteQueryAsync(
        string question,
        List<ChatMessage> conversationHistory)
    {
        if (string.IsNullOrWhiteSpace(question))
            return question;

        try
        {
            return await _geminiService.RewriteQueryAsync(
                question,
                conversationHistory);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Query rewriting failed. Using original question.");

            return question;
        }
    }
}
