namespace Biblioteca.Models;

public record AuthorBookRow(int ID, string Title, string Genre, decimal Price, int Orders);

public class AuthorDetailsViewModel
{
    public Author Author { get; set; } = null!;
    public List<AuthorBookRow> Books { get; set; } = [];
    public int TotalOrders { get; set; }

    // [V4] B0: cea mai comandată carte a autorului
    public string? TopBookTitle { get; set; }
    public int TopBookOrders { get; set; }
}