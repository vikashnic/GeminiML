using MiniAIAssistant.Web.Services;
using Microsoft.EntityFrameworkCore;
using MiniAIAssistant.Web.Data;
using MiniAIAssistant.Web.Services.Tools;
using MiniAIAssistant.Web.Services.Rag;


var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddHttpClient<IGeminiService, GeminiService>();
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

builder.Services.AddSingleton<IAiTool, DateTimeTool>();
builder.Services.AddSingleton<IAiTool, CalculatorTool>();
builder.Services.AddSingleton<ToolRegistry>();
builder.Services.AddScoped<IDocumentProcessor, DocumentProcessor>();
builder.Services.AddScoped<DocumentTextExtractor>();
builder.Services.AddHttpClient<IEmbeddingService, EmbeddingService>();
builder.Services.AddScoped<ISemanticSearchService, SemanticSearchService>();
builder.Services.AddHttpClient<IRerankingService, GeminiRerankingService>();
builder.Services.AddScoped<IQueryRewritingService, QueryRewritingService>();
builder.Services.AddScoped<
    IContextCompressionService,
    ContextCompressionService>();


Console.WriteLine("Environment: " +
    builder.Environment.EnvironmentName);

Console.WriteLine("Gemini key exists: " +
    !string.IsNullOrWhiteSpace(
        Environment.GetEnvironmentVariable("GEMINI_API_KEY")
    ));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
name: "default",
pattern: "{controller=Chat}/{action=Index}/{id?}");

// app.MapControllerRoute(
//     name: "default",
//     pattern: "{controller=Home}/{action=Index}/{id?}")
//     .WithStaticAssets();


app.Run();
