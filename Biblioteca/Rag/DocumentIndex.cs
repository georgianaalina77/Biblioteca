// Rag/DocumentIndex.cs
// Colecția vectorială a Bibliotecii (în memorie): regulamentul + descrierile cărților.
// Se construiește o dată, la pornirea aplicației (vezi Program_fragmente.txt).
using CommunityToolkit.VectorData.InMemory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;
using Biblioteca.Data;
using Biblioteca.Models;

public class DocumentIndex
{
    // ---------- Misiunea 3 · Partea B: schimbați modul și reporniți Biblioteca ----------
    public const string ChunkMode = "sectiuni";          // "document" | "sectiuni" | "propozitii"

    private readonly VectorStoreCollection<string, DocumentChunk> _collection;
    private readonly IEmbeddingGenerator<string, Embedding<float>> _embeddings;
    private readonly ILogger<DocumentIndex> _log;

    public string Model { get; }
    public bool UsePrefixes { get; }
    public int Dimensions { get; private set; }
    public int RegulamentCount { get; private set; }
    public int BookCount { get; private set; }

    private bool IsNomic => Model.StartsWith("nomic", StringComparison.OrdinalIgnoreCase);
    public string QueryPrefix => !UsePrefixes ? "" : IsNomic ? "search_query: " : "task: search result | query: ";
    public string DocumentPrefix => !UsePrefixes ? "" : IsNomic ? "search_document: " : "title: none | text: ";

    public DocumentIndex(IEmbeddingGenerator<string, Embedding<float>> embeddings, ILogger<DocumentIndex> log, IConfiguration config)
    {
        _log = log;
        _embeddings = embeddings;
        Model = config["Embeddings:Model"] ?? "embeddinggemma";
        UsePrefixes = config.GetValue<bool>("Embeddings:Prefixes");
        var store = new InMemoryVectorStore(new() { EmbeddingGenerator = embeddings });
        _collection = store.GetCollection<string, DocumentChunk>("biblioteca");
    }

    public int Count { get; private set; }

    public async Task BuildAsync(LibraryContext db, string regulamentPath, CancellationToken ct = default)
    {
        await _collection.EnsureCollectionExistsAsync(ct);
        Dimensions = (await _embeddings.GenerateAsync(["test"], cancellationToken: ct))[0].Vector.Length;

        // 1 · regulamentul, împărțit în fragmente
        var parts = Chunker.Split(await File.ReadAllTextAsync(regulamentPath, ct), ChunkMode);
        for (int i = 0; i < parts.Count; i++)
        {
            await _collection.UpsertAsync(new DocumentChunk
            {
                Id = $"regulament-{i + 1:00}",
                Source = "regulament",
                Title = parts[i].Title,
                Text = parts[i].Text,
                Embedding = DocumentPrefix + parts[i].Text                // din acest text se calculează vectorul
            }, ct);
        }

        // 2 · descrierile cărților din baza de date (câte un fragment pe carte)
        var books = await db.Book.AsNoTracking()
            .Where(b => b.Description != null)
            .Select(b => new
            {
                b.ID, b.Title, b.Description,
                Author = b.Author == null ? "" : b.Author.FirstName + " " + b.Author.LastName,
                Genre = b.Genre == null ? "" : b.Genre.Name
            })
            .ToListAsync(ct);

        foreach (var b in books)
        {
            var text = $"{b.Title}, de {b.Author} ({b.Genre}). {b.Description}";
            await _collection.UpsertAsync(new DocumentChunk
            {
                Id = $"carte-{b.ID}",
                Source = "carte",
                Title = $"{b.Title} (ID {b.ID})",
                Text = text,
                Embedding = DocumentPrefix + text
            }, ct);
        }

        RegulamentCount = parts.Count;
        BookCount = books.Count;
        Count = parts.Count + books.Count;
        _log.LogInformation("RAG: {Parts} fragmente din regulament ({Mode}) + {Books} cărți indexate.",
            parts.Count, ChunkMode, books.Count);
    }

    public async Task<List<DocumentHit>> SearchAsync(string query, int top, string? source, CancellationToken ct = default)
    {
        var options = source is null
            ? null
            : new VectorSearchOptions<DocumentChunk> { Filter = c => c.Source == source };

        var hits = new List<DocumentHit>();
        await foreach (var r in _collection.SearchAsync(QueryPrefix + query, top, options, ct))
            hits.Add(new DocumentHit(r.Record.Source, r.Record.Title, r.Record.Text,
                                     Math.Round(r.Score ?? 0, 3)));
        return hits;
    }

    public async Task IndexBookAsync(LibraryContext db, int bookId, CancellationToken ct = default)
    {
        var b = await db.Book.AsNoTracking()
            .Where(x => x.ID == bookId)
            .Select(x => new
            {
                x.ID, x.Title, x.Description,
                Author = x.Author == null ? "" : x.Author.FirstName + " " + x.Author.LastName,
                Genre = x.Genre == null ? "" : x.Genre.Name
            })
            .FirstOrDefaultAsync(ct);

        if (b is null || string.IsNullOrWhiteSpace(b.Description))
        {
            await RemoveBookAsync(bookId, ct);
            return;
        }

        var text = $"{b.Title}, de {b.Author} ({b.Genre}). {b.Description}";
        await _collection.UpsertAsync(new DocumentChunk
        {
            Id = $"carte-{b.ID}",
            Source = "carte",
            Title = $"{b.Title} (ID {b.ID})",
            Text = text,
            Embedding = DocumentPrefix + text
        }, ct);
    }

    public Task RemoveBookAsync(int bookId, CancellationToken ct = default)
        => _collection.DeleteAsync($"carte-{bookId}", ct);
}
