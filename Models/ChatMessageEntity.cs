namespace MiniAIAssistant.Web.Models;

public class ChatMessageEntity
{
    public int Id { get; set; }

    public int ChatId { get; set; }

    public Chat? Chat { get; set; }

    public string Role { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int? PromptTokenCount { get; set; }

    public int? CandidatesTokenCount { get; set; }

    public int? ThoughtsTokenCount { get; set; }

    public int? TotalTokenCount { get; set; }
    public string? SourcesJson { get; set; }
}