
using System.Text.Json;

namespace MiniAIAssistant.Web.Services.Tools;

public class ToolRegistry
{
    private readonly Dictionary<string, IAiTool> _tools;

    public ToolRegistry(IEnumerable<IAiTool> tools)
    {
        _tools = tools.ToDictionary(
            t => t.Name,
            StringComparer.OrdinalIgnoreCase
        );
    }

    public object GetFunctionDeclarations()
    {
        return _tools.Values.Select(tool => new
        {
            name = tool.Name,
            description = tool.Description,
            parameters = tool.Parameters
        }).ToArray();
    }

    public object Execute(string name, JsonElement arguments)
    {
        if (!_tools.TryGetValue(name, out var tool))
        {
            throw new InvalidOperationException(
                $"Tool '{name}' is not registered."
            );
        }

        return tool.Execute(arguments);
    }
}
