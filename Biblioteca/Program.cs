using Microsoft.EntityFrameworkCore;
using Biblioteca.Data;
using Biblioteca.Api;
using Scalar.AspNetCore;
using Microsoft.Extensions.AI;
using OllamaSharp;
using Microsoft.Extensions.ML;
using Biblioteca.Models;
using Biblioteca.Services;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("BibliotecaContext") ?? throw new InvalidOperationException("Connection string 'BibliotecaContext' not found.");

builder.Services.AddDbContext<LibraryContext>(options => options.UseSqlServer(connectionString));

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddValidation();   // validare automată pentru Minimal API
builder.Services.AddOpenApi();
// Ollama ascultă local, pe portul 11434; numele modelului este cel din "ollama list"
IChatClient chat = new OllamaApiClient(new Uri("http://localhost:11434"), "llama3.2");
builder.Services.AddChatClient(chat);
builder.Services
    .AddPredictionEnginePool<BookRating, BookRatingPrediction>()
    .FromFile(modelName: "BookRecommender",
              filePath: "MLModels/BookRecommender.zip",
              watchForChanges: true);
builder.Services
    .AddPredictionEnginePool<BookText, GenrePrediction>()
    .FromFile(modelName: "GenreClassifier",
              filePath: "MLModels/GenreClassifier.zip",
              watchForChanges: true);
builder.Services.AddScoped<RecommenderTrainer>();
builder.Services.AddGrpc();
builder.Services.AddScoped<RecommendationService>();
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithToolsFromAssembly();
builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(
    new OllamaApiClient(
        new HttpClient { BaseAddress = new Uri("http://localhost:11434"), Timeout = TimeSpan.FromSeconds(60) },
                builder.Configuration["Embeddings:Model"] ?? "embeddinggemma"));
builder.Services.AddSingleton<DocumentIndex>();
builder.Services.AddKeyedSingleton<IChatClient>("ollama",
    new OllamaApiClient(new Uri("http://localhost:11434"), "llama3.2"));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    db.Database.Migrate();
    LibrarySeed.Seed(db);
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    var index = app.Services.GetRequiredService<DocumentIndex>();
    Console.WriteLine("RAG: construiesc indexul...");
    await index.BuildAsync(db, Path.Combine(app.Environment.ContentRootPath, "Docs", "regulament.md"));
}

app.MapLibraryApi();
app.MapGrpcService<RecommenderGrpcService>();
app.MapMcp("/mcp");

// Î5 · Misiunea 3: recomandări pentru un cititor, cu regulă de rezervă la cold start
app.MapGet("/api/v2/readers/{id:int}/recommendations",
    async (int id, int? top, string? rule, LibraryContext db,
           PredictionEnginePool<BookRating, BookRatingPrediction> pool) =>
    {
        var n = Math.Clamp(top ?? 5, 1, 20);

        var rated = await db.Rating.Where(r => r.ReaderId == id)
                                   .Select(r => r.BookID).ToListAsync();

        var candidates = await db.Book.AsNoTracking()
            .Where(b => !rated.Contains(b.ID))
            .Select(b => new { b.ID, b.Title }).ToListAsync();

        var recs = candidates
            .Select(b => new RecommendationDto(b.ID, b.Title,
                pool.Predict("BookRecommender",
                    new BookRating { UserId = id, BookId = b.ID }).Score, false))
            .Where(r => !float.IsNaN(r.Score))
            .OrderByDescending(r => r.Score)
            .Take(n).ToList();

        if (recs.Count == 0)   // cold start: regula de rezervă
        {
            const int minRatings = 20;   // pragul N pentru R3

            // statistici calculate în SQL, doar pentru cărțile neevaluate de cititor
            var stats = db.Rating
                .Where(r => !rated.Contains(r.BookID))
                .GroupBy(r => new { r.BookID, r.Book.Title })
                .Select(g => new
                {
                    g.Key.BookID,
                    g.Key.Title,
                    Count = g.Count(),
                    Avg = g.Average(r => (double)r.Stars)
                });

            recs = (rule ?? "r3").ToLower() switch
            {
                // R1: cărțile cu cele mai multe evaluări (scor = numărul de evaluări)
                "r1" => (await stats.OrderByDescending(s => s.Count).ThenBy(s => s.BookID)
                                    .Take(n).ToListAsync())
                        .Select(s => new RecommendationDto(s.BookID, s.Title, s.Count, true)).ToList(),

                // R2: cea mai mare medie, fără prag
                "r2" => (await stats.OrderByDescending(s => s.Avg).ThenBy(s => s.BookID)
                                    .Take(n).ToListAsync())
                        .Select(s => new RecommendationDto(s.BookID, s.Title, (float)s.Avg, true)).ToList(),

                // R3: cea mai mare medie, doar cărțile cu minimum N evaluări
                _ => (await stats.Where(s => s.Count >= minRatings)
                                    .OrderByDescending(s => s.Avg).ThenBy(s => s.BookID)
                                    .Take(n).ToListAsync())
                        .Select(s => new RecommendationDto(s.BookID, s.Title, (float)s.Avg, true)).ToList()
            };
        }

        return TypedResults.Ok(recs);
    })
.WithTags("Recomandări");

app.MapPost("/api/v2/books/{id:int}/pitch", async (int id, LibraryContext db, IChatClient ai) =>
{
    var b = await db.Book.Include(x => x.Author).Include(x => x.Genre)
                         .FirstOrDefaultAsync(x => x.ID == id);
    if (b is null) return Results.NotFound();

    List<ChatMessage> messages =
    [
        new(ChatRole.System, "Ești bibliotecar. Răspunde în română, în cel mult 2 propoziții."),
        new(ChatRole.User, $"Recomandă „{b.Title}” de {b.Author?.FullName} " +
                           $"({b.Genre?.Name}). Descriere: {b.Description}")
    ];

    ChatResponse r = await ai.GetResponseAsync(messages);
    return Results.Ok(new { b.Title, Pitch = r.Text });
});

app.MapGet("/api/v2/ask", async (string q, IChatClient ai) =>
    (await ai.GetResponseAsync(q)).Text);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();               // /openapi/v1.json
    app.MapScalarApiReference();    // /scalar
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "start",
    pattern: "start",
    defaults: new { controller = "Home", action = "Index" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();