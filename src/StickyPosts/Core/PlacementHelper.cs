using System.Windows;
using StickyPosts.Models;

namespace StickyPosts.Core;

public static class PlacementHelper
{
    public const double MinVisibleStripWidth = 48.0;
    public const double MinVisibleStripHeight = 16.0;
    public const double CascadeStep = 32.0;
    public const double CascadeWrapInset = 48.0;

    public static Rect EnsureVisible(Rect window, IReadOnlyList<Rect> workAreas, double stripHeight, double margin = StickyNote.Margin, double minWidth = StickyNote.MinWidth, double minHeight = StickyNote.MinHeight)
    {
        var width = Math.Max(minWidth, window.Width);
        var height = Math.Max(minHeight, window.Height);
        var normalized = new Rect(window.Left, window.Top, width, height);

        if (workAreas.Count == 0)
        {
            return normalized;
        }

        var stripWidth = Math.Max(0, width - 2 * margin);
        var stripRect = new Rect(window.Left + margin, window.Top + margin, stripWidth, stripHeight);

        foreach (var area in workAreas)
        {
            var intersection = Rect.Intersect(stripRect, area);
            if (!intersection.IsEmpty &&
                intersection.Width >= MinVisibleStripWidth &&
                intersection.Height >= MinVisibleStripHeight)
            {
                return normalized;
            }
        }

        var nearest = FindNearestWorkArea(normalized, workAreas);

        var clampedWidth = width > nearest.Width
            ? Math.Max(minWidth, nearest.Width)
            : width;
        var clampedHeight = height > nearest.Height
            ? Math.Max(minHeight, nearest.Height)
            : height;

        var maxLeft = Math.Max(nearest.Left, nearest.Right - clampedWidth);
        var maxTop = Math.Max(nearest.Top, nearest.Bottom - clampedHeight);

        var left = Math.Clamp(normalized.Left, nearest.Left, maxLeft);
        var top = Math.Clamp(normalized.Top, nearest.Top, maxTop);

        return new Rect(left, top, clampedWidth, clampedHeight);
    }

    public static Point NextCascadePosition(Rect? lastCreated, Rect primaryWorkArea, Size noteSize)
    {
        var width = Math.Max(StickyNote.MinWidth, noteSize.Width);
        var height = Math.Max(StickyNote.MinHeight, noteSize.Height);

        if (lastCreated is null)
        {
            var centeredLeft = primaryWorkArea.Left + Math.Max(0, (primaryWorkArea.Width - width) / 2.0);
            var centeredTop = primaryWorkArea.Top + Math.Max(0, (primaryWorkArea.Height - height) / 2.0);
            return new Point(centeredLeft, centeredTop);
        }

        var nextX = lastCreated.Value.Left + CascadeStep;
        var nextY = lastCreated.Value.Top + CascadeStep;

        if (nextX + width > primaryWorkArea.Right || nextY + height > primaryWorkArea.Bottom)
        {
            nextX = Math.Min(primaryWorkArea.Left + CascadeWrapInset, Math.Max(primaryWorkArea.Left, primaryWorkArea.Right - width));
            nextY = Math.Min(primaryWorkArea.Top + CascadeWrapInset, Math.Max(primaryWorkArea.Top, primaryWorkArea.Bottom - height));
        }

        return new Point(nextX, nextY);
    }

    private static Rect FindNearestWorkArea(Rect window, IReadOnlyList<Rect> workAreas)
    {
        var cx = window.Left + window.Width / 2.0;
        var cy = window.Top + window.Height / 2.0;

        var best = workAreas[0];
        var bestDist = double.MaxValue;

        foreach (var area in workAreas)
        {
            var ax = area.Left + area.Width / 2.0;
            var ay = area.Top + area.Height / 2.0;
            var dx = cx - ax;
            var dy = cy - ay;
            var distSq = dx * dx + dy * dy;
            if (distSq < bestDist)
            {
                bestDist = distSq;
                best = area;
            }
        }

        return best;
    }
}
