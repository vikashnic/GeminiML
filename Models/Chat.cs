namespace MiniAIAssistant.Web.Models;

public class Chat
{
    public int Id { get; set; }

    public string Title { get; set; } = "New chat";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ChatMessageEntity> Messages { get; set; }
        = new List<ChatMessageEntity>();

    public string? ConversationSummary { get; set; }

    public int? SummaryThroughMessageId { get; set; }
}