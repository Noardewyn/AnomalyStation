using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;

namespace Anomaly.Core.Tests.Gaps;

public class WizardRitualTests
{
    [Theory]
    [InlineData(1, 3, typeof(datum_brain_trauma_mild), 2)]
    [InlineData(4, 6, typeof(datum_brain_trauma_severe), 1)]
    [InlineData(7, 8, typeof(datum_brain_trauma_magic), 1)]
    [InlineData(9, 10, typeof(datum_brain_trauma_special), 1)]
    public void CurseRollSelectsThePinnedTraumaGroupAndMultiplicity(int first, int last, Type group, int count)
    {
        for (var roll = first; roll <= last; roll++)
            Assert.Equal((group, count), GlobalProcs.madness_trauma_roll(roll));
    }
    [Theory]
    [InlineData(typeof(datum_spellbook_entry_summon_ghosts), 0, 1)]
    [InlineData(typeof(datum_spellbook_entry_summon_guns), 2, 1)]
    [InlineData(typeof(datum_spellbook_entry_summon_magic), 2, 1)]
    [InlineData(typeof(datum_spellbook_entry_summon_events), 2, 5)]
    [InlineData(typeof(datum_spellbook_entry_summon_curse_of_madness), 4, 1)]
    [InlineData(typeof(datum_spellbook_entry_summon_specific_spell), 3, 1)]
    public void RitualsUseCastLimitsAndCannotBeRefunded(Type type, int price, int casts)
    {
        var entry = (datum_spellbook_entry_summon)Activator.CreateInstance(type)!;
        Assert.Equal("Rituals", entry.category);
        Assert.Equal("Cast", entry.buy_word);
        Assert.Equal(price, entry.cost);
        Assert.Equal(casts, Dm.num(entry.limit));
        Assert.False(Dm.truthy(entry.refundable));
        Assert.Equal(type, type.GetMethod(nameof(entry.buy_spell))!.DeclaringType);
    }
}
