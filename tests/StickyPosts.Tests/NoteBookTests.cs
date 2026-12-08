using System.Windows;
using StickyPosts.Core;
using StickyPosts.Models;

namespace StickyPosts.Tests;

public sealed class NoteBookTests
{
    private static readonly Rect[] SingleScreen = [new Rect(0, 0, 1920, 1040)];

    [Fact]
    public void Duplicate_ClonesFieldsOffsetsAndUnlocks()
    {
        var book = new NoteBook();
        var source = book.Create(new Point(100, 100));
        book.UpdateText(source.Id, "Remember milk");
        book.SetColor(source.Id, "mint");
        book.SetPinned(source.Id, true);
        book.SetLocked(source.Id, true);

        var copy = book.Duplicate(source, SingleScreen);

        Assert.NotEqual(source.Id, copy.Id);
        Assert.False(copy.IsLocked);
        Assert.True(copy.IsPinned);
        Assert.Equal("mint", copy.ColorKey);
        Assert.Equal("Remember milk", copy.Text);
        Assert.Equal(source.Left + 24, copy.Left);
        Assert.Equal(source.Top + 24, copy.Top);
    }

    [Fact]
    public void Duplicate_NearScreenEdge_IsPulledBackOnScreen()
    {
        var book = new NoteBook();
        // Source is mostly off the bottom-right edge with just enough strip visible;
        // +24/+24 would push its drag strip below the 48x16 visibility threshold.
        var source = book.Create(new Point(1920 - 60, 1040 - 30));

        var copy = book.Duplicate(source, SingleScreen);

        Assert.True(copy.Left >= SingleScreen[0].Left);
        Assert.True(copy.Top >= SingleScreen[0].Top);
        Assert.True(copy.Left + copy.Width <= SingleScreen[0].Right);
        Assert.True(copy.Top + copy.Height <= SingleScreen[0].Bottom);
    }

    [Fact]
    public void EvaluateDelete_HandlesLockedEmptyWhitespaceAndNonEmpty()
    {
        var book = new NoteBook();
        var note = book.Create(new Point(10, 10));

        Assert.Equal(DeleteDecision.DeleteNow, book.EvaluateDelete(note));

        book.UpdateText(note.Id, "   \r\n\t ");
        Assert.Equal(DeleteDecision.DeleteNow, book.EvaluateDelete(note));

        book.UpdateText(note.Id, "Actual content");
        Assert.Equal(DeleteDecision.NeedsConfirmation, book.EvaluateDelete(note));

        book.SetLocked(note.Id, true);
        Assert.Equal(DeleteDecision.Blocked, book.EvaluateDelete(note));
    }

    [Fact]
    public void Remove_OnLockedNote_ReturnsFalseAndKeepsNote()
    {
        var book = new NoteBook();
        var note = book.Create(new Point(10, 10));
        book.SetLocked(note.Id, true);

        Assert.False(book.Remove(note.Id));
        Assert.Single(book.Notes);
    }

    [Fact]
    public void LockedNote_IgnoresTextAndBoundsUpdates_AllowsPinColorAndUnlock()
    {
        var book = new NoteBook();
        var note = book.Create(new Point(50, 60));
        book.UpdateText(note.Id, "Original");
        book.SetLocked(note.Id, true);

        book.UpdateText(note.Id, "Modified");
        book.UpdateBounds(note.Id, 400, 500, 350, 350);

        Assert.Equal("Original", note.Text);
        Assert.Equal(50, note.Left);
        Assert.Equal(60, note.Top);

        book.SetPinned(note.Id, true);
        book.SetColor(note.Id, "blue");
        Assert.True(note.IsPinned);
        Assert.Equal("blue", note.ColorKey);

        book.SetLocked(note.Id, false);
        book.UpdateText(note.Id, "Updated");
        Assert.Equal("Updated", note.Text);
    }
}
