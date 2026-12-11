
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniAIAssistant.Web.Data;
using MiniAIAssistant.Web.Models;

namespace MiniAIAssistant.Web.Services.Rag;

public class SemanticSearchService : ISemanticSearchService
{
    private readonly ApplicationDbContext _db;
    private readonly IEmbeddingService _embeddingService;

    public SemanticSearchService(
        ApplicationDbContext db,
        IEmbeddingService embeddingService)
    {
        _db = db;
        _embeddingService = embeddingService;
    }

    public async Task<List<DocumentSearchResult>> SearchAsync(
        string question,
        int topK = 3)
    {
        if (string.IsNullOrWhiteSpace(question))
            throw new ArgumentException("Question cannot be empty.");

        if (topK < 1 || topK > 20)
            throw new ArgumentOutOfRangeException(nameof(topK));

        // 1. Convert the user's question into an embedding.
        var questionEmbedding =
            await _embeddingService.GenerateEmbeddingAsync(
                question,
                "RETRIEVAL_QUERY");

        // 2. Load stored document chunks.
        var chunks = await _db.DocumentChunks
            .AsNoTracking()
            .Include(c => c.Document)
            .Where(c => c.EmbeddingJson != null)
            .ToListAsync();

        var results = new List<DocumentSearchResult>();

        // 3. Compare the question vector with every chunk vector.
        foreach (var chunk in chunks)
        {
            try
            {
                var storedEmbedding =
                    JsonSerializer.Deserialize<float[]>(
                        chunk.EmbeddingJson!);

                if (storedEmbedding == null ||
                    storedEmbedding.Length != questionEmbedding.Length)
                {
                    continue;
                }

                var similarity = CosineSimilarity.Calculate(
                    questionEmbedding,
                    storedEmbedding);

                results.Add(new DocumentSearchResult
                {
                    DocumentId = chunk.DocumentId,
                    FileName = chunk.Document?.FileName ?? "Unknown",
                    ChunkId = chunk.Id,
                    ChunkIndex = chunk.ChunkIndex,
                    Content = chunk.Content,
                    Similarity = similarity
                });
            }
            catch (JsonException)
            {
                // Ignore malformed embedding records.
            }
        }

        // 4. Return the most similar chunks first.
        const double minimumSimilarity = 0.45;

        return results
            .Where(r => r.Similarity >= minimumSimilarity)
            .OrderByDescending(r => r.Similarity)
            .Take(topK)
            .ToList();
            }
}
