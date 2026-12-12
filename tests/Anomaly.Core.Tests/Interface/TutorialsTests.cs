using System.Reflection;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// tg's contextual tutorials in a booted toy room: a player who hits an item with an item and has an empty other hand is shown how to
/// switch hands (a hand picture flying to its box, then the instruction over the screen), one whose other hand is full how to drop;
/// doing it completes the tutorial, which the database keeps, so it never comes again; "Remind me later" only hides it. Without a
/// database only the server's setting gives them, and a player who joined before a tutorial's date never gets it.
/// </summary>
public class TutorialsTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob, TutorialsDb Db) Room(ulong seed, TutorialsDb db)
    {
        var r = new AudioRoom(11, 9, seed: seed, configure: db == null ? null : w => AdminSqlSeam.Install(w, db.Proxy));
        Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        return (r, bob, db);
    }

    private static T Hold<T>(AudioRoom r, mob who, bool active = true) where T : obj_item => r.In(() =>
    {
        T made = Dm.@new<T>(who.loc);
        Waiting.NoSleep(active ? who.put_in_active_hand(made) : who.put_in_inactive_hand(made));
        return made;
    });

    // Bob hits a wrench on the floor beside him with what he holds.
    private static obj_item_wrench HitAnItem(AudioRoom r, mob bob)
    {
        obj_item_wrench wrench = r.In(() => Dm.@new<obj_item_wrench>(locate(5, 4, 1)));
        Click(r, bob, wrench);
        return wrench;
    }

    private static T ScreenOf<T>(mob who) where T : atom_movable_screen => Dm.each<object>(who.client.screen).OfType<T>().FirstOrDefault();

    private static T OnScreen<T>(AudioRoom r, mob who) where T : atom_movable_screen => r.In(() => ScreenOf<T>(who));

    private static string Instruction(AudioRoom r, mob who)
        => r.In(() => ScreenOf<atom_movable_screen_tutorial_instruction>(who)?.instruction_text?.maptext as string);

    private static bool Performing(AudioRoom r, Type tutorial, string ckey)
        => r.In(() => Dm.@in(ckey, (SStutorials.tutorial_managers[tutorial] as datum_tutorial_manager).performing_ckeys));

    private static bool Finished(AudioRoom r, Type tutorial, string ckey)
        => r.In(() => Dm.@in(ckey, (SStutorials.tutorial_managers[tutorial] as datum_tutorial_manager).finished_ckeys));

    private static TutorialsDb NewPlayers() => new() { JoinDates = { ["bob"] = "2026-12-01 10:00:00" } };

    [Fact]
    public void An_empty_other_hand_gets_the_switch_hands_tutorial_and_finishing_it_is_kept()
    {
        (AudioRoom r, mob_living_carbon_human bob, TutorialsDb db) = Room(19208, NewPlayers());
        Hold<obj_item_crowbar>(r, bob);
        float active = r.In(() => bob.active_hand_index);
        string hand = active == 1 ? "right" : "left";

        HitAnItem(r, bob);
        Assert.True(Performing(r, typeof(datum_tutorial_switch_hands), "bob"));
        atom_movable_screen preview = r.In(() => Dm.each<object>(bob.client.screen).OfType<atom_movable_screen>()
            .FirstOrDefault(s => s.GetType() == typeof(atom_movable_screen) && Dm.str(s.icon_state).StartsWith("hand_", StringComparison.Ordinal)));
        Assert.NotNull(preview); // the other hand's picture, flying from the crosshair to its box
        Assert.Equal("1,1", r.In(() => preview.screen_loc as string));
        Assert.Null(Instruction(r, bob)); // the instruction comes after the picture starts moving

        r.Step(Second);
        Assert.Contains($"use your {hand} hand", Instruction(r, bob));
        Assert.NotNull(OnScreen<atom_movable_screen_tutorial_skip>(r, bob));

        r.Command(() => bob.swap_hand());
        r.Step(2);
        Assert.Contains("Pick something up!", Instruction(r, bob));

        obj_item_screwdriver screwdriver = r.In(() => Dm.@new<obj_item_screwdriver>(locate(5, 4, 1)));
        Click(r, bob, screwdriver); // picked up with the empty hand
        Assert.Same(screwdriver, r.In(() => bob.get_active_held_item()));
        Assert.True(Finished(r, typeof(datum_tutorial_switch_hands), "bob"));
        Assert.Contains(("bob", "switch_hands"), db.Completions);

        r.Step(2 * Second); // the instruction fades out over a second, then the tutorial goes
        Assert.Null(OnScreen<atom_movable_screen_tutorial_instruction>(r, bob));
        Assert.Null(OnScreen<atom_movable_screen_tutorial_skip>(r, bob));

        // once only: with the other hand empty again, the next hit shows nothing
        r.Command(() => bob.swap_hand());
        r.Step(2);
        r.Command(() => Waiting.NoSleep(bob.dropItemToGround(bob.get_active_held_item() as obj_item)));
        r.Step(2);
        r.Command(() => bob.swap_hand());
        r.Step(2);
        HitAnItem(r, bob);
        Assert.False(Performing(r, typeof(datum_tutorial_switch_hands), "bob"));
        Assert.Null(OnScreen<atom_movable_screen_tutorial_instruction>(r, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_full_other_hand_gets_the_drop_tutorial()
    {
        (AudioRoom r, mob_living_carbon_human bob, TutorialsDb db) = Room(19209, NewPlayers());
        Hold<obj_item_crowbar>(r, bob);
        Hold<obj_item_screwdriver>(r, bob, active: false);

        obj_item_wrench wrench = HitAnItem(r, bob);
        Assert.True(Performing(r, typeof(datum_tutorial_drop), "bob"));
        Assert.False(Performing(r, typeof(datum_tutorial_switch_hands), "bob"));
        Assert.NotNull(r.In(() => Dm.each<object>(bob.client.screen).OfType<atom_movable_screen>().FirstOrDefault(s => Dm.str(s.icon_state) == "act_drop")));
        r.Step(Second);
        Assert.Contains("drop your current item", Instruction(r, bob));

        r.Command(() => Waiting.NoSleep(bob.dropItemToGround(bob.get_active_held_item() as obj_item)));
        r.Step(2);
        Assert.Contains("Pick something up!", Instruction(r, bob));

        Click(r, bob, wrench);
        Assert.Same(wrench, r.In(() => bob.get_active_held_item()));
        Assert.True(Finished(r, typeof(datum_tutorial_drop), "bob"));
        Assert.Contains(("bob", "drop"), db.Completions);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Remind_me_later_hides_the_tutorial_without_finishing_it()
    {
        (AudioRoom r, mob_living_carbon_human bob, TutorialsDb db) = Room(19210, NewPlayers());
        Hold<obj_item_crowbar>(r, bob);
        HitAnItem(r, bob);
        r.Step(Second);
        atom_movable_screen_tutorial_skip skip = OnScreen<atom_movable_screen_tutorial_skip>(r, bob);
        Assert.NotNull(skip);

        Click(r, bob, skip);
        Assert.False(Performing(r, typeof(datum_tutorial_switch_hands), "bob"));
        Assert.False(Finished(r, typeof(datum_tutorial_switch_hands), "bob"));
        Assert.Empty(db.Completions);
        r.Step(2 * Second);
        Assert.Null(OnScreen<atom_movable_screen_tutorial_instruction>(r, bob));

        HitAnItem(r, bob); // it comes again
        Assert.True(Performing(r, typeof(datum_tutorial_switch_hands), "bob"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Without_a_database_only_the_servers_setting_gives_tutorials()
    {
        (AudioRoom r, mob_living_carbon_human bob, _) = Room(19211, null);
        Hold<obj_item_crowbar>(r, bob);
        HitAnItem(r, bob);
        Assert.False(Performing(r, typeof(datum_tutorial_switch_hands), "bob"));

        r.Command(() => Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_give_tutorials_without_db), TRUE)));
        r.Step(1);
        HitAnItem(r, bob);
        Assert.True(Performing(r, typeof(datum_tutorial_switch_hands), "bob"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Old_players_and_players_who_finished_it_before_never_get_it()
    {
        var db = new TutorialsDb { JoinDates = { ["bob"] = "2022-06-01 10:00:00", ["alice"] = "2026-12-01 10:00:00" } };
        db.Completions.Add(("alice", "switch_hands"));
        (AudioRoom r, mob_living_carbon_human bob, _) = Room(19212, db);
        mob_living_carbon_human alice = r.Join(6, 6, "Alice");
        r.Step(Second);
        Hold<obj_item_crowbar>(r, bob);
        Hold<obj_item_crowbar>(r, alice);

        HitAnItem(r, bob); // joined before the tutorial's date (2023-01-07)
        Assert.False(Performing(r, typeof(datum_tutorial_switch_hands), "bob"));

        obj_item_wrench wrench = r.In(() => Dm.@new<obj_item_wrench>(locate(7, 6, 1)));
        Click(r, alice, wrench); // finished in an earlier round: read from the database when she connected
        Assert.True(Finished(r, typeof(datum_tutorial_switch_hands), "alice"));
        Assert.False(Performing(r, typeof(datum_tutorial_switch_hands), "alice"));
        r.AssertNoRuntimes();
    }
}

/// <summary>
/// The tutorials' tables of a test database in memory: tutorial_completions and the player rows' firstseen, answered as the server's
/// SQLite answers them; every other query answers nothing.
/// </summary>
public class TutorialsDb
{
    public Dictionary<string, string> JoinDates { get; } = new();
    public List<(string Ckey, string Key)> Completions { get; } = new();

    public IAdminSql Proxy { get; }

    public TutorialsDb()
    {
        Proxy = DispatchProxy.Create<IAdminSql, Dispatch>();
        ((Dispatch)Proxy).Db = this;
    }

    private object Answer(string name, object[] a) => name switch
    {
        nameof(IAdminSql.TutorialCompletions) => Completions.Where(c => ((IReadOnlyList<string>)a[0]).Contains(c.Ckey)).ToList(),
        nameof(IAdminSql.SaveTutorialCompletion) => Save((string)a[0], (string)a[1]),
        nameof(IAdminSql.PlayerJoinDate) => JoinDates.TryGetValue((string)a[0], out string date) ? date : null,
        _ => null,
    };

    private bool Save(string ckey, string key)
    {
        if (!Completions.Contains((ckey, key)))
            Completions.Add((ckey, key));
        return true;
    }

    public class Dispatch : DispatchProxy
    {
        internal TutorialsDb Db;

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            object answer = Db.Answer(targetMethod.Name, args);
            if (answer == null && targetMethod.ReturnType.IsValueType && Nullable.GetUnderlyingType(targetMethod.ReturnType) == null)
                return Activator.CreateInstance(targetMethod.ReturnType);
            return answer;
        }
    }
}
