
using System.Text.Json;

namespace MiniAIAssistant.Web.Services.Tools;

public class DateTimeTool : IAiTool
{
    public string Name => "get_current_datetime";

    public string Description =>
        "Gets the current date and time in India.";

    public object Parameters => new
    {
        type = "OBJECT",
        properties = new { },
        required = Array.Empty<string>()
    };

    public object Execute(JsonElement arguments)
    {
        TimeZoneInfo timeZone;

        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        }
        catch (TimeZoneNotFoundException)
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        }

        var indiaTime = TimeZoneInfo.ConvertTime(
            DateTimeOffset.UtcNow,
            timeZone
        );

        return new
        {
            currentDateTime = indiaTime.ToString(
                "dddd, dd MMMM yyyy hh:mm:ss tt"
            ),
            timeZone = "Asia/Kolkata"
        };
    }
}
