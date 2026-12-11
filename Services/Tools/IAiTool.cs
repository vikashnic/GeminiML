
using System.Text.Json;

namespace MiniAIAssistant.Web.Services.Tools;

public interface IAiTool
{
    string Name { get; }

    string Description { get; }

    object Parameters { get; }

    object Execute(JsonElement arguments);
}
