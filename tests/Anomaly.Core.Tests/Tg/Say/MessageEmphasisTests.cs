using Anomaly.Core.Tg;
using Anomaly.Core.Tests.Tg.Pilot.Lists;

namespace Anomaly.Core.Tests.Tg.Say;

/// <summary>
/// The emphasis players type into their speech (say.dm:271 apply_message_emphasis: |italic|, +bold+, _underline_, ^small^, a backslash
/// escapes one), with tg's own cases (code/modules/unit_tests/say.dm, emphasis_characters).
/// </summary>
public class MessageEmphasisTests
{
    [Theory]
    [InlineData(@"Blah Blah Blah", @"Blah Blah Blah")]
    [InlineData(@"Blah + Blah = Blah :)", @"Blah + Blah = Blah :)")]
    [InlineData(@"|Blah| Blah Blah", @"<i>Blah</i> Blah Blah")]
    [InlineData(@"+Blah+ Blah Blah", @"<b>Blah</b> Blah Blah")]
    [InlineData(@"_Blah_ Blah Blah", @"<u>Blah</u> Blah Blah")]
    [InlineData(@"^Blah^ Blah Blah", @"<small>Blah</small> Blah Blah")]
    [InlineData(@"|Blah| Blah +Blah+", @"<i>Blah</i> Blah <b>Blah</b>")]
    [InlineData(@"\|Blah\| \+Blah\+ Blah", @"|Blah| +Blah+ Blah")]
    public void Emphasis_characters_become_html_as_tgs_unit_test_says(string input, string expected)
    {
        using var w = new SmokeListsWorld();
        TgState.Current.GLOB.gvars_datum_init_order = Anomaly.Core.DmShim.Dm.list(); // the smoke world builds GLOB bare
        TgState.Current.GLOB.InitGlobalemphasis_types();
        Assert.Equal(expected, ((string)GlobalProcs.apply_message_emphasis(input)).Replace("&#8203;", ""));
    }
}
