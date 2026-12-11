
using System.Text.Json;

namespace MiniAIAssistant.Web.Services.Tools;

public class CalculatorTool : IAiTool
{
    public string Name => "calculator";

    public string Description =>
        "Performs basic mathematical calculations.";

    public object Parameters => new
    {
        type = "OBJECT",
        properties = new
        {
            operation = new
            {
                type = "STRING",
                description = "add, subtract, multiply or divide"
            },
            a = new
            {
                type = "NUMBER",
                description = "First number"
            },
            b = new
            {
                type = "NUMBER",
                description = "Second number"
            }
        },
        required = new[] { "operation", "a", "b" }
    };

    public object Execute(JsonElement arguments)
    {
        var operation = arguments.GetProperty("operation").GetString();
        var a = arguments.GetProperty("a").GetDouble();
        var b = arguments.GetProperty("b").GetDouble();

        double result = operation switch
        {
            "add" => a + b,
            "subtract" => a - b,
            "multiply" => a * b,
            "divide" when b != 0 => a / b,
            "divide" => throw new DivideByZeroException(),
            _ => throw new ArgumentException("Unsupported operation.")
        };

        return new { operation, a, b, result };
    }
}
