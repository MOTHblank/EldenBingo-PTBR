using EldenBingo.Settings;
using EldenBingoCommon;
using Xunit;

namespace EldenBingo.Tests;

public class StartingClassSettingsTests
{
    [Fact]
    public void MixedEntriesKeepOnlyDefinedDistinctClasses()
    {
        var (classes, count) = StartingClassSettings.Parse("0,999,2,-1,2,abc,11", 9);
        Assert.True(classes.SetEquals(new[] { EldenRingClasses.Vagabond, EldenRingClasses.Hero, EldenRingClasses.HeavyKnight }));
        Assert.Equal(3, count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("garbage")]
    [InlineData("-1,999")]
    [InlineData(" , ")]
    public void CorruptSelectionRestoresDefinedClasses(string? value)
    {
        var (classes, count) = StartingClassSettings.Parse(value, 3);
        Assert.True(classes.SetEquals(Enum.GetValues<EldenRingClasses>()));
        Assert.Equal(3, count);
    }

    [Fact]
    public void ExplicitEmptySelectionIsNotReplaced()
    {
        var (classes, count) = StartingClassSettings.Parse("", 99);
        Assert.Empty(classes);
        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData("0,1", -10, 1)]
    [InlineData("0,1", 5, 2)]
    [InlineData("0,1,2", 2, 2)]
    [InlineData("bad", 99, 10)]
    public void CountFitsTheSelectionAndUiRange(string value, int requested, int expected)
    {
        Assert.Equal(expected, StartingClassSettings.Parse(value, requested).Count);
    }
}
