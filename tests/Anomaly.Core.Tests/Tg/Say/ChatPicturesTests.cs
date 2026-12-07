using Anomaly.Core.DmShim;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.Say;

/// <summary>
/// The pictures of tg's chat lines (DV937): an examined atom's icon before its name (atom_examine.dm:202 get_examine_icon) and the
/// emojis of a message (emoji_parse.dm: a :word: of the emoji set's states, behind tg's EMOJIS flag).
/// </summary>
public class ChatPicturesTests
{
    [Fact]
    public void An_examine_title_starts_with_the_atoms_picture()
    {
        var r = new AudioRoom(9, 9, seed: 9370);
        Listen(r);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        string title = r.In(() => Dm.str(Dm.@new<obj_item_storage_toolbox>(bob.loc).examine_title(bob)));
        Assert.StartsWith("<img class=' icon icon-", title, StringComparison.Ordinal);
        Assert.Contains("src='iconops:icons/obj/storage/toolbox.dmi|", title, StringComparison.Ordinal);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Emoji_words_become_the_sets_pictures_when_the_flag_is_on()
    {
        var r = new AudioRoom(9, 9, seed: 9371);
        Assert.Equal("hi :ai:", r.In(() => Dm.str(emoji_parse("hi :ai:")))); // EMOJIS off: the text as typed
        r.In(() => ((datum_config_entry)config.entries_by_type[typeof(datum_config_entry_flag_emojis)]).config_entry_value = 1f);
        string parsed = r.In(() => Dm.str(emoji_parse("hi :ai: and :notanemoji: x")));
        Assert.StartsWith("hi <img class='emoji icon icon-ai' src='iconops:icons/ui/chat/emoji.dmi|ai|1|", parsed, StringComparison.Ordinal);
        Assert.EndsWith("'> and :notanemoji: x", parsed, StringComparison.Ordinal);
        Assert.Equal(":ai:", r.In(() => Dm.str(emoji_sanitize("hi :AI: :notanemoji:"))));
        r.AssertNoRuntimes();
    }
}
