
using System.Net.Http.Json;
using System.Text.Json;

namespace MiniAIAssistant.Web.Services.Rag;

public class EmbeddingService : IEmbeddingService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public EmbeddingService(
        HttpClient httpClient,
        IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public async Task<float[]> GenerateEmbeddingAsync(string text, string taskType = "RETRIEVAL_DOCUMENT")
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Text cannot be empty.");

        var apiKey =
            Environment.GetEnvironmentVariable("GEMINI_API_KEY");

        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException(
                "Gemini API key is missing.");

        var model =
            _configuration["Gemini:EmbeddingModel"]
            ?? "gemini-embedding-2";

        var dimensions = int.TryParse(
            _configuration["Gemini:EmbeddingDimensions"],
            out var configuredDimensions)
                ? configuredDimensions
                : 768;

        var url =
            $"https://generativelanguage.googleapis.com/v1beta/models/{model}:embedContent";

        using var request = new HttpRequestMessage(
            HttpMethod.Post, url);

        request.Headers.Add("x-goog-api-key", apiKey);

        request.Content = JsonContent.Create(new
        {
            model = $"models/{model}",
            content = new
            {
                parts = new[]
                {
                    new { text }
                }
            },
            taskType = taskType,
            outputDimensionality = dimensions
        });

        if (taskType != "RETRIEVAL_DOCUMENT" && taskType != "RETRIEVAL_QUERY")
        {
            throw new ArgumentException("Unsupported embedding task type.");
        }

        using var response = await _httpClient.SendAsync(request);

        var responseBody =
            await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Embedding API failed: {(int)response.StatusCode}. " +
                responseBody);
        }

        using var document = JsonDocument.Parse(responseBody);

        var values = document.RootElement
            .GetProperty("embedding")
            .GetProperty("values");

        return values.EnumerateArray()
            .Select(v => v.GetSingle())
            .ToArray();
    }
}
