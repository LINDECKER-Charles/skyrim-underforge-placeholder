using TotemPlaceholders.Plugins;
using TotemPlaceholders.Totems;

namespace TotemPlaceholders.Tests;

public class CatalogTests
{
    private static readonly IReadOnlyList<Totem> All = TotemCatalog.All;

    /// <summary>A saved game keeps the FormIDs, and the scripts count on the order in which the quest fills the stands.</summary>
    [Fact]
    public void The_order_never_changes() => Assert.Equal(["Hunt", "Brotherhood", "Fear"], All.Select(t => t.Mesh));

    [Fact]
    public void Each_stand_has_its_own_totem_and_receptacle() => Assert.Distinct(All.SelectMany(t => new[] { t.Reference, t.Receptacle }));

    [Fact]
    public void A_hint_names_its_totem_then_its_quest_and_tells_the_progress_once() =>
        Assert.All(All, totem => Assert.All([Hints.Usual(totem), Hints.Hunt(totem), Hints.Cured(totem)], text =>
        {
            Assert.StartsWith($"{totem.Name}\n\nQuest: {Hints.Quest}\n\n", text, StringComparison.Ordinal);
            Assert.Contains("%.0f of 3", text, StringComparison.Ordinal);
            Assert.Single(text, c => c == '%');
        }));

    /// <summary>The player may come in before the Circle has shown what it is.</summary>
    [Theory]
    [InlineData("Hircine")]
    [InlineData("blood")]
    [InlineData("beast")]
    [InlineData("wolf")]
    [InlineData("Circle")]
    [InlineData("%")]
    public void The_early_hint_tells_nothing_of_the_story(string secret) =>
        Assert.All(All, t => Assert.DoesNotContain(secret, Hints.Early(t), StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Form_ids_are_unique_and_in_the_light_range()
    {
        var ids = Enumerable.Range(0, FormIds.MostTotems)
            .SelectMany(i => new[]
            {
                FormIds.GlassBase(i), FormIds.GlassReference(i), FormIds.StandBase(i), FormIds.StandReference(i),
                FormIds.UsualHint(i), FormIds.HuntHint(i), FormIds.EarlyHint(i), FormIds.CuredHint(i),
            })
            .Concat([FormIds.Keeper, FormIds.ShowHints, FormIds.Room, FormIds.Watcher, FormIds.HintsOffMessage, FormIds.Menu])
            .ToList();

        Assert.Distinct(ids);
        Assert.All(ids, id => Assert.InRange(id, FormIds.Min, FormIds.Max));
        Assert.Throws<ArgumentOutOfRangeException>(() => FormIds.UsualHint(FormIds.MostTotems));
    }
}
