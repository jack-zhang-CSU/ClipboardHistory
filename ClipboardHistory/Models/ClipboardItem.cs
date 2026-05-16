namespace ClipboardHistory.Models;

public enum ContentType
{
    Text = 0,
    Image = 1
}

public class ClipboardItem
{
    public int Id { get; set; }
    public ContentType ContentType { get; set; }
    public string? TextContent { get; set; }
    public string? ImageFileName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsPinned { get; set; }
    public bool IsDeleted { get; set; }
}
