
namespace MiniAIAssistant.Web.Services.Rag;

public class DocumentProcessor : IDocumentProcessor
{
    public List<string> SplitIntoChunks(
        string text,
        int chunkSize = 1000,
        int overlap = 150)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new List<string>();

        if (chunkSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(chunkSize));

        if (overlap < 0 || overlap >= chunkSize)
            throw new ArgumentOutOfRangeException(nameof(overlap));

        text = string.Join(
            " ",
            text.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries
            )
        );

        var chunks = new List<string>();

        int start = 0;

        while (start < text.Length)
        {
            int length = Math.Min(chunkSize, text.Length - start);

            // Prefer ending at a word boundary.
            if (start + length < text.Length)
            {
                int lastSpace = text.LastIndexOf(
                    ' ',
                    start + length - 1,
                    length
                );

                if (lastSpace > start)
                    length = lastSpace - start;
            }

            var chunk = text.Substring(start, length).Trim();

            if (!string.IsNullOrWhiteSpace(chunk))
                chunks.Add(chunk);

            int nextStart = start + length - overlap;

            if (nextStart <= start)
                break;

            start = nextStart;

            while (start < text.Length && text[start] == ' ')
                start++;
        }

        return chunks;
    }
}
