using Anomaly.Core.Tg;

namespace Anomaly.Core.Tests.Playtest;

/// <summary>
/// DV694: the wheels list a thing's tg verbs by BYOND's <c>set src in</c> setting, which the port keeps in a table (TargetVerbs.SrcSettings): every
/// src verb of a thing with a C# body must have its row (null for a stub body), or the wheels would silently leave it out.
/// </summary>
public class RadialVerbsTests
{
    [Fact]
    public void Every_translated_src_verb_of_a_thing_has_its_src_setting()
    {
        Assert.NotEmpty(TargetVerbs.All);
        Assert.Empty(TargetVerbs.All.Where(v => !TargetVerbs.SrcSettings.ContainsKey(v.Path)).Select(v => v.Path));
        Assert.Equal("view(1)", Assert.Single(TargetVerbs.All, v => v.Path == "/obj/structure/closet/verb/verb_toggleopen").Src);
        // an obj's plain GAME_VERB (no src setting) is listed with BYOND's default for an obj verb
        Assert.Equal("usr", Assert.Single(TargetVerbs.All, v => v.Path == "/obj/item/clothing/head/soft/verb/flipcap").Src);
        TargetVerb sensors = Assert.Single(TargetVerbs.All, v => v.Path == "/obj/item/clothing/under/verb/toggle");
        Assert.Equal(("Adjust Suit Sensors", "usr", typeof(obj_item_clothing_under)), (sensors.Name, sensors.Src, sensors.Owner));
        Assert.DoesNotContain(TargetVerbs.All, v => typeof(mob).IsAssignableFrom(v.Owner)); // a mob's verbs are the stat panel's
    }
}
