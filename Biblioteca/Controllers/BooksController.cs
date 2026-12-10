
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;
using Biblioteca.Data;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.ML;
public class BooksController : Controller
{
    private readonly LibraryContext _context;
    private readonly ILogger<BooksController> _logger;
    private readonly DocumentIndex _index;

    public BooksController(LibraryContext context, ILogger<BooksController> logger, DocumentIndex index)
    {
        _context = context;
        _logger = logger;
        _index = index;
    }

    // GET: BOOKS
    public async Task<IActionResult> Index(string? sortOrder, string? currentFilter,
                                           string? searchString, int? pageNumber,
                                           int? authorId)                               // NOU
    {
        ViewData["CurrentSort"] = sortOrder;
        ViewData["TitleSortParm"] = sortOrder == "title" ? "title_desc" : "title";
        ViewData["PriceSortParm"] = sortOrder == "price" ? "price_desc" : "price";
        ViewData["AuthorSortParm"] = sortOrder == "author" ? "author_desc" : "author";

        if (searchString != null) pageNumber = 1;
        else searchString = currentFilter;
        ViewData["CurrentFilter"] = searchString;

        // [V3] A4: filtrul după autor (listă cu „Toate")                               // NOU
        ViewData["CurrentAuthor"] = authorId;
        ViewData["AuthorFilter"] = new SelectList(
            _context.Author.OrderBy(a => a.LastName).ThenBy(a => a.FirstName),
            "ID", "FullName", authorId);

        var books = _context.Book.AsQueryable();

        if (!string.IsNullOrEmpty(searchString))
            books = books.Where(b => b.Title.Contains(searchString));

        if (authorId != null)                                                           // NOU
            books = books.Where(b => b.AuthorID == authorId);

        books = sortOrder switch
        {
            "title" => books.OrderBy(b => b.Title),
            "title_desc" => books.OrderByDescending(b => b.Title),
            "price" => books.OrderBy(b => b.Price),
            "price_desc" => books.OrderByDescending(b => b.Price),
            "author" => books.OrderBy(b => b.Author!.LastName)
                                  .ThenBy(b => b.Author!.FirstName),
            "author_desc" => books.OrderByDescending(b => b.Author!.LastName)
                                  .ThenByDescending(b => b.Author!.FirstName),
            _ => books.OrderByDescending(b => b.Year)   // [V2] B0: an, descrescător
        };

        var rows = books.Select(b => new BookListItem(b.ID, b.Title,
            b.Author != null ? b.Author.FirstName + " " + b.Author.LastName : "",
            b.Genre != null ? b.Genre.Name : "",
            b.Price, b.Orders.Count));

        const int pageSize = 9;   // [V1] A4: 9 cărți pe pagină
        return View(await PaginatedList<BookListItem>.CreateAsync(rows, pageNumber ?? 1, pageSize));
    }

    // GET: BOOKS/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var book = await _context.Book
            .Include(b => b.Author)
            .Include(b => b.Genre)
            .Include(b => b.Orders).ThenInclude(o => o.Customer)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.ID == id);

        if (book == null) return NotFound();

        return View(book);
    }

    // GET: BOOKS/Create
    public IActionResult Create()
    {
        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName");
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name");
        return View();
    }

    // POST: BOOKS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("ID,Title,Year,Price,Description,AuthorID,Author,GenreID,Genre,Orders,Publishers")] Book book)
    {
        if (ModelState.IsValid)
        {
            _context.Add(book);
            await _context.SaveChangesAsync();
            await _index.IndexBookAsync(_context, book.ID);
            return RedirectToAction(nameof(Index));
        }
        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName", book.AuthorID);
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name", book.GenreID);
        return View(book);
    }

    // GET: BOOKS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book.FindAsync(id);
        if (book == null)
        {
            return NotFound();
        }
        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName", book.AuthorID);
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name", book.GenreID);
        return View(book);
    }

    // POST: BOOKS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
  

    //[HttpPost, ValidateAntiForgeryToken]
    //public async Task<IActionResult> Edit(int id, Book book)
    //{
    //    if (id != book.ID) return NotFound();
    //    _context.Update(book);   // scrie TOATE coloanele
    //    await _context.SaveChangesAsync();
    //    return RedirectToAction(nameof(Index));
    //}


    [HttpPost, ActionName("Edit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditPost(int? id)
    {
        if (id == null) return NotFound();

        var bookToUpdate = await _context.Book.FirstOrDefaultAsync(b => b.ID == id);
        if (bookToUpdate == null) return NotFound();

        if (await TryUpdateModelAsync(bookToUpdate, "",
                b => b.Title, b => b.Price, b => b.AuthorID, b => b.GenreID, b => b.Description))
        {
            await _context.SaveChangesAsync();
            await _index.IndexBookAsync(_context, bookToUpdate.ID);
            return RedirectToAction(nameof(Index));
        }
        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName", bookToUpdate.AuthorID);
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name", bookToUpdate.GenreID);
        return View(bookToUpdate);
    }
    // GET: BOOKS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null)
        {
            return NotFound();
        }

        return View(book);
    }

    // POST: BOOKS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var book = await _context.Book.FindAsync(id);
        if (book != null)
        {
            _context.Book.Remove(book);
        }

        await _context.SaveChangesAsync();
        if (id.HasValue) await _index.RemoveBookAsync(id.Value);
        return RedirectToAction(nameof(Index));
    }

    private bool BookExists(int? id)
    {
        return _context.Book.Any(e => e.ID == id);
    }
    public record SuggestGenreRequest(string Description);

    [HttpPost]
    public IActionResult SuggestGenre([FromBody] SuggestGenreRequest req,
        [FromServices] PredictionEnginePool<BookText, GenrePrediction> pool)
    {
        if (string.IsNullOrWhiteSpace(req.Description))
            return BadRequest("Descrierea este goală.");

        var p = pool.Predict("GenreClassifier", new BookText { Description = req.Description });
        return Json(new { genre = p.Genre, confidence = p.Score.Max() });
    }
}
