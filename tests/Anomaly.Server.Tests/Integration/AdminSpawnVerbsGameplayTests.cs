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
/// tg's spawning verbs of the admin tools (Spawn, PodSpawn, Spawn Cargo, Spawn Object-Mob, Give and Remove Mob Action, Give and Remove Spell, Give
/// Disease, Give AI Controller, Manipulate Organs) as an admin of the Host rank runs them on a real server through the console's admin-verb
/// command: the verbs' prompts are answered in their windows, and the world shows the outcome.
/// </summary>
public sealed class AdminSpawnVerbsGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminspawn-" + Guid.NewGuid().ToString("N"));

    public AdminSpawnVerbsGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Spawner
            Include = DEBUG SPAWN VAREDIT
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nDev = Spawner\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config() => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = false,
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

    // tg's type picker (pick_closest_path): an optional search text, then the list of the matching types by their fancy names
    private static void PickType(RealHeadlessWorld w, RealHeadlessWorld.Player p, Type root, Type target)
    {
        if (Window(p, "TextInputModal") != null)
            Submit(w, p, "TextInputModal", UiValue.Of(Dm.str(target)));
        if (Window(p, "ListInputWindow") == null)
            return; // a single match is taken without a list
        string fancy = In(w, () =>
        {
            var types = (DmList)make_types_fancy(Dm.typesof(root));
            return Dm.each<object>(types).Select(Dm.str).First(k => Dm.eq(types[k], target));
        });
        Submit(w, p, "ListInputWindow", UiValue.Of(fancy));
    }

    private static List<T> On<T>(RealHeadlessWorld w, mob where) where T : class => In(w, () => Dm.each<T>(get_turf(where).contents).ToList());

    private static (RealHeadlessWorld w, RealHeadlessWorld.Player boss, RealHeadlessWorld.Player pleb) Start(AdminSpawnVerbsGameplayTests t)
    {
        var w = new RealHeadlessWorld(config: t.Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        return (w, boss, pleb);
    }

    [Fact]
    public void Spawn_puts_the_counted_objects_on_the_admins_turf_flagged_as_admin_spawned()
    {
        var (w, boss, _) = Start(this);
        using (w)
        {
            mob bossMob = w.MobOf(boss);
            int before = On<obj_item_bikehorn>(w, bossMob).Count;

            boss.Session.DevCommand("admin-verb spawn_atom /obj/item/bikehorn*:3");
            w.Run(Second);

            List<obj_item_bikehorn> horns = On<obj_item_bikehorn>(w, bossMob);
            Assert.Equal(before + 3, horns.Count);
            Assert.All(horns.TakeLast(3), h => Assert.True(In(w, () => Dm.truthy(Dm.bitand(h.flags_1, ADMIN_SPAWNED_1)))));
        }
    }

    [Fact]
    public void Podspawn_drops_the_object_in_a_supply_pod()
    {
        var (w, boss, _) = Start(this);
        using (w)
        {
            mob bossMob = w.MobOf(boss);
            boss.Session.DevCommand("admin-verb spawn_atom_pod /obj/item/bikehorn*");
            w.Run(Second / 2);
            // a landing zone marker is on the turf while the pod falls
            Assert.NotEmpty(On<obj_effect_pod_landingzone>(w, bossMob));
            Assert.Empty(On<obj_item_bikehorn>(w, bossMob));

            w.Run(30 * Second);
            Assert.NotEmpty(On<obj_item_bikehorn>(w, bossMob));
        }
    }

    [Fact]
    public void Spawn_cargo_builds_the_chosen_crate()
    {
        var (w, boss, _) = Start(this);
        using (w)
        {
            mob bossMob = w.MobOf(boss);
            boss.Session.DevCommand("admin-verb spawn_cargo /datum/supply_pack/emergency/bio*");
            w.Run(Second);
            List<obj_structure_closet> crates = On<obj_structure_closet>(w, bossMob);
            obj_structure_closet crate = crates.Single(c => In(w, () => c.name) == "bio suit crate");
            Assert.NotEmpty(In(w, () => Dm.each<atom>(crate.contents).ToList()));
        }
    }

    [Fact]
    public void Spawn_object_mob_makes_a_mimic_from_the_object_with_the_answered_settings()
    {
        var (w, boss, _) = Start(this);
        using (w)
        {
            mob bossMob = w.MobOf(boss);
            boss.Session.DevCommand("admin-verb spawn_obj_as_mob /obj/item/bikehorn*");
            w.Run(Second / 2);
            Submit(w, boss, "TextInputModal", UiValue.Of("Honker"));
            Submit(w, boss, "NumberInputModal", UiValue.Of(55));
            PickType(w, boss, typeof(obj_item_card_id), typeof(obj_item_card_id_advanced_gold));
            PickType(w, boss, typeof(obj), typeof(obj_item_bikehorn));
            Choose(w, boss, "No"); // googly eyes
            Choose(w, boss, "Yes"); // disable AI
            Choose(w, boss, "No"); // idle damage
            Choose(w, boss, "Yes"); // drop the object on death
            PickType(w, boss, typeof(mob_living_basic_mimic_copy), typeof(mob_living_basic_mimic_copy));
            Submit(w, boss, "ListInputWindow", UiValue.Of("none"));
            w.Run(Second);

            mob_living_basic_mimic_copy mimic = On<mob_living_basic_mimic_copy>(w, bossMob).Single();
            In(w, () =>
            {
                Assert.Equal("Honker", mimic.name);
                Assert.Equal(55f, (float)mimic.maxHealth);
                Assert.Null(mimic.ai_controller);
                Assert.Equal(0f, (float)mimic.idledamage);
                Assert.NotNull(mimic.GetComponent(typeof(datum_component_simple_access)));
                return 0;
            });
        }
    }

    [Fact]
    public void Give_and_remove_a_mob_action_and_a_spell()
    {
        var (w, boss, pleb) = Start(this);
        using (w)
        {
            mob plebMob = w.MobOf(pleb);
            string charge = In(w, () => Dm.each<object>(admin_mob_actions_by_name()).Select(Dm.str).First(k => k.EndsWith("/mob_cooldown/charge)")));

            boss.Session.DevCommand("admin-verb give_mob_action Pleb");
            w.Run(Second / 2);
            Submit(w, boss, "ListInputWindow", UiValue.Of(charge));
            Choose(w, boss, "No"); // not a sequence
            Assert.Single(In(w, () => Dm.each<datum_action_cooldown_mob_cooldown_charge>(plebMob.actions).ToList()));

            boss.Session.DevCommand("admin-verb remove_mob_action Pleb");
            w.Run(Second / 2);
            Submit(w, boss, "ListInputWindow", UiValue.Of(In(w, () => Dm.each<datum_action_cooldown_mob_cooldown_charge>(plebMob.actions).First().name)));
            Assert.Empty(In(w, () => Dm.each<datum_action_cooldown_mob_cooldown_charge>(plebMob.actions).ToList()));

            boss.Session.DevCommand("admin-verb give_spell Pleb");
            w.Run(Second / 2);
            Choose(w, boss, "Name");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Forcewall"));
            Choose(w, boss, "Force Robeless");
            var spell = In(w, () => Dm.each<datum_action_cooldown_spell_forcewall>(plebMob.actions).Single());
            Assert.Equal(0f, In(w, () => Dm.num(Dm.bitand(spell.spell_requirements, SPELL_REQUIRES_WIZARD_GARB))));

            boss.Session.DevCommand("admin-verb remove_spell Pleb");
            w.Run(Second / 2);
            Submit(w, boss, "ListInputWindow", UiValue.Of("Forcewall"));
            Assert.Empty(In(w, () => Dm.each<datum_action_cooldown_spell_forcewall>(plebMob.actions).ToList()));
        }
    }

    [Fact]
    public void Give_disease_infects_the_chosen_mob()
    {
        var (w, boss, pleb) = Start(this);
        using (w)
        {
            var plebMob = (mob_living)w.MobOf(pleb);
            boss.Session.DevCommand("admin-verb give_disease Pleb");
            w.Run(Second / 2);
            Submit(w, boss, "ListInputWindow", UiValue.Of("/datum/disease/anxiety"));
            Assert.Single(In(w, () => Dm.each<datum_disease_anxiety>(plebMob.diseases).ToList()));
        }
    }

    [Fact]
    public void Give_ai_controller_sets_the_template_controller_on_the_mob()
    {
        var (w, boss, _) = Start(this);
        using (w)
        {
            mob bossMob = w.MobOf(boss);
            boss.Session.DevCommand("admin-verb spawn_atom /mob/living/basic/mouse*");
            w.Run(Second);
            mob_living mouse = In(w, () => Dm.each<mob_living_basic_mouse>().Single());

            boss.Session.DevCommand("admin-verb give_ai_controller #" + In(w, () => mouse.dm_id));
            w.Run(Second / 2);
            Submit(w, boss, "ListInputWindow", UiValue.Of("Hostile Melee"));
            Choose(w, boss, "Yes"); // active with a client
            Submit(w, boss, "NumberInputModal", UiValue.Of(25));
            Choose(w, boss, "Yes"); // the hostile faction
            Submit(w, boss, "ListInputWindow", UiValue.Of("Soft Crit"));
            w.Run(Second);

            In(w, () =>
            {
                var controller = Assert.IsType<datum_ai_controller_basic_controller_simple_simple_hostile_obstacles>(mouse.ai_controller);
                Assert.Equal(25f, Dm.num(controller.blackboard[BB_BASIC_MOB_IDLE_WALK_CHANCE]));
                Assert.Equal(SOFT_CRIT, Dm.num(controller.blackboard[BB_TARGET_MINIMUM_STAT]));
                Assert.True(Dm.truthy(controller.continue_processing_when_client));
                Assert.Contains(FACTION_HOSTILE, Dm.each<object>(mouse.faction).Select(Dm.str));
                return 0;
            });

            // the "None" template takes the controller away again
            boss.Session.DevCommand("admin-verb give_ai_controller #" + In(w, () => mouse.dm_id));
            w.Run(Second / 2);
            Submit(w, boss, "ListInputWindow", UiValue.Of("None"));
            Assert.Null(In(w, () => mouse.ai_controller));
        }
    }

    [Fact]
    public void Manipulate_organs_removes_and_adds_an_organ()
    {
        var (w, boss, pleb) = Start(this);
        using (w)
        {
            var plebMob = (mob_living_carbon_human)w.MobOf(pleb);
            Assert.NotNull(In(w, () => plebMob.get_organ_slot(ORGAN_SLOT_APPENDIX)));

            // the verb is one of the mapping ones, hidden from the console until they are enabled
            boss.Session.DevCommand("admin-verb manipulate_organs Pleb");
            w.Run(Second / 2);
            Assert.Null(Window(boss, "ListInputWindow"));
            boss.Session.DevCommand("admin-verb enable_mapping_verbs");
            w.Run(Second);

            boss.Session.DevCommand("admin-verb manipulate_organs Pleb");
            w.Run(Second / 2);
            Submit(w, boss, "ListInputWindow", UiValue.Of("Remove organ/implant"));
            string appendix = In(w, () => $"{((atom)plebMob.get_organ_slot(ORGAN_SLOT_APPENDIX)).name} (/obj/item/organ/appendix)");
            Submit(w, boss, "ListInputWindow", UiValue.Of(appendix));
            Assert.Null(In(w, () => plebMob.get_organ_slot(ORGAN_SLOT_APPENDIX)));

            boss.Session.DevCommand("admin-verb manipulate_organs Pleb");
            w.Run(Second / 2);
            Submit(w, boss, "ListInputWindow", UiValue.Of("Add organ"));
            Submit(w, boss, "ListInputWindow", UiValue.Of(":appendix"));
            Assert.NotNull(In(w, () => plebMob.get_organ_slot(ORGAN_SLOT_APPENDIX)));
        }
    }

    [Fact]
    public void View_variables_modify_organs_works_without_enabling_the_mapping_verbs()
    {
        var (w, _, pleb) = Start(this);
        using (w)
        {
            RealHeadlessWorld.Player dev = w.Join("Dev");
            w.Run(4 * Second);
            string plebRef = In(w, () => Dm.@ref(w.MobOf(pleb)));
            dev.Session.DevCommand("admin-verb debug_variables Pleb");
            w.Run(Second / 2);
            UiWindowState vv = dev.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "ViewVariables" && v.Merged.Get("ref").Text == plebRef);
            Assert.True(vv != null, string.Join(",", dev.Session.Replica.UiWindows.Values.Select(v => v.Interface)) + w.Err);
            Assert.True(dev.Session.UiAct(vv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of(VV_HK_MODIFY_ORGANS)))));
            w.Run(Second / 2);
            Assert.NotNull(Window(dev, "ListInputWindow"));
        }
    }

    [Fact]
    public void View_variables_actions_run_the_verbs_they_name()
    {
        var (w, boss, pleb) = Start(this);
        using (w)
        {
            string plebRef = In(w, () => Dm.@ref(w.MobOf(pleb)));
            void Option(string hook)
            {
                boss.Session.DevCommand("admin-verb debug_variables Pleb");
                w.Run(Second / 2);
                UiWindowState vv = boss.Session.Replica.UiWindows.Values.Last(v => v.Interface == "ViewVariables" && v.Merged.Get("ref").Text == plebRef);
                Assert.True(boss.Session.UiAct(vv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of(hook)))));
                w.Run(Second / 2);
            }

            // Explosion and EM Pulse ask for their ranges; the question is closed unanswered
            foreach (string hook in new[] { VV_HK_TRIGGER_EXPLOSION, VV_HK_TRIGGER_EMP })
            {
                Option(hook);
                UiWindowState range = Window(boss, "NumberInputModal");
                Assert.NotNull(range);
                Assert.True(boss.Session.UiClose(range.Window));
                w.Run(Second / 2);
            }

            // Gib, Drop Everything, Assume Direct Control and Give Direct Control each ask to confirm; "Cancel" and "No" end them
            foreach ((string hook, string answer) in new[] { (VV_HK_GIB, "Cancel"), (VV_HK_DROP_ALL, "No"), (VV_HK_DIRECT_CONTROL, "No"), (VV_HK_GIVE_DIRECT_CONTROL, "No") })
            {
                Option(hook);
                Assert.NotNull(Window(boss, "AlertModal"));
                Choose(w, boss, answer);
            }
            Assert.NotNull(w.MobOf(pleb));
            Assert.Same(w.MobOf(pleb), In(w, () => ((client)GLOB.directory["pleb"]).mob));

            // Drop Everything answered: the mob drops what it holds
            var plebMob = (mob_living_carbon_human)w.MobOf(pleb);
            In(w, () => Waiting.NoSleep(plebMob.put_in_hands(Dm.@new<obj_item_bikehorn>(get_turf(plebMob)))));
            Assert.NotEmpty(In(w, () => Dm.each<obj_item_bikehorn>(plebMob.held_items).ToList()));
            Option(VV_HK_DROP_ALL);
            Choose(w, boss, "Yes");
            w.Run(Second / 2);
            Assert.Empty(In(w, () => Dm.each<obj_item_bikehorn>(plebMob.held_items).ToList()));
        }
    }

    [Fact]
    public void View_variables_Delete_all_of_type_deletes_the_objects_of_the_type_after_two_confirmations()
    {
        var (w, boss, _) = Start(this);
        using (w)
        {
            mob bossMob = w.MobOf(boss);
            boss.Session.DevCommand("admin-verb spawn_atom /obj/item/bikehorn*:3");
            w.Run(Second);
            Assert.Equal(3, On<obj_item_bikehorn>(w, bossMob).Count);

            // the dropdown's call on one of them, as the View Variables window makes it for the admin
            using (w.World.Enter())
            {
                World.Current.usr = bossMob;
                Waiting.Detach(On<obj_item_bikehorn>(w, bossMob)[0].vv_do_topic(Dm.list(Dm.kv(VV_HK_MASS_DEL_TYPE, 1))));
            }
            w.Run(Second / 2);
            Choose(w, boss, "Strict type");
            Choose(w, boss, "Yes");
            Assert.Equal(3, On<obj_item_bikehorn>(w, bossMob).Count); // a second confirmation is asked
            Choose(w, boss, "Yes");
            w.Run(Second);
            Assert.Empty(On<obj_item_bikehorn>(w, bossMob));
        }
    }

    [Fact]
    public void Without_the_rights_the_spawn_verbs_do_nothing()
    {
        var (w, boss, pleb) = Start(this);
        using (w)
        {
            RealHeadlessWorld.Player mod = w.Join("Mod");
            w.Run(Second);
            mob modMob = w.MobOf(mod);
            int horns = On<obj_item_bikehorn>(w, modMob).Count;
            foreach (var p in new[] { mod, pleb })
            {
                p.Session.DevCommand("admin-verb spawn_atom /obj/item/bikehorn*");
                p.Session.DevCommand("admin-verb give_disease Boss");
                p.Session.DevCommand("admin-verb manipulate_organs Boss");
                p.Session.DevCommand("admin-verb give_spell Boss");
            }
            w.Run(Second);
            Assert.Equal(horns, On<obj_item_bikehorn>(w, modMob).Count);
            Assert.Empty(On<obj_item_bikehorn>(w, w.MobOf(pleb)));
            foreach (var p in new[] { mod, pleb })
            {
                Assert.Null(Window(p, "ListInputWindow"));
                Assert.Null(Window(p, "AlertModal"));
            }

            // the View Variables dropdown reaches the same verbs, and their rights stop the Moderator there too
            string plebRef = In(w, () => Dm.@ref(w.MobOf(pleb)));
            mod.Session.DevCommand("admin-verb debug_variables Pleb");
            w.Run(Second / 2);
            UiWindowState vv = mod.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "ViewVariables" && v.Merged.Get("ref").Text == plebRef);
            Assert.NotNull(vv);
            foreach (string hook in new[] { VV_HK_GIVE_SPELL, VV_HK_MODIFY_ORGANS, VV_HK_GIVE_DISEASE })
                Assert.True(mod.Session.UiAct(vv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of(hook)))));
            w.Run(Second / 2);
            Assert.Null(Window(mod, "ListInputWindow"));
            Assert.Null(Window(mod, "AlertModal"));

            // while the host's Give Spell hook asks its first question
            boss.Session.DevCommand("admin-verb debug_variables Pleb");
            w.Run(Second / 2);
            UiWindowState bossVv = boss.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "ViewVariables" && v.Merged.Get("ref").Text == plebRef);
            Assert.NotNull(bossVv);
            Assert.True(boss.Session.UiAct(bossVv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of(VV_HK_GIVE_SPELL)))));
            w.Run(Second / 2);
            Assert.NotNull(Window(boss, "AlertModal"));
        }
    }
}
