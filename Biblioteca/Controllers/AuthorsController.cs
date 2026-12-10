
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;
using Biblioteca.Data;

public class AuthorsController : Controller
{
    private readonly LibraryContext _context;

    public AuthorsController(LibraryContext context)
    {
        _context = context;
    }

    // GET: AUTHORS
    public async Task<IActionResult> Index()    
    {
        return View(await _context.Author.ToListAsync());
    }

    // GET: AUTHORS/Details/5
    // GET: Authors/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var author = await _context.Author.AsNoTracking()
            .FirstOrDefaultAsync(a => a.ID == id);
        if (author == null) return NotFound();

        // cărțile autorului: proiecție, COUNT calculat în SQL
        var books = await _context.Book
            .Where(b => b.AuthorID == id)
            .OrderBy(b => b.Title)
            .Select(b => new AuthorBookRow(b.ID, b.Title,
                b.Genre != null ? b.Genre.Name : "",
                b.Price, b.Orders.Count))
            .ToListAsync();

        // totalul comenzilor pentru toate cărțile autorului (SQL)
        var totalOrders = await _context.Order
            .CountAsync(o => o.Book.AuthorID == id);

        // [V4] B0: cea mai comandată carte, calculată în SQL (ORDER BY + TOP 1)
        var topBook = await _context.Book
            .Where(b => b.AuthorID == id)
            .OrderByDescending(b => b.Orders.Count)
            .ThenBy(b => b.Title)
            .Select(b => new { b.Title, Orders = b.Orders.Count })
            .FirstOrDefaultAsync();

        var vm = new AuthorDetailsViewModel
        {
            Author = author,
            Books = books,
            TotalOrders = totalOrders,
            TopBookTitle = topBook?.Title,
            TopBookOrders = topBook?.Orders ?? 0
        };

        return View(vm);
    }
    // GET: AUTHORS/Create
    public IActionResult Create()
    {
        return View();
    }

    // POST: AUTHORS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("ID,FirstName,LastName,FullName,Books")] Author author)
    {
        if (ModelState.IsValid)
        {
            _context.Add(author);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        return View(author);
    }

    // GET: AUTHORS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var author = await _context.Author.FindAsync(id);
        if (author == null)
        {
            return NotFound();
        }
        return View(author);
    }

    // POST: AUTHORS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, [Bind("ID,FirstName,LastName,FullName,Books")] Author author)
    {
        if (id != author.ID)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(author);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!AuthorExists(author.ID))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
            return RedirectToAction(nameof(Index));
        }
        return View(author);
    }

    // GET: AUTHORS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var author = await _context.Author
            .FirstOrDefaultAsync(m => m.ID == id);
        if (author == null)
        {
            return NotFound();
        }

        return View(author);
    }

    // POST: AUTHORS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var author = await _context.Author.FindAsync(id);
        if (author != null)
        {
            _context.Author.Remove(author);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private bool AuthorExists(int? id)
    {
        return _context.Author.Any(e => e.ID == id);
    }
}
