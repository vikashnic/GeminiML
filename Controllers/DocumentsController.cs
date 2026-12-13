
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniAIAssistant.Web.Data;
using MiniAIAssistant.Web.Models;
using MiniAIAssistant.Web.Services.Rag;

namespace MiniAIAssistant.Web.Controllers;

public class DocumentsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly DocumentTextExtractor _extractor;
    private readonly IDocumentProcessor _processor;
    private readonly IEmbeddingService _embeddingService;
    private readonly ISemanticSearchService _searchService;

    public DocumentsController(
        ApplicationDbContext db,
        DocumentTextExtractor extractor,
        IDocumentProcessor processor,
        IEmbeddingService embeddingService,
        ISemanticSearchService searchService)
    {
        _db = db;
        _extractor = extractor;
        _processor = processor;
        _embeddingService = embeddingService;
        _searchService = searchService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var documents = await _db.Documents
            .Include(d => d.Chunks)
            .OrderByDescending(d => d.UploadedAt)
            .ToListAsync();

        return View(documents);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile? file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("Please select a file.");

        if (file.Length > 10 * 1024 * 1024)
            return BadRequest("Maximum file size is 10 MB.");

        var extension = Path.GetExtension(file.FileName)
            .ToLowerInvariant();

        if (extension != ".pdf" && extension != ".txt")
            return BadRequest("Only PDF and TXT files are supported.");

        try
        {
            // Extract text from the uploaded file.
            var extractedText = await _extractor.ExtractTextAsync(file);

            if (string.IsNullOrWhiteSpace(extractedText))
                return BadRequest(
                    "No readable text was found in the document.");

            // Split extracted text into chunks.
            var chunks = _processor.SplitIntoChunks(
                extractedText,
                chunkSize: 1000,
                overlap: 150);

            // Create document record.
            var document = new Document
            {
                FileName = Path.GetFileName(file.FileName),
                ContentType = extension == ".pdf"
                    ? "application/pdf"
                    : "text/plain",
                UploadedAt = DateTime.UtcNow
            };

            // Store chunks in the database.
            for (int i = 0; i < chunks.Count; i++)
            {
                // Generate vector representation of this chunk.
                var embedding = await _embeddingService
                    .GenerateEmbeddingAsync(chunks[i]);

                document.Chunks.Add(new DocumentChunk
                {
                    ChunkIndex = i,
                    Content = chunks[i],
                    EmbeddingJson = JsonSerializer.Serialize(embedding)
                });
            }

            _db.Documents.Add(document);
            await _db.SaveChangesAsync();

            TempData["Success"] =
                $"Document uploaded successfully. {chunks.Count} chunks created.";

            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex)
        {
            return BadRequest($"Document processing failed: {ex.Message}");
        }
    }

    [HttpGet]
    public async Task<IActionResult> Search(string question, int topK = 3)
    {
        if (string.IsNullOrWhiteSpace(question))
            return BadRequest("Please provide a question.");

        try
        {
            var results = await _searchService.SearchAsync(
                question,
                topK);

            return Json(results.Select(r => new
            {
                r.FileName,
                r.ChunkIndex,
                r.Content,
                similarity = Math.Round(r.Similarity, 4)
            }));
        }
        catch (Exception ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet]
    public async Task<IActionResult> TestBm25(string question)
    {
        var results = await _searchService.Bm25SearchAsync(
            question, 10);

        return Json(results.Select(r => new
        {
            r.FileName,
            r.ChunkIndex,
            r.Similarity,
            r.Content
        }));
    }
}
