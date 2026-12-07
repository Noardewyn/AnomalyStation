using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.DwarfDefines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Dwarf D2 (DV931, docs/ai/specs/dwarf.md 2.2) through the real server: a player who picked the dwarf starts the round at Tier 1 with the
/// pewter flask of ale in his backpack, drinks from it (a click on himself), and his wounds close while he is out of combat; and a
/// dwarf drunk past 91 falls into the Ancestral Coma, which another player sees (he lies down) until he wakes 20 seconds later.
/// </summary>
public class DwarfD2GameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static TguiWindow Window(TguiWindows windows, ReplicaWorld replica, string @interface)
    {
        windows.Sync(replica.UiWindows, 1280, 720, 1);
        return windows.Open.FirstOrDefault(x => x.Interface == @interface);
    }

    [Fact]
    public void A_dwarf_starts_the_round_at_tier_one_with_his_flask_drinks_from_it_and_heals()
    {
        const ulong seed = 25401;
        var config = new ServerConfig { Seed = seed, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, Lobby = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = seed, TimeoutSteps = 9000 }, config, strict: false);
        for (int i = 0; i < 10 * Second && In(w, () => SSticker.current_state) < GAME_STATE_PREGAME; i++)
            w.Run(1);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var texts = new List<string>();
        alice.Client.ServerTextReceived += x => texts.Add(x.Html);
        var windows = new TguiWindows
        {
            SendAct = (window, action, parameters) => alice.Session.UiAct(window, action, parameters),
            SendClose = window => alice.Session.UiClose(window),
        };
        w.Run(Second / 2);
        // her character is a dwarf (Character Setup's species, D1's gameplay test picks it through the window)
        In(w, () =>
        {
            client c = (client)GLOB.directory[Dm.ckey("Alice")];
            c.prefs.write_preference(GLOB.preference_entries[typeof(datum_preference_choiced_species)] as datum_preference, SPECIES_DWARF);
            return true;
        });
        Window(windows, alice.Session.Replica, Limits.LobbyUiInterface).Context.Act("ready_toggle");
        w.Run(Second / 2);
        alice.Session.DevCommand("startnow");
        for (int i = 0; i < 20 * Second && In(w, () => SSticker.current_state) != GAME_STATE_PLAYING; i++)
            w.Run(1);
        w.Run(Second);
        Assert.Equal(GAME_STATE_PLAYING, In(w, () => SSticker.current_state));
        int runtimes = w.World.RuntimeErrorCount;

        var body = Assert.IsType<mob_living_carbon_human>(w.MobOf(alice));
        Assert.IsType<datum_species_dwarf>(In(w, () => body.dna.species));
        var liver = Assert.IsType<obj_item_organ_liver_dwarf>(In(w, () => body.get_organ_slot(ORGAN_SLOT_LIVER)));
        float drunk = In(w, () => Dm.num(body.get_drunk_amount())), start = In(w, () => Dm.num(Dm.world.time));
        output.WriteLine($"drunk at the round's start {drunk}, tier {In(w, () => liver.tier)}");
        Assert.InRange(drunk, 18f, STOUT_SPAWN_DRUNK);
        Assert.Equal(1, In(w, () => liver.tier));
        Assert.Equal(1f, In(w, () => Dm.num(GET_PHYSIOLOGY(body, STAMINA))), 4); // no sober 1.12
        // the pocket flask: in a pocket, or in the backpack when his job fills both pockets
        var flask = In(w, () => body.r_store as obj_item_reagent_containers_cup_glass_flask_dwarf ?? body.l_store as obj_item_reagent_containers_cup_glass_flask_dwarf
            ?? (body.back == null ? null : Dm.locate<obj_item_reagent_containers_cup_glass_flask_dwarf>(body.back.contents) as obj_item_reagent_containers_cup_glass_flask_dwarf));
        output.WriteLine($"pockets {In(w, () => Dm.str(body.r_store))} / {In(w, () => Dm.str(body.l_store))}; the flask in {In(w, () => Dm.str(flask?.loc))}");
        Assert.NotNull(flask);
        Assert.Equal(30f, In(w, () => Dm.num(((datum_reagents)flask.reagents).get_reagent_amount(typeof(datum_reagent_consumable_ethanol_ale)))), 3);

        // a swig from the flask: he clicks himself with it in his hand (tg's drinking, the click his client sends)
        In(w, () => Waiting.NoSleep(body.put_in_active_hand(flask)));
        w.Run(5 * Second); // the client settles into the new body (an action sent in its first second or so after the round start is not applied)
        Assert.True(In(w, () => body.get_active_held_item() == flask), "the flask is in his hand");
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Entity, body.dm_id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(2 * Second);
        float left = In(w, () => Dm.num(((datum_reagents)flask.reagents).total_volume));
        output.WriteLine($"ale left in the flask {left}; chat: {string.Join(" | ", texts.TakeLast(3))}");
        Assert.Equal(25f, left, 3); // a 5 u gulp
        Assert.Contains(texts, x => x.Contains("You swallow a gulp of the pewter flask", StringComparison.Ordinal));
        w.Run(10 * Second);
        float after = In(w, () => Dm.num(body.get_drunk_amount()));
        output.WriteLine($"drunk {drunk} at the round start, {after} after the gulp");
        // what the slow decay alone (1% and 0.0025 a drunk tick of 2 s) would leave of the start value, counting whole ticks only (an upper
        // bound); the gulp of ale beats it
        float decayed = drunk;
        int ticks = (int)((In(w, () => Dm.num(Dm.world.time)) - start) / 20);
        for (int k = 0; k < ticks; k++)
            decayed -= STOUT_DECAY_FLAT + decayed * STOUT_DECAY_RATE;
        output.WriteLine($"without the gulp {ticks} ticks of decay would leave at most {decayed}");
        Assert.True(after > decayed + 0.5f, $"the gulp made him drunker: {drunk} at the start, {decayed} by decay alone, {after} with the ale");
        Assert.True(In(w, () => Dm.num(((datum_reagents)body.reagents).get_reagent_amount(typeof(datum_reagent_consumable_ethanol_ale)))
            + Dm.num(((datum_reagents)((obj_item_organ_stomach)body.get_organ_slot(ORGAN_SLOT_STOMACH)).reagents).get_reagent_amount(typeof(datum_reagent_consumable_ethanol_ale)))) > 0, "the ale is in him");

        // wounds close out of combat: Tier 1 heals 0.10 brute a second
        In(w, () => Waiting.NoSleep(body.adjust_brute_loss(10, forced: 1)));
        float hurt = In(w, () => Dm.num(body.get_brute_loss()));
        w.Run(20 * Second);
        float healed = hurt - In(w, () => Dm.num(body.get_brute_loss()));
        output.WriteLine($"healed {healed} brute in 20 s at tier {In(w, () => liver.tier)}");
        Assert.InRange(healed, 1.5f, 20 * 0.35f);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void Another_player_sees_a_dwarf_in_the_ancestral_coma_lie_down_and_get_up_twenty_seconds_later()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 25402, TimeoutSteps = 3000 });
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => runtimes.Add(e.ToString());
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(10);
        using (w.World.Enter())
            bobMob.set_species(typeof(datum_species_dwarf));
        w.Run(10);
        // the client's view of Bob: lying turns his transform (tg's update_transform)
        float Turn() => alice.Session.Replica.TryGetAppearance(alice.Session.Replica.Entities.Single(x => x.Id == bobMob.dm_id).State.Appearance, out AppearanceEntry a)
            && a.Transform != null ? Math.Abs(a.Transform[1]) + Math.Abs(a.Transform[3]) : 0;
        Assert.Equal(0f, Turn(), 3);

        var liver = (obj_item_organ_liver_dwarf)In(w, () => bobMob.get_organ_slot(ORGAN_SLOT_LIVER));
        using (w.World.Enter())
            Waiting.NoSleep(bobMob.set_drunk_effect(95));
        int t = 0;
        while (t < 3 * Second && !In(w, () => liver.in_coma))
        {
            w.Run(1);
            t++;
        }
        Assert.True(In(w, () => liver.in_coma), "no coma");
        w.Run(2 * Second);
        Assert.True(In(w, () => Dm.truthy(bobMob.IsSleeping())));
        output.WriteLine($"in the coma: Alice sees Bob turned {Turn()}");
        Assert.True(Turn() > 0.5f, "Alice sees Bob lying down");

        int slept = 0;
        while (slept < 30 * Second && In(w, () => liver.in_coma))
        {
            w.Run(1);
            slept++;
        }
        w.Run(3 * Second);
        output.WriteLine($"woke after {slept / (float)Second + 2} s; drunk {In(w, () => Dm.num(bobMob.get_drunk_amount()))}; Alice sees Bob turned {Turn()}");
        Assert.False(In(w, () => liver.in_coma));
        Assert.InRange(slept + 2 * Second, 18 * Second, 23 * Second);
        Assert.InRange(In(w, () => Dm.num(bobMob.get_drunk_amount())), 55f, 60f);
        Assert.Equal(0f, Turn(), 3); // up again
        Assert.True(runtimes.Count == 0, string.Join("\n\n", runtimes.Take(3)));
    }
}
