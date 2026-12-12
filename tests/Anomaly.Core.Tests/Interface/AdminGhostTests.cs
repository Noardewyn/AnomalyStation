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
/// The admin ghost (mob_helpers.dm:343-363, admin_verbs.dm:555, _onclick/observer.dm, observer.dm:760, :929): the Toggle Admin AI
/// Interact verb puts TRAIT_AI_ACCESS on the admin's client; an admin observer with it is isAdminGhostAI, so a click works a machine
/// as the AI's does (attack_ai, at any range, every window interactive); an admin observer's alt right click tags the ghost, and
/// dragging a ghost onto a body puts that ghost's player in it after the admin says yes.
/// </summary>
public class AdminGhostTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(16, 9, seed: seed);
        // the toy room has no APC: free power
        r.In(() => (get_area(locate(5, 5, 1)) as area).requires_power = Dm.FALSE);
        mob_living_carbon_human bob;
        try { bob = r.Join(2, 2, "Bob"); }
        catch (Exception e) { throw new Exception(string.Join(" || ", r.Room.RuntimeText), e); }
        return (r, bob);
    }

    private static void MakeAdmin(AudioRoom r, mob who) => r.In(() => Dm.@new<datum_admins>(
        Dm.list(Dm.@new<datum_admin_rank>("!localhost!", RANK_SOURCE_LOCAL, R_EVERYTHING, R_DBRANKS, R_EVERYTHING)), who.ckey, 1, 1));

    private static void Verb(AudioRoom r, client who, Type verb)
    {
        r.Command(() => Waiting.NoSleep(SSadmin_verbs.dynamic_invoke_verb(who, verb)));
        r.Step(2);
    }

    /// <summary>An admin who has aghosted out of his body: the ghost his client now drives.</summary>
    private static mob_dead_observer AdminGhost(AudioRoom r, mob_living_carbon_human bob)
    {
        client c = bob.client;
        MakeAdmin(r, bob);
        Verb(r, c, typeof(datum_admin_verb_admin_ghost));
        var ghost = Assert.IsType<mob_dead_observer>(c.mob);
        r.Step(Second);
        Take(ghost);
        return ghost;
    }

    private static void Answer(AudioRoom r, mob who, string iface, string act, DmList payload)
    {
        r.Step(2);
        var open = r.In(() => Dm.each_cast<datum_tgui>(who.tgui_open_uis).Select(u => Dm.str(u.@interface)).ToList());
        Assert.True(open.Contains(iface), "no " + iface + " open; open: " + string.Join(", ", open));
        string window = r.In(() => Dm.str(Dm.each_cast<datum_tgui>(who.tgui_open_uis).Last(u => Dm.str(u.@interface) == iface).window.id));
        r.Command(() => ClientSeam.TguiMessage(who.client, window, act, payload));
        r.Step(4);
    }

    [Fact]
    public void TheToggleVerbGivesAnAdminGhostTheAiInteractionAndTakesItBack()
    {
        var (r, bob) = Room(19240);
        var ghost = AdminGhost(r, bob);
        Assert.False(r.In(() => isAdminGhostAI(ghost)));

        Verb(r, ghost.client, typeof(datum_admin_verb_toggle_ai_interact));
        Assert.True(r.In(() => HAS_TRAIT_FROM(ghost.client, TRAIT_AI_ACCESS, ADMIN_TRAIT)));
        Assert.True(r.In(() => isAdminGhostAI(ghost)));
        Assert.True(r.In(() => HAS_SILICON_ACCESS(ghost) && HAS_AI_ACCESS(ghost)));
        // the body left behind is no admin ghost: the trait is on the client, and only an observer counts
        Assert.False(r.In(() => isAdminGhostAI(bob)));

        Verb(r, ghost.client, typeof(datum_admin_verb_toggle_ai_interact));
        Assert.False(r.In(() => isAdminGhostAI(ghost)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AGhostWithoutAdminRightsIsNoAdminGhostEvenWithTheTrait()
    {
        var (r, bob) = Room(19241);
        client c = bob.client;
        r.In(() => Waiting.Detach(bob.gib()));
        r.Step();
        var ghost = Assert.IsType<mob_dead_observer>(c.mob);
        r.In(() => ADD_TRAIT(c, TRAIT_AI_ACCESS, ADMIN_TRAIT));
        Assert.False(r.In(() => isAdminGhostAI(ghost)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAdminGhostWithTheAiInteractionWorksAnAutolatheFromAcrossTheRoom()
    {
        var (r, bob) = Room(19242);
        var ghost = AdminGhost(r, bob);
        var autolathe = Place<obj_machinery_autolathe>(r, 13, 6);
        r.In(() => Waiting.NoSleep(ghost.forceMove(locate(3, 3, 1))));
        r.Step(Second);
        Take(ghost);

        // without the interaction a ghost's click examines (or looks through an observer's window): no autolathe window
        Click(r, ghost, autolathe);
        r.Step(4);
        Assert.DoesNotContain(Take(ghost), o => o.Kind == TguiOutputKind.Initialize && o.WindowId != "lobby_menu" && o.Json != null && o.Json.Contains("\"Autolathe\"", StringComparison.Ordinal));

        Verb(r, ghost.client, typeof(datum_admin_verb_toggle_ai_interact));
        Take(ghost);
        Click(r, ghost, autolathe);
        r.Step(4);
        JsonElement payload = LastUpdate(Take(ghost), out _);
        Assert.Equal("Autolathe", InterfaceOf(payload));
        // the Gods have unlimited power and do not care for things such as range (_machinery.dm:661, tgui states.dm:27)
        Assert.Equal(UI_INTERACTIVE, payload.GetProperty("config").GetProperty("status").GetInt32());
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAdminGhostWithTheAiInteractionOpensAnAirlocksAiWindowAndBoltsIt()
    {
        var (r, bob) = Room(19243);
        var ghost = AdminGhost(r, bob);
        var door = Place<obj_machinery_door_airlock>(r, 10, 6);
        Verb(r, ghost.client, typeof(datum_admin_verb_toggle_ai_interact));
        Take(ghost);
        Assert.True(r.In(() => Dm.truthy(door.user_allowed(ghost))));

        Click(r, ghost, door);
        r.Step(4);
        JsonElement payload = LastUpdate(Take(ghost), out string window);
        Assert.Equal("AiAirlock", InterfaceOf(payload));
        Assert.Equal(UI_INTERACTIVE, payload.GetProperty("config").GetProperty("status").GetInt32());
        Assert.False(r.In(() => Dm.truthy(door.locked)));
        Act(r, ghost, window, "bolt-toggle");
        Assert.True(r.In(() => Dm.truthy(door.locked)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAdminObserversAltRightClickTagsHisGhost()
    {
        var (r, bob) = Room(19244);
        var ghost = AdminGhost(r, bob);
        var wrench = Place<obj_item_wrench>(r, 4, 4);
        // observer.dm:929 tags the clicking ghost itself, not the target, as tg does
        r.Command(() => Waiting.NoSleep(ghost.AltClickSecondaryOn(wrench)));
        r.Step(2);
        Assert.True(r.In(() => Dm.truthy(LAZYFIND(ghost.client.holder.tagged_datums, ghost))));
        r.Command(() => Waiting.NoSleep(ghost.AltClickSecondaryOn(wrench)));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(LAZYFIND(ghost.client.holder.tagged_datums, ghost))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void DraggingAGhostOntoABodyPutsItsPlayerInTheBodyAfterTheAdminSaysYes()
    {
        var (r, bob) = Room(19245);
        mob_living_carbon_human alice = r.Join(6, 2, "Alice");
        client aliceClient = alice.client;
        r.In(() => Waiting.Detach(alice.gib()));
        r.Step();
        var aliceGhost = Assert.IsType<mob_dead_observer>(aliceClient.mob);
        var admin = AdminGhost(r, bob);
        mob_living_carbon_human body = r.Dummy(8, 4);

        r.Command(() => ClientSeam.Drop(admin.client, aliceGhost, body, "left=1;button=left;drag=left", "left=1;button=left;drag=left", 5));
        r.Step(2);
        Answer(r, admin, "AlertModal", "act/choose", Dm.list(Dm.kv("choice", "Yes")));

        Assert.Same(body, aliceClient.mob);
        Assert.True(r.In(() => QDELETED(aliceGhost)));
        r.AssertNoRuntimes();
    }
}

/// <summary>
/// SSaugury's doom list (controllers/subsystem/augury.dm): an immovable rod or a meteor registers itself with its severity and
/// leaves the list when deleted; while anything is on it every ghost gets the Auto Follow Debris action (meteor.dmi "flaming"),
/// and a ghost that turns it on follows the biggest doom; when the list empties the actions go.
/// </summary>
public class AuguryTests
{
    [Fact]
    public void ARodIsOnTheDoomListAndAGhostWhoTurnsOnAutoFollowFollowsIt()
    {
        var r = new AudioRoom(20, 9, seed: 19246);
        mob_living_carbon_human bob = r.Join(2, 2, "Bob");
        client c = bob.client;
        r.In(() => Waiting.Detach(bob.gib()));
        r.Step();
        var ghost = Assert.IsType<mob_dead_observer>(c.mob);
        Feed feed = Listen(r);

        var (rod, meteor) = r.In(() =>
        {
            var made = Dm.@new<obj_effect_immovablerod>(locate(3, 6, 1), locate(18, 6, 1));
            var dust = Dm.@new<obj_effect_meteor_dust>(locate(3, 8, 1), locate(18, 8, 1));
            return (made, dust);
        });
        Assert.Equal(SEVERITY_ROD, r.In(() => Dm.num(SSaugury.doombringers[rod])));
        Assert.Equal(SEVERITY_DUST, r.In(() => Dm.num(SSaugury.doombringers[meteor])));

        r.In(() => Waiting.NoSleep(SSaugury.fire()));
        var action = r.In(() => Dm.each<datum_action_innate_augury>(ghost.actions).Single());
        Assert.Equal("Auto Follow Debris", r.In(() => Dm.str(action.name)));
        Assert.Equal("flaming", r.In(() => Dm.str(action.button_icon_state)));
        Assert.True(r.In(() => Dm.truthy(SSaugury.observers_given_action[ghost])));

        r.In(() => Waiting.NoSleep(action.Activate()));
        Assert.True(feed.Any("You are now auto-following debris."));
        Assert.True(r.In(() => Dm.@in(ghost, SSaugury.watchers)));
        r.In(() => Waiting.NoSleep(SSaugury.fire()));
        // the rod's severity (2000) beats the dust's (1)
        Assert.Same(rod, r.In(() => ghost.orbiting?.parent));

        // deleting the dooms takes them off the list, and the next fire takes the ghosts' actions away
        r.In(() => { qdel(rod); qdel(meteor); });
        Assert.Equal(0, r.In(() => (int)Dm.num(SSaugury.doombringers.len)));
        r.In(() => Waiting.NoSleep(SSaugury.fire()));
        Assert.Empty(r.In(() => Dm.each<datum_action_innate_augury>(ghost.actions).ToList()));
        Assert.False(r.In(() => Dm.@in(ghost, SSaugury.watchers)));
        r.AssertNoRuntimes();
    }
}
