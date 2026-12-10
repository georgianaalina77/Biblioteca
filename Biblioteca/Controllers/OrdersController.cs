using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Data;
using Biblioteca.Models;

public class OrdersController : Controller
{
    private readonly LibraryContext _context;

    public OrdersController(LibraryContext context)
    {
        _context = context;
    }

    // GET: Orders  (filtru după cititor, sortare descrescătoare după dată)
    public async Task<IActionResult> Index(int? customerId)
    {
        var orders = _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .AsNoTracking();

        if (customerId != null)
            orders = orders.Where(o => o.CustomerID == customerId);

        ViewData["CustomerFilter"] = new SelectList(
            _context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", customerId);

        return View(await orders.OrderByDescending(o => o.OrderDate).ToListAsync());
    }

    // GET: Orders/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var order = await _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.OrderID == id);

        if (order == null) return NotFound();
        return View(order);
    }

    // GET: Orders/Create  (data implicită: azi)
    public IActionResult Create()
    {
        PopulateDropdowns();
        return View(new Order { OrderDate = DateTime.Today });
    }

    // POST: Orders/Create  (protecție overposting: [Bind])
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("CustomerID,BookID,OrderDate")] Order order)
    {
        if (ModelState.IsValid)
        {
            _context.Add(order);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        PopulateDropdowns(order);
        return View(order);
    }

    // GET: Orders/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var order = await _context.Order.FindAsync(id);
        if (order == null) return NotFound();

        PopulateDropdowns(order);
        return View(order);
    }

    // POST: Orders/Edit/5  (protecție overposting: [Bind])
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("OrderID,CustomerID,BookID,OrderDate")] Order order)
    {
        if (id != order.OrderID) return NotFound();

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(order);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!_context.Order.Any(e => e.OrderID == order.OrderID)) return NotFound();
                throw;
            }
            return RedirectToAction(nameof(Index));
        }
        PopulateDropdowns(order);
        return View(order);
    }

    // GET: Orders/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var order = await _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.OrderID == id);

        if (order == null) return NotFound();
        return View(order);
    }

    // POST: Orders/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var order = await _context.Order.FindAsync(id);
        if (order != null) _context.Order.Remove(order);

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // dropdown-uri: nume cititori și titluri cărți
    private void PopulateDropdowns(Order? order = null)
    {
        ViewData["CustomerID"] = new SelectList(
            _context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", order?.CustomerID);
        ViewData["BookID"] = new SelectList(
            _context.Book.OrderBy(b => b.Title), "ID", "Title", order?.BookID);
    }
}