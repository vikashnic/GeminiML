using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MiniAIAssistant.Web.Models;
using MiniAIAssistant.Web.Services;
using Microsoft.EntityFrameworkCore;
using MiniAIAssistant.Web.Data;
using MiniAIAssistant.Web.Services.Rag;
using System.Text.Json;

namespace MiniAIAssistant.Web.Controllers;

public class ChatController : Controller
{
    private readonly IGeminiService _geminiService;
    private readonly ApplicationDbContext _db;
    private readonly ISemanticSearchService _ragSearchService;

    private readonly IRerankingService _rerankingService;
    private readonly IQueryRewritingService _queryRewritingService;
    private readonly IContextCompressionService _contextCompressionService;

    private const int MaxInputTokens = 8000;
    private const int SummaryTriggerMessageCount = 12;
    private const int RecentMessageCount = 6;

    public ChatController(IGeminiService geminiService, ApplicationDbContext db,
    ISemanticSearchService ragSearchService, IRerankingService rerankingService,
    IQueryRewritingService queryRewritingService, IContextCompressionService contextCompressionService)
    {
        _geminiService = geminiService;
        _db = db;
        _ragSearchService = ragSearchService;
        _rerankingService = rerankingService;
        _queryRewritingService = queryRewritingService;
        _contextCompressionService = contextCompressionService;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }


    // 1. Create a new conversation in SQLite
    [HttpPost("/Chat/Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create()
    {
        var chat = new Chat
        {
            Title = "New chat",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Chats.Add(chat);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            id = chat.Id,
            title = chat.Title
        });
    }

    // 2. Load all previous conversations
    [HttpGet("/Chat/List")]
    public async Task<IActionResult> List()
    {
        var chats = await _db.Chats
            .AsNoTracking()
            .OrderByDescending(c => c.UpdatedAt)
            .Select(c => new
            {
                id = c.Id,
                title = c.Title,
                updatedAt = c.UpdatedAt
            })
            .ToListAsync();

        return Ok(chats);
    }

    // 3. Load one conversation and its messages
    [HttpGet("/Chat/{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var chat = await _db.Chats
            .AsNoTracking()
            .Include(c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (chat == null)
            return NotFound(new { message = "Conversation not found." });

        return Ok(new
        {
            id = chat.Id,
            title = chat.Title,
            messages = chat.Messages
                .OrderBy(m => m.CreatedAt)
                .ThenBy(m => m.Id)
                .Select(m => new
                {
                    role = m.Role,
                    text = m.Content,
                    createdAt = m.CreatedAt,

                    promptTokens = m.PromptTokenCount,
                    outputTokens = m.CandidatesTokenCount,
                    thoughtsTokens = m.ThoughtsTokenCount,
                    totalTokens = m.TotalTokenCount,
                    
                    sources = m.Role == "assistant" &&
                        !string.IsNullOrWhiteSpace(m.SourcesJson)
                    ? JsonSerializer.Deserialize<object[]>(m.SourcesJson)
                    : Array.Empty<object>()
                })
        });
    }

    // 4. Save user message, send full DB history to Gemini,
    //    then save Gemini's response.
    [HttpPost("/Chat/{id:int}/Send")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(int id, [FromBody] SendMessageRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest(new { reply = "Please enter a message." });
        }

        var chat = await _db.Chats
                .Include(c => c.Messages)
                .FirstOrDefaultAsync(c => c.Id == id);

        if (chat == null)
            return NotFound(new { reply = "Conversation not found." });
        var userMessage = new ChatMessageEntity
        {
            ChatId = chat.Id,
            Role = "user",
            Content = request.Message.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _db.ChatMessages.Add(userMessage);

        // Generate the title from the first user message.
        if (!chat.Messages.Any(m => m.Role == "user"))
        {
            var title = request.Message.Trim();
            chat.Title = title.Length > 45
                ? title[..45] + "..."
                : title;
        }

        chat.UpdatedAt = DateTime.UtcNow;

        // Persist the user's message before calling Gemini.
        await _db.SaveChangesAsync();

        try
        {
            // Load complete conversation from SQLite.
            var allMessages = await _db.ChatMessages
                .Where(m => m.ChatId == id)
                .OrderBy(m => m.CreatedAt)
                .ThenBy(m => m.Id)
                .ToListAsync();

            // Update conversation summary.
            try
            {
                await UpdateConversationSummaryAsync(chat, allMessages);
            }
            catch (HttpRequestException ex)
            {
                Console.Error.WriteLine(
                    ex.ToString()
                );
            }

            // Only send messages not already incorporated into the summary.
            var recentMessages = allMessages
                .Where(m =>
                    !chat.SummaryThroughMessageId.HasValue ||
                    m.Id > chat.SummaryThroughMessageId.Value)
                .Select(m => new ChatMessage
                {
                    Role = m.Role,
                    Text = m.Content
                })
                .ToList();

            // Apply token budget to recent messages plus summary.
            recentMessages = await FitHistoryToTokenBudgetAsync(
                recentMessages,
                chat.ConversationSummary);

            // Retrieve relevant context from RAG search using normal Search.
            //var searchResults  = await _ragSearchService.SearchAsync(request.Message, 5);
            
            // Retrieve relevant context from RAG search using hybrid search.
            //var searchResults  = await _ragSearchService.HybridSearchAsync(request.Message, 5);
            
            //ReRanking is used to rerank the results from the hybrid search using Gemini's capabilities.
            // Stage 1: Retrieve candidates using semantic + BM25 search.
            // var candidates = await _ragSearchService.HybridSearchAsync(
            //     request.Message, 10);

            // // Stage 2: Rerank candidates using Gemini.
            // var searchResults = await _rerankingService.RerankAsync(
            //     request.Message, candidates, 5);

            // Stage 1: Rewrite the user's question using conversation history.
            var rewrittenQuery = await _queryRewritingService.RewriteQueryAsync(
                request.Message,
                recentMessages);

            // Stage 2: Retrieve candidates using the rewritten query.
            var candidates = await _ragSearchService.HybridSearchAsync(
                rewrittenQuery, 10);

            // Stage 3: Rerank candidates using the rewritten query.
            var searchResults = await _rerankingService.RerankAsync(
                rewrittenQuery, candidates, 5);

            // // Stage 4: Build retrieved context using the reranked results.
            // var retrievedContext = string.Join("\n\n",
            //     searchResults.Select((result, index) => $"""
            //         [Source {index + 1}]
            //         File: {result.FileName}
            //         Chunk: {result.ChunkIndex}
            //         Similarity: {result.Similarity:F4}

            //         Content:
            //         {result.Content}
            //         """));

            var retrievedContext = await _contextCompressionService.CompressContextAsync(
                    request.Message, searchResults);

            /* var retrievedContext = string.Join(
                                    "\n\n",
                                    searchResults.Select((result, index) => $"""
                                        [Source {index + 1}]
                                        File: {result.FileName}
                                        Chunk: {result.ChunkIndex}
                                        Similarity: {result.Similarity:F4}

                                        Content:
                                        {result.Content}
                                        """)); */

            // Generate response using both types of memory.
            var geminiResponse = await _geminiService.GetResponseAsync(
                recentMessages,
                chat.ConversationSummary,
                retrievedContext);

            // Save Gemini's response.
            var reply = geminiResponse.Text;
            var assistantMessage = new ChatMessageEntity
            {
                ChatId = chat.Id,
                Role = "assistant",
                Content = reply,
                CreatedAt = DateTime.UtcNow,

                PromptTokenCount = geminiResponse.PromptTokenCount,
                CandidatesTokenCount = geminiResponse.CandidatesTokenCount,
                ThoughtsTokenCount = geminiResponse.ThoughtsTokenCount,
                TotalTokenCount = geminiResponse.TotalTokenCount,

                SourcesJson = JsonSerializer.Serialize(
                    searchResults.Select(r => new
                    {
                        fileName = r.FileName,
                        chunkIndex = r.ChunkIndex,
                        similarity = Math.Round(r.Similarity, 4)
                    })
                )
            };

            _db.ChatMessages.Add(assistantMessage);
            chat.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            return Ok(new
            {
                chatId = chat.Id,
                title = chat.Title,
                reply = reply,

                usage = new
                {
                    promptTokens = geminiResponse.PromptTokenCount,
                    outputTokens = geminiResponse.CandidatesTokenCount,
                    thoughtsTokens = geminiResponse.ThoughtsTokenCount,
                    totalTokens = geminiResponse.TotalTokenCount
                },

                sources = searchResults.Select(r => new
                {
                    fileName = r.FileName,
                    chunkIndex = r.ChunkIndex,
                    similarity = Math.Round(r.Similarity, 4)
                })
            });

            // var reply = await _geminiService.GetResponseAsync(request.Messages);
            // return Ok(new { reply });
        }
        catch (Exception ex)
        {
            // Log the detailed error on the server, not in the browser.
            Console.Error.WriteLine(ex.ToString());
            // User's message remains saved so it isn't lost.
            return StatusCode(502, new
            {
                reply = "Gemini could not process this message. " +
                        "Your message has been saved. Please try again.",
                error = ex.Message
            });
        }
    }

    // 5. Rename an existing conversation.
    [HttpPost("/Chat/{id:int}/Rename")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Rename(
        int id,
        [FromBody] RenameChatRequest request)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.Title))
        {
            return BadRequest(new
            {
                message = "Please enter a conversation title."
            });
        }

        var chat = await _db.Chats.FindAsync(id);

        if (chat == null)
        {
            return NotFound(new
            {
                message = "Conversation not found."
            });
        }

        chat.Title = request.Title.Trim();
        chat.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return Ok(new
        {
            id = chat.Id,
            title = chat.Title
        });
    }

    // 6.Delete a conversation and its messages.
    [HttpPost("/Chat/{id:int}/Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var chat = await _db.Chats.FindAsync(id);

        if (chat == null)
        {
            return NotFound(new
            {
                message = "Conversation not found."
            });
        }

        _db.Chats.Remove(chat);

        // Messages are deleted automatically because the
        // relationship is configured with cascade delete.
        await _db.SaveChangesAsync();

        return Ok(new
        {
            success = true,
            id = id
        });
    }

    [HttpGet("/Chat/{id:int}/TokenCount")]
    public async Task<IActionResult> TokenCount(int id)
    {
        var messages = await _db.ChatMessages
            .AsNoTracking()
            .Where(m => m.ChatId == id)
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .Select(m => new ChatMessage
            {
                Role = m.Role,
                Text = m.Content
            })
            .ToListAsync();

        var count = await _geminiService.CountTokensAsync(messages);

        return Ok(new
        {
            chatId = id,
            messageCount = messages.Count,
            totalTokens = count
        });
    }


    private async Task<List<ChatMessage>> FitHistoryToTokenBudgetAsync(
        List<ChatMessage> history, string? conversationSummary)
    {
        if (history.Count == 0)
            return history;

        // Get the actual token count from Gemini.
        int tokenCount = await _geminiService.CountTokensAsync(history, conversationSummary);

        while (tokenCount > MaxInputTokens)
        {
            // Find the oldest user message.
            int userIndex = history.FindIndex(
                m => m.Role == "user");

            if (userIndex < 0)
                break;

            // Find its corresponding assistant response.
            int assistantIndex = history.FindIndex(
                userIndex + 1,
                m => m.Role == "assistant");

            // Never remove the latest message or an incomplete turn.
            if (assistantIndex < 0 ||
                assistantIndex >= history.Count - 1)
            {
                break;
            }

            // Remove the oldest complete conversation turn.
            history.RemoveRange(
                userIndex,
                assistantIndex - userIndex + 1);

            // Recalculate tokens after trimming.
            tokenCount = await _geminiService.CountTokensAsync(history);
        }

        if (tokenCount > MaxInputTokens)
        {
            throw new InvalidOperationException(
                "The latest message exceeds the available context budget. " +
                "Please shorten your message.");
        }

        return history;
    }

    private async Task UpdateConversationSummaryAsyncOld(
    Chat chat,
    List<ChatMessageEntity> allMessages)
    {
        if (allMessages.Count <= SummaryTriggerMessageCount)
            return;

        // Keep the latest six messages outside the summary.
        int olderMessageCount = allMessages.Count - RecentMessageCount;
        // Do not split a user/assistant conversation turn.
        // The summary should end with a completed assistant response.
        while (olderMessageCount > 0 &&
               allMessages[olderMessageCount - 1].Role != "assistant")
        {
            olderMessageCount--;
        }

        var messagesToSummarize = allMessages
            .Take(olderMessageCount)
            .Where(m =>
                !chat.SummaryThroughMessageId.HasValue ||
                m.Id > chat.SummaryThroughMessageId.Value)
            .ToList();

        if (messagesToSummarize.Count == 0)
            return;

        var summaryInput = messagesToSummarize
            .Select(m => new ChatMessage
            {
                Role = m.Role,
                Text = m.Content
            })
            .ToList();

        // Combine previous summary with newly eligible messages.
        var updatedSummary = await _geminiService.SummarizeConversationAsync(
            chat.ConversationSummary,
            summaryInput);

        if (string.IsNullOrWhiteSpace(updatedSummary))
            throw new InvalidOperationException(
                "Conversation summary was empty.");

        chat.ConversationSummary = updatedSummary;

        // Track the last message incorporated into the summary.
        chat.SummaryThroughMessageId = messagesToSummarize.Last().Id;

        chat.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
    }

    [HttpPost("Chat/CountTokens")]
    public async Task<IActionResult> CountTokens(
        [FromBody] TokenCountRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return BadRequest(new
            {
                error = "Please enter some text."
            });
        }

        if (request.Text.Length > 20000)
        {
            return BadRequest(new
            {
                error = "Text cannot exceed 20,000 characters."
            });
        }

        var messages = new List<ChatMessage>
        {
            new ChatMessage
            {
                Role = "user",
                Text = request.Text
            }
        };

        var tokenCount = await _geminiService.CountTokensAsync(messages);

        return Ok(new
        {
            textLength = request.Text.Length,
            wordCount = request.Text
                .Split(
                    (char[]?)null,
                    StringSplitOptions.RemoveEmptyEntries
                ).Length,
            tokenCount = tokenCount
        });
    }


    // Token Lab
    [HttpGet]
    public IActionResult TokenLab()
    {
        return View();
    }


    private async Task<List<ChatMessageEntity>> FitHistoryToTokenBudgetAsync(
        List<ChatMessageEntity> messages,
        string? conversationSummary)
    {
        var recentMessages = messages.ToList();

        while (recentMessages.Count > 1)
        {
            var tokenMessages = recentMessages.Select(m => new ChatMessage
            {
                Role = m.Role,
                Text = m.Content
            }).ToList();

            int tokenCount = await _geminiService.CountTokensAsync(
                tokenMessages,
                conversationSummary
            );

            if (tokenCount <= MaxInputTokens)
            {
                return recentMessages;
            }

            // Remove the oldest complete conversation turn.
            int removeCount = 0;

            while (removeCount < recentMessages.Count &&
                recentMessages[removeCount].Role != "assistant")
            {
                removeCount++;
            }

            if (removeCount < recentMessages.Count)
            {
                removeCount++;
            }

            if (removeCount == 0)
                break;

            recentMessages.RemoveRange(0, removeCount);
        }

        // Check whether the remaining message fits.
        if (recentMessages.Count > 0)
        {
            var remainingMessages = recentMessages.Select(m => new ChatMessage
            {
                Role = m.Role,
                Text = m.Content
            }).ToList();

            int finalTokenCount = await _geminiService.CountTokensAsync(
                remainingMessages,
                conversationSummary
            );

            if (finalTokenCount > MaxInputTokens)
            {
                throw new InvalidOperationException(
                    "The latest message exceeds the configured token budget."
                );
            }
        }

        return recentMessages;
    }

    private async Task UpdateConversationSummaryAsync(
        Chat chat,
        List<ChatMessageEntity> allMessages)
    {
        if (allMessages.Count <= SummaryTriggerMessageCount)
            return;

        int olderMessageCount = allMessages.Count - RecentMessageCount;

        // Ensure that we summarize complete user-assistant turns.
        while (olderMessageCount > 0 &&
            allMessages[olderMessageCount - 1].Role != "assistant")
        {
            olderMessageCount--;
        }

        var messagesToSummarize = allMessages
            .Take(olderMessageCount)
            .Where(m =>
                !chat.SummaryThroughMessageId.HasValue ||
                m.Id > chat.SummaryThroughMessageId.Value)
            .ToList();

        if (messagesToSummarize.Count == 0)
            return;

        var summaryInput = messagesToSummarize.Select(m => new ChatMessage
        {
            Role = m.Role,
            Text = m.Content
        }).ToList();

        var updatedSummary = await _geminiService.SummarizeConversationAsync(
            chat.ConversationSummary,
            summaryInput
        );

        if (string.IsNullOrWhiteSpace(updatedSummary))
        {
            throw new InvalidOperationException(
                "Gemini returned an empty conversation summary."
            );
        }

        chat.ConversationSummary = updatedSummary;

        chat.SummaryThroughMessageId =
            messagesToSummarize.Last().Id;

        chat.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
    }


}

public class SendMessageRequest
{
    public string Message { get; set; } = string.Empty;
}

// Request model for renaming.
public class RenameChatRequest
{
    public string Title { get; set; } = string.Empty;
}

public class TokenCountRequest
{
    public string Text { get; set; } = string.Empty;
}