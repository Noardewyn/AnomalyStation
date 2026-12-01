using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.M8;

/// <summary>
/// The data HUDs' images follow what they show: any living mob's health bar and status follow its health at once (living.dm:832's
/// updatehealth: a dog beaten and healed); a heart attack shows on the medical HUD's status when it becomes visible and goes away with it
/// (heart_attack.dm:61, :133); the launch pad's target indicator is on the diagnostic HUD, on the pad's target tile, and disappears with the
/// panel open (launch_pad.dm:39, :59, :112, :128); a patrolling bot's path is on the bot path HUD (bot_hud.dm:35); an atom's cached size
/// for its HUD's offsets is its icon file's (data_huds.dm:490).
/// </summary>
public class DataHudImagesTests
{
    private const int Second = 20;

    private static string State(atom a, object hudType) => (a.hud_list?[hudType] as image)?.icon_state;

    [Fact]
    public void ABeatenAnimalsHealthBarDropsAndComesBackAsItHeals()
    {
        var r = new AudioRoom(9, 9, seed: 15140);
        var dog = r.In(() => Dm.@new<mob_living_basic_pet_dog_corgi>(locate(4, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.Equal("hudhealth100", State(dog, HEALTH_HUD));
            Assert.Equal("hudhealthy", State(dog, STATUS_HUD));
            Waiting.NoSleep(dog.adjust_brute_loss(Dm.num(dog.maxHealth) / 2));
            Assert.Equal("hud" + RoundHealth(dog), State(dog, HEALTH_HUD));
            Assert.NotEqual("hudhealth100", State(dog, HEALTH_HUD));
            Waiting.NoSleep(dog.adjust_brute_loss(-Dm.num(dog.maxHealth)));
            Assert.Equal("hudhealth100", State(dog, HEALTH_HUD));
            Waiting.NoSleep(dog.adjust_brute_loss(Dm.num(dog.maxHealth) * 2));
            Assert.Equal((float)DEAD, dog.stat);
            Assert.Equal("huddead", State(dog, STATUS_HUD));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AHeartAttackShowsOnTheStatusOnceItIsVisibleAndGoesAwayWithIt()
    {
        var r = new AudioRoom(9, 9, seed: 15141);
        mob_living_carbon_human d = r.Dummy(4, 4);
        r.In(() =>
        {
            Waiting.NoSleep(d.apply_status_effect(typeof(datum_status_effect_heart_attack)));
            var attack = (datum_status_effect_heart_attack)d.has_status_effect(typeof(datum_status_effect_heart_attack));
            Assert.Equal("hudhealthy", State(d, STATUS_HUD));
            // stage three: the attack shows as a dangerous disease (check_virus reads TRAIT_DISEASELIKE_SEVERITY_HIGH)
            attack.time_until_stoppage = 70;
            Waiting.NoSleep(attack.tick(2));
            Assert.Equal("hudill4", State(d, STATUS_HUD));
            // cured by a shock: the status is healthy again
            attack.time_until_stoppage = 200;
            Waiting.NoSleep(attack.tick(2));
            Assert.True(QDELETED(attack));
            Assert.Equal("hudhealthy", State(d, STATUS_HUD));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheLaunchPadsTargetIsOnTheDiagnosticHudOnItsTargetTile()
    {
        var r = new AudioRoom(13, 9, seed: 15142);
        r.In(() => (get_area(locate(4, 4, 1)) as area).requires_power = FALSE);
        var pad = r.In(() => Dm.@new<obj_machinery_launchpad>(locate(4, 4, 1)));
        var alice = r.Join(6, 6, "Alice");
        r.Step(2);
        r.In(() =>
        {
            var holder = pad.hud_list[DIAG_LAUNCHPAD_HUD] as image;
            Assert.NotNull(holder);
            Assert.Equal("launchpad_target", holder.icon_state);
            Assert.Equal((float)GAME_PLANE, holder.plane);
            Assert.Equal(ABOVE_NORMAL_TURF_LAYER, holder.layer);
            Assert.Same(locate(4, 4, 1), holder.loc); // no offset yet: the pad's own tile
            var diag = GLOB.huds[DATA_HUD_DIAGNOSTIC] as datum_atom_hud;
            Assert.True(Dm.truthy(diag.hud_atoms_all_z_levels[pad]), "the pad is on the diagnostic HUD");

            pad.set_offset(3, 2);
            Assert.Same(locate(7, 6, 1), holder.loc);

            // a diagnostic HUD wearer holds the image
            Assert.False(Dm.@in(holder, alice.client.images));
            Waiting.NoSleep(alice.equip_to_slot(Dm.@new<obj_item_clothing_glasses_hud_diagnostic>(alice.loc), ITEM_SLOT_EYES));
            Assert.True(Dm.@in(holder, alice.client.images), "the diagnostic HUD shows the target");

            // the open panel takes the target away
            pad.set_panel_open(TRUE);
            Assert.Null(holder.icon_state);

            qdel(pad);
            Assert.False(Dm.truthy(diag.hud_atoms_all_z_levels[pad]), "a deleted pad leaves the HUD");
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void APatrollingBotsPathIsOnTheBotPathHud()
    {
        var r = new AudioRoom(13, 9, seed: 15144);
        r.In(() => (get_area(locate(4, 4, 1)) as area).requires_power = FALSE);
        foreach ((int x, int y, string location, string codes) in new[] { (2, 2, "A", "patrol;next_patrol=B"), (11, 7, "B", "patrol;next_patrol=A") })
        {
            r.In(() =>
            {
                var beacon = Dm.@new<obj_machinery_navbeacon>(locate(x, y, 1));
                beacon.location = location;
                beacon.codes_txt = codes;
                beacon.glob_lists_deregister();
                beacon.set_codes();
                beacon.glob_lists_register();
            });
        }
        var alice = r.Join(6, 2, "Alice");
        // the bot path HUD (tg's diagnostic eye implant, the MOD's diagnostic visor, a ghost's HUDs: TRAIT_BOT_PATH_HUD)
        r.In(() => ADD_TRAIT(alice, TRAIT_BOT_PATH_HUD, "implant"));
        var bot = r.In(() => Dm.@new<mob_living_basic_bot_cleanbot_autopatrol>(locate(3, 2, 1)));
        int most = 0, inClient = 0;
        string states = "";
        bool shown = false;
        for (int i = 0; i < 60 * Second && !shown; i++)
        {
            r.Step();
            r.In(() =>
            {
                var images = bot.active_hud_list?[DIAG_PATH_HUD] as DmList;
                most = Math.Max(most, (int)Dm.length(images));
                if (images != null && images.Count > 0)
                {
                    inClient = Math.Max(inClient, Dm.each<image>(images).Count(img => Dm.@in(img, alice.client.images)));
                    states = string.Join(",", Dm.each<image>(images).Select(img => img.icon_state).Distinct());
                }
                shown = images != null && images.Count > 0 && Dm.each<image>(images).All(img => Dm.@in(img, alice.client.images) && img.icon_state == bot.path_image_icon_state);
            });
        }
        Assert.True(shown, $"the path images: most {most}, in the client {inClient}, states {states}; the bot at {r.In(() => $"{bot.x},{bot.y} mode {bot.mode}")}");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAtomsCachedSizeIsItsIconFiles()
    {
        var r = new AudioRoom(9, 9, seed: 15143);
        r.In(() =>
        {
            var chair = Dm.@new<obj_structure_chair>(locate(4, 4, 1));
            Assert.Equal(32f, Dm.num(chair.get_cached_width()));
            Assert.Equal(32f, Dm.num(chair.get_cached_height()));
            Assert.Equal(0f, Dm.num(chair.get_hud_y_offset()));
            // a crate's sheet is 32 by 48 pixels (tg's crates.dmi): its HUD image sits 16 pixels higher
            var crate = Dm.@new<obj_structure_closet_crate>(locate(3, 3, 1));
            Assert.Equal(IconSizes.Of(crate.icon).Height, (int)Dm.num(crate.get_cached_height()));
            var big = Dm.@new<obj_structure_closet_crate>(locate(5, 5, 1));
            big.icon = Dm.resource("icons/effects/96x96.dmi");
            Assert.Equal(96f, Dm.num(big.get_cached_width()));
            Assert.Equal(96f, Dm.num(big.get_cached_height()));
            // a HUD image on it sits at its picture's top, centred
            Assert.Equal(-32f, Dm.num(big.get_hud_x_offset()));
            Assert.Equal(64f, Dm.num(big.get_hud_y_offset()));
            big.icon = null;
            Assert.Equal(0f, Dm.num(big.get_cached_width()));
        });
        r.AssertNoRuntimes();
    }
}
