namespace StickyPosts.Models;

public sealed class NotesDocument
{
    public int SchemaVersion { get; set; } = 1;
    public List<StickyNote> Notes { get; set; } = [];
}
