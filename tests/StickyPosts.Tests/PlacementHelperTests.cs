using System.Windows;
using StickyPosts.Core;
using StickyPosts.Models;

namespace StickyPosts.Tests;

public sealed class PlacementHelperTests
{
    [Fact]
    public void EnsureVisible_VisibleWindow_IsUnchanged()
    {
        var areas = new[] { new Rect(0, 0, 1920, 1040) };
        var window = new Rect(200, 150, 284, 284);

        var result = PlacementHelper.EnsureVisible(window, areas, StickyNote.StripHeight);

        Assert.Equal(window, result);
    }

    [Fact]
    public void EnsureVisible_DisconnectedMonitor_MovesInsidePrimaryArea()
    {
        var areas = new[] { new Rect(0, 0, 1920, 1040) };
        var offscreen = new Rect(3000, 200, 284, 284);

        var result = PlacementHelper.EnsureVisible(offscreen, areas, StickyNote.StripHeight);

        Assert.True(result.Left >= 0 && result.Right <= 1920);
        Assert.True(result.Top >= 0 && result.Bottom <= 1040);
    }

    [Fact]
    public void EnsureVisible_NegativeLeftMonitorExists_KeepsPosition()
    {
        var areas = new[]
        {
            new Rect(-1920, 0, 1920, 1040),
            new Rect(0, 0, 1920, 1040),
        };
        var leftMonitorNote = new Rect(-800, 100, 284, 284);

        var result = PlacementHelper.EnsureVisible(leftMonitorNote, areas, StickyNote.StripHeight);

        Assert.Equal(leftMonitorNote, result);
    }

    [Fact]
    public void NextCascadePosition_WrapsAtBottomRightEdge()
    {
        var workArea = new Rect(0, 0, 1000, 800);
        var size = new Size(284, 284);
        var nearEdge = new Rect(700, 500, 284, 284);

        var wrapped = PlacementHelper.NextCascadePosition(nearEdge, workArea, size);

        Assert.Equal(new Point(48, 48), wrapped);
    }
}
