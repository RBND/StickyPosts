namespace StickyPosts.Models;

public sealed class StickyNote
{
    public const double Margin = 12.0;
    public const double StripHeight = 28.0;
    public const double DefaultWidth = 284.0;
    public const double DefaultHeight = 284.0;
    public const double MinWidth = 204.0;
    public const double MinHeight = 144.0;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public double Left { get; set; }
    public double Top { get; set; }
    public double Width { get; set; } = DefaultWidth;
    public double Height { get; set; } = DefaultHeight;
    public bool IsPinned { get; set; }
    public bool IsLocked { get; set; }
    public string ColorKey { get; set; } = "yellow";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;
}
