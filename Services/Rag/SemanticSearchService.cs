
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniAIAssistant.Web.Data;
using MiniAIAssistant.Web.Models;
using System.Text.RegularExpressions;
using System.Collections.Generic;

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

    public async Task<List<DocumentSearchResult>> KeywordSearchAsync(
        string question,
        int topK = 10)
    {
        if (string.IsNullOrWhiteSpace(question))
            throw new ArgumentException("Question cannot be empty.");

        var terms = question
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim().ToLowerInvariant())
            .Where(t => t.Length >= 2)
            .Distinct()
            .ToList();

        var chunks = await _db.DocumentChunks
            .AsNoTracking()
            .Include(c => c.Document)
            .ToListAsync();

        var results = chunks
            .Select(chunk => new
            {
                Chunk = chunk,
                Score = terms.Count(term =>
                    chunk.Content.Contains(
                        term,
                        StringComparison.OrdinalIgnoreCase))
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(topK)
            .Select(x => new DocumentSearchResult
            {
                DocumentId = x.Chunk.DocumentId,
                FileName = x.Chunk.Document?.FileName ?? "Unknown",
                ChunkId = x.Chunk.Id,
                ChunkIndex = x.Chunk.ChunkIndex,
                Content = x.Chunk.Content,
                Similarity = x.Score
            })
            .ToList();

        return results;
    }

    public async Task<List<DocumentSearchResult>> HybridSearchAsync(
    string question,
    int topK = 5)
    {
        const int rrfK = 60;

        var semanticResults = await SearchAsync(question, 10);
        // Uncomment the below line to use keyword search instead of BM25 for the hybrid search.
        //var keywordResults = await KeywordSearchAsync(question, 10);

        // Use BM25 search for the keyword-based component of the hybrid search.
        var keywordResults = await Bm25SearchAsync(question, 10);

        var scores = new Dictionary<int, double>();

        // Semantic ranking contribution.
        for (int i = 0; i < semanticResults.Count; i++)
        {
            var chunkId = semanticResults[i].ChunkId;

            scores[chunkId] = scores.GetValueOrDefault(chunkId)
                + (1.0 / (rrfK + i + 1));
        }

        // Keyword ranking contribution.
        for (int i = 0; i < keywordResults.Count; i++)
        {
            var chunkId = keywordResults[i].ChunkId;

            scores[chunkId] = scores.GetValueOrDefault(chunkId)
                + (1.0 / (rrfK + i + 1));
        }

        // Retrieve unique chunks and order by combined score.
        var allResults = semanticResults
            .Concat(keywordResults)
            .GroupBy(r => r.ChunkId)
            .Select(g => g.First())
            .Select(r => new DocumentSearchResult
            {
                DocumentId = r.DocumentId,
                FileName = r.FileName,
                ChunkId = r.ChunkId,
                ChunkIndex = r.ChunkIndex,
                Content = r.Content,
                Similarity = scores[r.ChunkId]
            })
            .OrderByDescending(r => r.Similarity)
            .Take(topK)
            .ToList();

        return allResults;
    }


    public async Task<List<DocumentSearchResult>> Bm25SearchAsync(
        string question,
        int topK = 10)
    {
        if (string.IsNullOrWhiteSpace(question))
            throw new ArgumentException("Question cannot be empty.");

        if (topK < 1 || topK > 100)
            throw new ArgumentOutOfRangeException(nameof(topK));

        // Tokenize the question.
        var queryTerms = Tokenize(question)
            .Distinct()
            .ToList();

        if (queryTerms.Count == 0)
            return new List<DocumentSearchResult>();

        // Load document chunks.
        var chunks = await _db.DocumentChunks
            .AsNoTracking()
            .Include(c => c.Document)
            .ToListAsync();

        if (chunks.Count == 0)
            return new List<DocumentSearchResult>();

        // Tokenize every chunk and calculate document lengths.
        var tokenizedChunks = chunks.Select(chunk => new
        {
            Chunk = chunk,
            Terms = Tokenize(chunk.Content)
        }).ToList();

        int totalDocuments = tokenizedChunks.Count;

        double averageLength = tokenizedChunks.Average(
            x => x.Terms.Count);

        if (averageLength == 0)
            return new List<DocumentSearchResult>();

        // Calculate document frequency for each query term.
        var documentFrequency = queryTerms.ToDictionary(
            term => term,
            term => tokenizedChunks.Count(x =>
                x.Terms.Contains(term)));

        const double k1 = 1.5;
        const double b = 0.75;

        var results = new List<DocumentSearchResult>();

        foreach (var item in tokenizedChunks)
        {
            double score = 0;
            int documentLength = item.Terms.Count;

            if (documentLength == 0)
                continue;

            var termFrequencies = item.Terms
                .GroupBy(term => term)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var term in queryTerms)
            {
                int tf = termFrequencies.GetValueOrDefault(term);

                if (tf == 0)
                    continue;

                int df = documentFrequency[term];

                // BM25 inverse document frequency.
                double idf = Math.Log(
                    1 + (totalDocuments - df + 0.5) /
                    (df + 0.5));

                // BM25 term contribution.
                double denominator = tf +
                    k1 * (1 - b +
                    b * documentLength / averageLength);

                score += idf *
                    (tf * (k1 + 1)) / denominator;
            }

            if (score > 0)
            {
                results.Add(new DocumentSearchResult
                {
                    DocumentId = item.Chunk.DocumentId,
                    FileName = item.Chunk.Document?.FileName ?? "Unknown",
                    ChunkId = item.Chunk.Id,
                    ChunkIndex = item.Chunk.ChunkIndex,
                    Content = item.Chunk.Content,

                    // This is a BM25 relevance score, NOT cosine similarity.
                    Similarity = score
                });
            }
        }

        return results
            .OrderByDescending(r => r.Similarity)
            .Take(topK)
            .ToList();
    }

    // Basic tokenizer. Preserves identifiers such as EMP1001 and POL-2026-001.
    private static List<string> Tokenize(string text)
    {
        return Regex.Matches(
                text.ToLowerInvariant(),
                @"[\p{L}\p{N}_-]+")
            .Select(m => m.Value)
            .ToList();
    }

}
