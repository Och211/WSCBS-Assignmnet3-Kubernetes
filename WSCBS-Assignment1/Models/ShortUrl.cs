namespace WSCBS_Assignment1.Models;

public class ShortUrl
{
    public int Id { get; set; }

    public string OriginalUrl { get; set; } = "";

    public int ClickCount { get; set; }

    public DateTime CreatedAt { get; set; }

    public int UserId { get; set; }
}
