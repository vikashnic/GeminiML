
using System.Text;
using UglyToad.PdfPig;

namespace MiniAIAssistant.Web.Services.Rag;

public class DocumentTextExtractor
{
    public async Task<string> ExtractTextAsync(IFormFile file)
    {
        var extension = Path.GetExtension(file.FileName)
            .ToLowerInvariant();

        if (extension == ".txt")
        {
            using var reader = new StreamReader(file.OpenReadStream());
            return await reader.ReadToEndAsync();
        }

        if (extension == ".pdf")
        {
            using var stream = file.OpenReadStream();
            using var document = PdfDocument.Open(stream);

            var text = new StringBuilder();

            foreach (var page in document.GetPages())
            {
                text.AppendLine(page.Text);
            }

            return text.ToString();
        }

        throw new InvalidOperationException(
            "Only PDF and TXT files are supported.");
    }
}
