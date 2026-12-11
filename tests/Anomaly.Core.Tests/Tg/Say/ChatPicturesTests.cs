using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.Say;

/// <summary>
/// The pictures of tg's chat lines (DV937): an examined atom's icon before its name (atom_examine.dm:202 get_examine_icon) and the
/// emojis of a message (emoji_parse.dm: a :word: of the emoji set's states, behind tg's EMOJIS flag). A flattened picture (getFlatIcon of
/// an ID card, a wallet) is the recipe of its layers, each blended over the last, which the client draws stacked. The other flattened
/// pictures: an uplink purchase's in the round-end report (icon2base64html) and the chalk outline's mask of a body (crayon.dm:64). The
/// language icon over a speaker (chatmessage.dm:177) goes in front of the runechat line's text.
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

    [Fact]
    public void An_id_cards_picture_is_its_flat_icon_with_the_trim_over_the_card_cropped_to_the_card()
    {
        var r = new AudioRoom(9, 9, seed: 19120);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        string picture = r.In(() =>
        {
            var card = Dm.@new<obj_item_card_id_advanced_gold_captains_spare>(bob.loc);
            object first = card.get_cached_flat_icon();
            Assert.Same(first, card.get_cached_flat_icon()); // cached until the overlays change
            return Dm.str(card.get_examine_icon(bob));
        });
        Assert.StartsWith("<img class=' icon icon-' src='iconops:", picture, StringComparison.Ordinal);
        string recipe = Uri.UnescapeDataString(picture);
        Assert.True(recipe.Contains("i,icons/obj/card.dmi,card_gold|", StringComparison.Ordinal), recipe); // the card itself, a layer
        Assert.True(recipe.Contains(",trim_captain|", StringComparison.Ordinal), recipe); // the trim's job icon blended over it
        Assert.True(recipe.Contains("102,1,9,k,32,24", StringComparison.Ordinal), recipe); // Crop(ID_ICON_BORDERS)
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_wallets_picture_is_the_wallet_with_its_front_id_and_the_flap_over_it()
    {
        var r = new AudioRoom(9, 9, seed: 19121);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        (string bare, string holding) = r.In(() =>
        {
            var wallet = Dm.@new<obj_item_storage_wallet>(bob.loc);
            string empty = Dm.str(wallet.get_examine_icon(bob));
            Waiting.NoSleep(Dm.@new<obj_item_card_id_advanced_gold_captains_spare>(bob.loc).forceMove(wallet));
            Assert.NotNull(wallet.front_id);
            return (empty, Dm.str(wallet.get_examine_icon(bob)));
        });
        Assert.DoesNotContain("card.dmi", bare, StringComparison.Ordinal);
        string recipe = Uri.UnescapeDataString(holding);
        int wallet = recipe.IndexOf("storage.dmi,wallet|", StringComparison.Ordinal), card = recipe.IndexOf("card_gold", StringComparison.Ordinal),
            flap = recipe.IndexOf("wallet_overlay", StringComparison.Ordinal);
        Assert.True(wallet >= 0 && card > wallet && flap > card, recipe); // stacked in tg's order: the wallet, the card, the flap
        r.AssertNoRuntimes();
    }

    [Fact]
    public void An_uplink_purchases_picture_in_the_round_end_report_is_the_items_icon()
    {
        var r = new AudioRoom(9, 9, seed: 19123);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        string picture = r.In(() =>
        {
            var entry = Dm.@new<datum_uplink_purchase_entry>();
            entry.set_item(Dm.@new<obj_item_storage_toolbox>(bob.loc));
            return Dm.str(entry.icon_b64);
        });
        // icon2base64html of an atom: its own icon and state, the south frame (icons.dm:1058), not the flat icon
        Assert.StartsWith("<img class='icon icon-", picture, StringComparison.Ordinal);
        Assert.Contains("src='iconops:icons/obj/storage/toolbox.dmi|", picture, StringComparison.Ordinal);
        Assert.EndsWith("106,1,1,d,2'>", Uri.UnescapeDataString(picture), StringComparison.Ordinal);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_chalk_outline_masks_out_the_flat_icon_of_the_body_it_outlines()
    {
        var r = new AudioRoom(9, 9, seed: 19124);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        var body = r.Dummy(4, 4);
        (object flags, string recipe) = r.In(() =>
        {
            var outline = Dm.@new<obj_effect_decal_cleanable_crayon>(body.loc);
            outline.create_outline(body, add_mouse_opacity: 1f);
            Assert.NotNull(outline.get_filter("batong_outline"));
            var mask = (dm_filter)outline.get_filter("alpha_mask");
            Assert.Equal(body.dir, outline.dir); // the mask is the body's look in the direction it faces
            return (mask.Get("flags"), ((icon)mask.Get("icon")).dm_resource());
        });
        Assert.Equal(Dm.MASK_INVERSE, Dm.num(flags));
        string layers = Uri.UnescapeDataString(recipe);
        Assert.StartsWith("iconops:icons/blanks/32x32.dmi|nothing|", layers, StringComparison.Ordinal);
        Assert.True(layers.Contains("icons/mob/human/bodyparts_greyscale.dmi", StringComparison.Ordinal), layers); // the body's limbs, each a layer
        Assert.True(recipe.Length < 8192, recipe.Length.ToString()); // within a replicated resource's size (Limits.MaxResourceBytes)
        r.AssertNoRuntimes();
    }

    private sealed class Runes : IMessageSink
    {
        public List<string> Lines { get; } = new();
        public void Chat(object target, DmList message) { }
        public void Output(object target, string text) { }
        public void Balloon(object viewer, object atom, string text) { }
        public void Runechat(object viewer, object atom, string maptext, float lifespan) => Lines.Add(maptext);
    }

    [Fact]
    public void A_runechat_line_in_a_language_the_hearer_lacks_starts_with_the_languages_icon()
    {
        var r = new AudioRoom(9, 9, seed: 19125);
        var runes = new Runes();
        PresentationSinks.Of(r.World).Messages = runes;
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        mob_living_carbon_human alice = r.Join(4, 4, "Alice");
        r.In(() =>
        {
            alice.create_chat_message(bob, typeof(datum_language_common), "hello"); // understood, and Common hides its icon then
            alice.create_chat_message(bob, typeof(datum_language_draconic), "hss");
            // a mutual bonus understands it in part: the "unknown" mark over the icon
            alice.create_chat_message(bob, typeof(datum_language_draconic), "hiss", message_mods: Dm.list(Dm.kv(Defines.LANGUAGE_MUTUAL_BONUS, Dm.list(Dm.kv(typeof(datum_language_draconic), 50f)))));
        });
        Assert.Equal(3, runes.Lines.Count);
        Assert.DoesNotContain("<img", runes.Lines[0], StringComparison.Ordinal);
        string full = Uri.UnescapeDataString(runes.Lines[1]), partial = Uri.UnescapeDataString(runes.Lines[2]);
        Assert.True(full.Contains("'><img class='icon' src='iconops:icons/ui/chat/language.dmi|lizard|", StringComparison.Ordinal), full);
        Assert.True(full.Contains("103,1,1,s,9,9", StringComparison.Ordinal), full); // Scale(CHAT_MESSAGE_ICON_SIZE)
        Assert.True(full.EndsWith("'>hss</span></span></span>", StringComparison.Ordinal), full);
        Assert.DoesNotContain("unknown", full, StringComparison.Ordinal);
        Assert.True(partial.Contains("i,icons/ui/chat/language.dmi,unknown", StringComparison.Ordinal), partial); // the "unknown" mark blended over it
        r.AssertNoRuntimes();
    }
}
