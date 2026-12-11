namespace MiniAIAssistant.Web.Models;

public class ChatMessage
{
    public string Role { get; set; } = "user";
    public string Text { get; set; } = string.Empty;
}