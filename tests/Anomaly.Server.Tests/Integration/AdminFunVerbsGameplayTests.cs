using Anomaly.Client.Shared;
using System.IO;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's fun verbs and smites of the admin tools (Smite and its list of smites, Gib, Gibself, Dustself, Explosion, EM Pulse, Drop Bomb, the
/// DynEx verbs, the mass zombie verbs, Polymorph All, Mass Modify Traits, Make Everyone Random, Create Mob Worm) as an admin of the Host
/// rank runs them on a real server through the console's admin-verb command: the verb's prompts are answered in their windows.
/// </summary>
public sealed class AdminFunVerbsGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminfun-" + Guid.NewGuid().ToString("N"));

    public AdminFunVerbsGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config(bool lobby = false) => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = lobby,
    };

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == @interface);

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // answers the player's open prompt window (TextInputModal, NumberInputModal, ListInputWindow) with its entry
    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.NotNull(window);
        Assert.True(p.Session.UiAct(window.Window, "submit", UiValue.ObjectOf(("entry", entry))));
        w.Run(Second / 2);
    }

    // a button of the alert the verb asks
    private static void Choose(RealHeadlessWorld w, RealHeadlessWorld.Player p, string choice)
    {
        UiWindowState window = Window(p, "AlertModal");
        Assert.NotNull(window);
        Assert.True(p.Session.UiAct(window.Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of(choice)))));
        w.Run(Second / 2);
    }

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.Ordinal));

    // Smite on Pleb with the named smite of the list window (a smite with no configuration asks nothing more)
    private static void Smite(RealHeadlessWorld w, RealHeadlessWorld.Player boss, string smite)
    {
        boss.Session.DevCommand("admin-verb admin_smite Pleb");
        w.Run(Second / 2);
        Submit(w, boss, "ListInputWindow", UiValue.Of(smite));
        w.Run(Second);
    }

    [Fact]
    public void An_admin_smites_a_player_with_the_smites_that_need_no_configuration()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);
        var plebMob = (mob_living_carbon_human)w.MobOf(pleb);

        // the list holds the translated smites and leaves out those whose system is not translated
        Assert.True(In(w, () => GLOB.smites["Lightning Bolt"] is Type));
        Assert.True(In(w, () => GLOB.smites["Gib (Divine)"] is Type));
        Assert.True(In(w, () => GLOB.smites["Supply Pod"] is Type)); // the pod launcher it needs is translated

        // Fatten up: the nutrition is doubled fat level
        Smite(w, boss, "Fatten up");
        Assert.InRange(In(w, () => (float)plebMob.nutrition), NUTRITION_LEVEL_FAT * 2f - 5, NUTRITION_LEVEL_FAT * 2f);

        // Clownify blood: the human's blood is the clown's
        Smite(w, boss, "Clownify blood");
        Assert.True(In(w, () => plebMob.get_bloodtype() is datum_blood_type_clown));

        // Brain damage: just under the lethal damage
        Smite(w, boss, "Brain damage");
        Assert.True(In(w, () => Dm.num(plebMob.get_organ_loss(ORGAN_SLOT_BRAIN))) >= BRAIN_DAMAGE_DEATH - 1 - 1);

        // Scarify: the player is told and gets fake scars
        Smite(w, boss, "Scarify");
        Assert.True(Heard(plebChat, "You feel your body grow jaded and torn"));

        // Lightning Bolt: the burn damage, and the gods' message
        float fireBefore = In(w, () => Dm.num(plebMob.get_fire_loss()));
        Smite(w, boss, "Lightning Bolt");
        Assert.True(In(w, () => Dm.num(plebMob.get_fire_loss())) > fireBefore);
        Assert.True(Heard(plebChat, "The gods have punished you for your sins!"));

        // Gib: the smited mob is gone
        Smite(w, boss, "Gib");
        w.Run(Second);
        Assert.True(In(w, () => QDELETED(plebMob)));
    }

    [Fact]
    public void A_smite_that_asks_for_its_configuration_gets_it_from_the_admin()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        var plebMob = (mob_living_carbon_human)w.MobOf(pleb);

        // Bad Luck: the notification choice, then the number of incidents (0 is permanent); the target carries the omen
        boss.Session.DevCommand("admin-verb admin_smite Pleb");
        w.Run(Second / 2);
        Submit(w, boss, "ListInputWindow", UiValue.Of("Bad Luck"));
        Choose(w, boss, "Silent");
        Submit(w, boss, "NumberInputModal", UiValue.Of(3));
        w.Run(Second);
        var omen = In(w, () => plebMob.GetComponent(typeof(datum_component_omen)) as datum_component_omen);
        Assert.NotNull(omen);
        Assert.Equal(3f, In(w, () => (float)omen.incidents_left));
    }

    [Fact]
    public void A_moderator_cannot_mass_modify_traits_and_a_player_cannot_use_any_fun_verb()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        mob plebMob = w.MobOf(pleb);

        // Mass Modify Traits needs R_FUN, which the Moderator rank (ADMIN only) lacks: no prompt opens
        mod.Session.DevCommand("admin-verb mass_modify_traits");
        w.Run(Second / 2);
        Assert.Null(Window(mod, "ListInputWindow"));
        Assert.Null(Window(mod, "AlertModal"));

        // a player without a rank gets nothing either
        pleb.Session.DevCommand("admin-verb admin_smite Mod");
        pleb.Session.DevCommand("admin-verb gib_them Mod");
        pleb.Session.DevCommand("admin-verb mass_zombie_infection");
        w.Run(Second / 2);
        Assert.Null(Window(pleb, "ListInputWindow"));
        Assert.Null(Window(pleb, "AlertModal"));
        Assert.False(In(w, () => QDELETED(plebMob)));

        // Mass Zombie Infection needs only R_ADMIN, which the Moderator has: its confirmation opens
        mod.Session.DevCommand("admin-verb mass_zombie_infection");
        w.Run(Second / 2);
        Assert.NotNull(Window(mod, "AlertModal"));
    }

    [Fact]
    public void Gib_dust_and_gibself_remove_the_mob()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        RealHeadlessWorld.Player third = w.Join("Mod");
        w.Run(4 * Second);
        mob bossMob = w.MobOf(boss), plebMob = w.MobOf(pleb), modMob = w.MobOf(third);

        // Gib asks whether to drop a brain; Cancel does nothing, No gibs
        boss.Session.DevCommand("admin-verb gib_them Pleb");
        w.Run(Second / 2);
        Choose(w, boss, "Cancel");
        Assert.False(In(w, () => QDELETED(plebMob)));
        boss.Session.DevCommand("admin-verb gib_them Pleb");
        w.Run(Second / 2);
        Choose(w, boss, "No");
        w.Run(Second);
        Assert.True(In(w, () => QDELETED(plebMob)));

        // Gibself: the admin's own mob, after the confirmation
        boss.Session.DevCommand("admin-verb gib_self");
        w.Run(Second / 2);
        Choose(w, boss, "No");
        Assert.False(In(w, () => QDELETED(bossMob)));
        boss.Session.DevCommand("admin-verb gib_self");
        w.Run(Second / 2);
        Choose(w, boss, "Yes");
        w.Run(Second);
        Assert.True(In(w, () => QDELETED(bossMob)));
        Assert.False(In(w, () => QDELETED(modMob)));
    }

    [Fact]
    public void Dustself_turns_the_admin_to_ash()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        mob bossMob = w.MobOf(boss);
        boss.Session.DevCommand("admin-verb dust_self");
        w.Run(Second / 2);
        Choose(w, boss, "Yes");
        w.Run(Second);
        Assert.True(In(w, () => QDELETED(bossMob)));
    }

    [Fact]
    public void An_admin_explodes_a_mob_and_pulses_it_and_drops_bombs()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> bossChat = Listen(boss);
        w.Run(4 * Second);
        mob bossMob = w.MobOf(boss), plebMob = w.MobOf(pleb);

        // EM Pulse: two ranges, then the admins are told
        boss.Session.DevCommand("admin-verb admin_emp Pleb");
        w.Run(Second / 2);
        Submit(w, boss, "NumberInputModal", UiValue.Of(1));
        Submit(w, boss, "NumberInputModal", UiValue.Of(2));
        Assert.True(Heard(bossChat, "created an EM Pulse (1,2)"));

        // the DynEx calculators
        boss.Session.DevCommand("admin-verb get_dynex_range");
        w.Run(Second / 2);
        Submit(w, boss, "NumberInputModal", UiValue.Of(8));
        Assert.True(Heard(bossChat, "Estimated Explosive Range: (Devastation: 1, Heavy: 2, Light: 4)"));
        float scale = In(w, () => (float)GLOB.DYN_EX_SCALE);
        boss.Session.DevCommand("admin-verb set_dynex_scale");
        w.Run(Second / 2);
        Submit(w, boss, "NumberInputModal", UiValue.Of(1));
        Assert.Equal(1f, In(w, () => (float)GLOB.DYN_EX_SCALE));
        In(w, () => { GLOB.DYN_EX_SCALE = scale; return 0; });

        // Explosion on the player: a devastation range of 1 kills a human at its epicentre
        boss.Session.DevCommand("admin-verb admin_explosion Pleb");
        w.Run(Second / 2);
        foreach (double range in new double[] { 1, 2, 3, -1, -1 })
            Submit(w, boss, "NumberInputModal", UiValue.Of(range));
        w.Run(2 * Second);
        Assert.True(Heard(bossChat, "created an explosion (1,2,3,-1)"));
        Assert.True(In(w, () => QDELETED(plebMob) || ((mob_living)plebMob).stat == DEAD));

        // Drop Bomb under the admin: a small bomb, chosen in the list
        boss.Session.DevCommand("admin-verb drop_bomb");
        w.Run(Second / 2);
        Submit(w, boss, "ListInputWindow", UiValue.Of("Small Bomb (1, 2, 3, 3)"));
        w.Run(2 * Second);
        Assert.True(In(w, () => QDELETED(bossMob) || ((mob_living)bossMob).stat == DEAD));
    }

    [Fact]
    public void The_mass_zombie_verbs_infect_every_human_and_cure_them()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        var plebMob = (mob_living_carbon_human)w.MobOf(pleb);
        Assert.Null(In(w, () => plebMob.get_organ_slot(ORGAN_SLOT_ZOMBIE)));

        boss.Session.DevCommand("admin-verb mass_zombie_infection");
        w.Run(Second / 2);
        Choose(w, boss, "No");
        Assert.Null(In(w, () => plebMob.get_organ_slot(ORGAN_SLOT_ZOMBIE)));
        boss.Session.DevCommand("admin-verb mass_zombie_infection");
        w.Run(Second / 2);
        Choose(w, boss, "Yes");
        w.Run(Second);
        Assert.True(In(w, () => plebMob.get_organ_slot(ORGAN_SLOT_ZOMBIE) is obj_item_organ_zombie_infection_nodamage));

        boss.Session.DevCommand("admin-verb mass_zombie_cure");
        w.Run(Second / 2);
        Choose(w, boss, "Yes");
        w.Run(Second);
        Assert.Null(In(w, () => plebMob.get_organ_slot(ORGAN_SLOT_ZOMBIE)));
    }

    [Fact]
    public void Mass_modify_traits_adds_and_removes_a_trait_on_every_mob()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        mob plebMob = w.MobOf(pleb);
        Assert.False(In(w, () => HAS_TRAIT(plebMob, TRAIT_NO_TELEPORT)));

        boss.Session.DevCommand("admin-verb mass_modify_traits");
        w.Run(Second / 2);
        Choose(w, boss, "Add");
        Submit(w, boss, "ListInputWindow", UiValue.Of("TRAIT_NO_TELEPORT"));
        Choose(w, boss, "All");
        Choose(w, boss, "Yes");
        w.Run(Second);
        Assert.True(In(w, () => HAS_TRAIT(plebMob, TRAIT_NO_TELEPORT)));
        Assert.True(In(w, () => HAS_TRAIT_FROM(plebMob, TRAIT_NO_TELEPORT, TRAIT_ADMIN_GRANTED)));

        boss.Session.DevCommand("admin-verb mass_modify_traits");
        w.Run(Second / 2);
        Choose(w, boss, "Remove");
        Submit(w, boss, "ListInputWindow", UiValue.Of("TRAIT_NO_TELEPORT"));
        Choose(w, boss, "All");
        Choose(w, boss, "Yes");
        Choose(w, boss, "Admin-Granted Traits");
        w.Run(Second);
        Assert.False(In(w, () => HAS_TRAIT(plebMob, TRAIT_NO_TELEPORT)));
    }

    [Fact]
    public void Polymorph_all_changes_the_mobs_and_make_everyone_random_refuses_after_the_round_start()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> bossChat = Listen(boss);
        w.Run(4 * Second);
        mob plebMob = w.MobOf(pleb);

        boss.Session.DevCommand("admin-verb polymorph_all");
        w.Run(Second / 2);
        Choose(w, boss, "Yes");
        w.Run(3 * Second);
        Assert.True(Heard(bossChat, "Mass polymorph started by"));
        Assert.True(In(w, () => QDELETED(plebMob) || ((client)GLOB.directory["pleb"]).mob != plebMob));

        // Make Everyone Random: before the round it toggles the force_random_names flag, after the round start it refuses
        // after the round start Make Everyone Random refuses
        boss.Session.DevCommand("admin-verb everyone_random");
        w.Run(Second);
        Assert.True(Heard(bossChat, "the game's already started"));
    }

    [Fact]
    public void Make_everyone_random_toggles_the_random_names_flag_in_the_lobby()
    {
        using var w = new RealHeadlessWorld(config: Config(lobby: true));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(Second);
        Assert.False(In(w, () => Dm.truthy(SSticker.HasRoundStarted())));

        boss.Session.DevCommand("admin-verb everyone_random");
        w.Run(Second / 2);
        Choose(w, boss, "No");
        w.Run(Second / 2);
        Assert.True(In(w, () => Dm.truthy(config.Get(typeof(datum_config_entry_flag_force_random_names)))));

        // the verb again turns it off
        boss.Session.DevCommand("admin-verb everyone_random");
        w.Run(Second / 2);
        Assert.False(In(w, () => Dm.truthy(config.Get(typeof(datum_config_entry_flag_force_random_names)))));
    }

    [Fact]
    public void Create_mob_worm_chains_mobs_behind_the_marked_mob()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        mob plebMob = w.MobOf(pleb);

        // without a marked mob: an error line and no prompt
        List<ServerText> bossChat = Listen(boss);
        boss.Session.DevCommand("admin-verb create_mob_worm");
        w.Run(Second / 2);
        Assert.True(Heard(bossChat, "Please mark a mob to attach mobs to"));
        Assert.Null(Window(boss, "TextInputModal"));

        boss.Session.DevCommand("admin-verb mark_datum Pleb");
        w.Run(Second / 2);
        boss.Session.DevCommand("admin-verb create_mob_worm");
        w.Run(Second / 2);
        Submit(w, boss, "TextInputModal", UiValue.Of("/mob/living/basic/mouse"));
        Submit(w, boss, "NumberInputModal", UiValue.Of(2));
        w.Run(Second);

        var head = In(w, () => plebMob.GetComponent(typeof(datum_component_mob_chain)) as datum_component_mob_chain);
        Assert.NotNull(head);
        In(w, () =>
        {
            mob_living first = head.back;
            Assert.NotNull(first);
            Assert.IsType<mob_living_basic_mouse>(first);
            var firstChain = (datum_component_mob_chain)first.GetComponent(typeof(datum_component_mob_chain));
            Assert.Same(plebMob, firstChain.front);
            Assert.NotNull(firstChain.back);
            return 0;
        });
    }
}
