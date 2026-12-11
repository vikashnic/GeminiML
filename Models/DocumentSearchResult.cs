
namespace MiniAIAssistant.Web.Models;

public class DocumentSearchResult
{
    public int DocumentId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public int ChunkId { get; set; }

    public int ChunkIndex { get; set; }

    public string Content { get; set; } = string.Empty;

    public double Similarity { get; set; }
}
