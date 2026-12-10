using System.Text.Json;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// A mob's verbs (BYOND's mob <c>verbs</c>, starting with its type's): a living mob without pull force loses its Pull verb and gets it
/// back (living.dm:17, :3169, :3171); a context verb typed without a target has SSverbs ask for its argument (living.dm:532, the Pull,
/// Examine and Point To verbs' VERB_ARG); a ghost's Jump to Mob and Observe run by name with their own pickers (observer.dm:469,
/// :538); a mind transfer sends the new body's verbs to the stat panel (_mind.dm:220); the configuration gives a client its verbs
/// (client_procs.dm:945).
/// </summary>
public class MobVerbsTests
{
    private const int Second = 20;
    private const string Pull = "/mob/living/verb/pulled";

    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed, Action configure = null)
    {
        var r = new AudioRoom(12, 9, seed: seed);
        if (configure != null)
            r.In(configure);
        mob_living_carbon_human bob = r.Join(5, 4, "Bob");
        // the page loads and asks for its verbs (statbrowser.js window.onload), which marks the window ready
        r.In(() => ClientSeam.TguiMessage(bob.client, "statbrowser", "Update-Verbs", null));
        r.Step(Second);
        return (r, bob);
    }

    private static List<string> Items(AudioRoom r, mob who) => r.In(() =>
    {
        datum_tgui ui = Dm.each_cast<datum_tgui>(who.tgui_open_uis).Last(u => Dm.str(u.@interface) == "ListInputWindow");
        return Dm.each(((datum_tgui_list_input)ui.src_object).items).Select(Dm.str).ToList();
    });

    // the answer to tg's list input window the player has open
    private static void Choose(AudioRoom r, mob who, string entry)
    {
        string window = r.In(() => Dm.str(Dm.each_cast<datum_tgui>(who.tgui_open_uis).Last(u => Dm.str(u.@interface) == "ListInputWindow").window.id));
        r.Command(() => ClientSeam.TguiMessage(who.client, window, "act/submit", Dm.list(Dm.kv("entry", entry))));
        r.Step(4);
    }

    private static void Type(AudioRoom r, mob who, string command)
    {
        r.Command(() => ClientSeam.RunVerb(who.client, command));
        r.Step(2);
    }

    private static List<JsonElement> StatPanel(mob who, string type) => Take(who)
        .Where(o => o.WindowId == "statbrowser" && o.Kind == TguiOutputKind.Message)
        .Select(o => JsonDocument.Parse(o.Json).RootElement)
        .Where(e => e.GetProperty("type").GetString() == type)
        .Select(e => e.GetProperty("payload").Clone())
        .ToList();

    [Fact]
    public void AMobWithoutPullForceLosesThePullVerbAndGetsItBack()
    {
        var (r, bob) = Room(19067);
        var wrench = r.In(() => Dm.@new<obj_item_wrench>(locate(6, 4, 1)));
        Assert.True(r.In(() => bob.dm_has_verb(Pull)));

        r.In(() => bob.set_pull_force(0));
        Assert.False(r.In(() => bob.dm_has_verb(Pull)));
        Assert.DoesNotContain(r.In(() => VerbPaths.OfClient(bob.client)), v => v.Path == Pull);
        Type(r, bob, "pull");
        Assert.Empty(r.In(() => Dm.each_cast<datum_tgui>(bob.tgui_open_uis).ToList()));

        r.In(() => bob.set_pull_force(MOVE_FORCE_STRONG));
        Assert.True(r.In(() => bob.dm_has_verb(Pull)));
        // BYOND's verbs list holds a verb once, so one removal takes it away again
        r.In(() => add_verb(bob, Pull));
        Assert.Single(r.In(() => Dm.each(bob.verbs).Where(v => Dm.str(v) == Pull).ToList()));
        r.In(() => remove_verb(bob, Pull));
        Assert.False(r.In(() => bob.dm_has_verb(Pull)));
        Assert.Null(r.In(() => bob.pulling));
        Assert.NotNull(wrench);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void PullTypedWithoutATargetAsksForAThingBesideHim()
    {
        var (r, bob) = Room(19068);
        var wrench = r.In(() => Dm.@new<obj_item_wrench>(locate(6, 4, 1)));
        r.In(() => Dm.@new<obj_item_crowbar>(locate(8, 4, 1))); // out of oview(1)
        Type(r, bob, "pull");
        List<string> items = Items(r, bob);
        Assert.Contains(items, i => i.Contains("wrench", StringComparison.Ordinal));
        Assert.DoesNotContain(items, i => i.Contains("crowbar", StringComparison.Ordinal));
        Choose(r, bob, items.First(i => i.Contains("wrench", StringComparison.Ordinal)));
        Assert.Same(wrench, r.In(() => bob.pulling));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ExamineTypedWithoutATargetAsksForWhatHeSees()
    {
        var (r, bob) = Room(19069);
        r.In(() => Dm.@new<obj_item_wrench>(locate(7, 4, 1)));
        Feed feed = Listen(r);
        Type(r, bob, "examine");
        List<string> items = Items(r, bob);
        Choose(r, bob, items.First(i => i.Contains("wrench", StringComparison.Ordinal)));
        r.Step(Second);
        Assert.Contains(feed.Chat, c => c.Html.Contains("wrench", StringComparison.Ordinal));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AGhostJumpsToAMobAndObservesOneByTypedCommands()
    {
        var (r, bob) = Room(19070);
        var alice = r.Dummy(10, 7);
        var ghost = r.In(() => bob.ghostize(1) as mob_dead_observer);
        Assert.NotNull(ghost);
        r.Step(2);

        Type(r, ghost, "jump-to-mob");
        Choose(r, ghost, Items(r, ghost).First(i => i.Contains(r.In(() => Dm.str(alice.name)), StringComparison.Ordinal)));
        Assert.Same(r.In(() => get_turf(alice)), r.In(() => get_turf(ghost)));

        Type(r, ghost, "observe");
        Choose(r, ghost, Items(r, ghost).First(i => i.Contains(r.In(() => Dm.str(alice.name)), StringComparison.Ordinal)));
        Assert.Same(alice, r.In(() => ghost.client.eye)); // do_observe: the ghost looks through the mob's eyes
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMindTransferSendsTheNewBodysVerbs()
    {
        var (r, bob) = Room(19071);
        var body = r.Dummy(7, 4);
        Take(bob);
        r.Command(() => Waiting.Detach(bob.mind.transfer_to(body)));
        r.Step(2);
        Assert.Same(body, r.In(() => body.client?.mob));
        JsonElement init = StatPanel(body, "init_verbs").Last();
        Assert.Contains(init.GetProperty("verblist").EnumerateArray(), p => p[1].GetString() == "Ghost");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheConfigurationGivesTheClientItsVerbs()
    {
        var (r, bob) = Room(19072, configure: () =>
        {
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_see_own_notes), 1));
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_use_exp_tracking), 0));
        });
        Assert.True(r.In(() => Dm.@in("/client/proc/self_notes", bob.client.verbs)));
        Assert.False(r.In(() => Dm.@in("/client/proc/self_playtime", bob.client.verbs)));
        r.In(() => bob.client.init_verbs());
        JsonElement init = StatPanel(bob, "init_verbs").Last();
        Assert.Contains(init.GetProperty("verblist").EnumerateArray(), p => p[0].GetString() == "OOC" && p[1].GetString() == "View Admin Remarks");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ToggleHotkeyButtonsTakesTheHotkeyGroupOffTheScreenAndBack()
    {
        var (r, bob) = Room(19077);
        List<object> group = r.In(() => Dm.each(bob.hud_used.screen_groups[HUD_GROUP_HOTKEYS] as DmList).ToList());
        Type(r, bob, "toggle-hotkey-buttons");
        Assert.True(r.In(() => Dm.truthy(bob.hud_used.hotkey_ui_hidden)));
        Assert.DoesNotContain(r.In(() => Dm.each(bob.client.screen).ToList()), group.Contains);
        Type(r, bob, "toggle-hotkey-buttons");
        Assert.False(r.In(() => Dm.truthy(bob.hud_used.hotkey_ui_hidden)));
        Assert.All(group, o => Assert.Contains(o, r.In(() => Dm.each(bob.client.screen).ToList())));
        r.AssertNoRuntimes();
    }
}
