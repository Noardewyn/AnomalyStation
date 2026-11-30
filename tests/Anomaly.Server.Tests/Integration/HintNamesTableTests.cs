using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV764's table asked directly in a real world: for each row's type and state, every chord's written name and whether the click does nothing.
/// The expected lines are the table's answers before held tools could be named; any change to how rows are looked up must keep them.
/// </summary>
public class HintNamesTableTests
{
    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static readonly (string Name, ScreentipHint Click)[] Chords =
    {
        ("LMB", new ScreentipHint(LEFT_CLICK, false, false, false, null)),
        ("RMB", new ScreentipHint(RIGHT_CLICK, false, false, false, null)),
        ("Alt+LMB", new ScreentipHint(LEFT_CLICK, false, false, true, null)),
        ("Alt+RMB", new ScreentipHint(RIGHT_CLICK, false, false, true, null)),
    };

    [Fact]
    public void Every_row_and_dead_state_answers_as_it_always_has()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4612, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(20);
        var lines = new List<string>();
        void Ask(string state, atom target) => In(w, () =>
        {
            foreach ((string name, ScreentipHint click) in Chords)
                lines.Add($"{state} {name}: {HintNames.Of(body, target, click) ?? "-"}{(HintNames.DoesNothing(body, target, click) ? " dead" : "")}");
            return 0;
        });
        void Hands(obj_item active, obj_item inactive) => In(w, () =>
        {
            foreach (obj_item held in new[] { body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
                if (held != null && held != active && held != inactive)
                    Waiting.NoSleep(held.forceMove(body.loc));
            if (active != null)
                Waiting.NoSleep(body.put_in_active_hand(active));
            if (inactive != null)
                Waiting.NoSleep(body.put_in_inactive_hand(inactive));
            return 0;
        });

        var (russian, revolver, plain, quiet, vendor, dark) = In(w, () =>
        {
            turf at = body.loc as turf;
            var off = Dm.@new<obj_machinery_vending_cigarette>(at);
            off.machine_stat = NOPOWER;
            var on = Dm.@new<obj_machinery_vending_cigarette>(at);
            on.machine_stat = 0;
            return (Dm.@new<obj_item_gun_ballistic_revolver_russian>(at), Dm.@new<obj_item_gun_ballistic_revolver>(at),
                Dm.@new<obj_item_gun_ballistic_automatic_pistol>(at),
                (obj_item_gun_ballistic_automatic_pistol)Dm.@new<obj_item_gun_ballistic_automatic_pistol_suppressed>(at), on, off);
        });
        Hands(null, null);
        Ask("russian floor", russian);
        Ask("revolver floor", revolver);
        Ask("pistol floor", plain);
        Ask("suppressed floor", quiet);
        Ask("vendor", vendor);
        Ask("vendor unpowered", dark);
        Hands(russian, null);
        Ask("russian active", russian);
        Hands(plain, null);
        Ask("pistol active", plain);
        Hands(quiet, null);
        Ask("suppressed active", quiet);
        Ask("vendor holding", vendor);
        Hands(null, quiet);
        Ask("suppressed inactive", quiet);
        Hands(null, plain);
        Ask("pistol inactive", plain);

        string[] expected =
        {
            "russian floor LMB: -",
            "russian floor RMB: -",
            "russian floor Alt+LMB: Spin chamber",
            "russian floor Alt+RMB: - dead",
            "revolver floor LMB: -",
            "revolver floor RMB: -",
            "revolver floor Alt+LMB: Spin chamber",
            "revolver floor Alt+RMB: -",
            "pistol floor LMB: -",
            "pistol floor RMB: -",
            "pistol floor Alt+LMB: - dead",
            "pistol floor Alt+RMB: -",
            "suppressed floor LMB: -",
            "suppressed floor RMB: -",
            "suppressed floor Alt+LMB: - dead",
            "suppressed floor Alt+RMB: -",
            "vendor LMB: Browse",
            "vendor RMB: -",
            "vendor Alt+LMB: -",
            "vendor Alt+RMB: -",
            "vendor unpowered LMB: -",
            "vendor unpowered RMB: -",
            "vendor unpowered Alt+LMB: -",
            "vendor unpowered Alt+RMB: -",
            "russian active LMB: -",
            "russian active RMB: -",
            "russian active Alt+LMB: Spin chamber",
            "russian active Alt+RMB: Set trigger pause",
            "pistol active LMB: -",
            "pistol active RMB: -",
            "pistol active Alt+LMB: - dead",
            "pistol active Alt+RMB: -",
            "suppressed active LMB: -",
            "suppressed active RMB: -",
            "suppressed active Alt+LMB: Remove suppressor",
            "suppressed active Alt+RMB: -",
            "vendor holding LMB: -",
            "vendor holding RMB: -",
            "vendor holding Alt+LMB: -",
            "vendor holding Alt+RMB: -",
            "suppressed inactive LMB: Eject magazine",
            "suppressed inactive RMB: -",
            "suppressed inactive Alt+LMB: Remove suppressor",
            "suppressed inactive Alt+RMB: -",
            "pistol inactive LMB: Eject magazine",
            "pistol inactive RMB: -",
            "pistol inactive Alt+LMB: - dead",
            "pistol inactive Alt+RMB: -",
        };
        Assert.Equal(string.Join("\n", expected), string.Join("\n", lines));
    }
}
