using StickyPosts.Models;

namespace StickyPosts.Tests;

public sealed class NotePaletteTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown-color")]
    public void Get_UnknownOrNull_FallsBackToYellow(string? key)
    {
        var result = NotePalette.Get(key);

        Assert.Equal("yellow", result.Key);
    }

    [Theory]
    [InlineData("MINT", "mint")]
    [InlineData("Blue", "blue")]
    [InlineData("  pink ", "pink")]
    [InlineData("PEACH", "peach")]
    public void Get_IsCaseInsensitive(string input, string expectedKey)
    {
        var result = NotePalette.Get(input);

        Assert.Equal(expectedKey, result.Key);
    }
}
