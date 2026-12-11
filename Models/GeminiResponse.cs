
namespace MiniAIAssistant.Web.Models;

public class GeminiResponse
{
    public string Text { get; set; } = string.Empty;

    public int? PromptTokenCount { get; set; }

    public int? CandidatesTokenCount { get; set; }

    public int? ThoughtsTokenCount { get; set; }

    public int? TotalTokenCount { get; set; }
}
