
namespace MiniAIAssistant.Web.Models;

public class DocumentChunk
{
    public int Id { get; set; }

    public int DocumentId { get; set; }

    public Document? Document { get; set; }

    public int ChunkIndex { get; set; }

    public string Content { get; set; } = string.Empty;

    // We'll store the embedding vector here in a later step.
    public string? EmbeddingJson { get; set; }
}
