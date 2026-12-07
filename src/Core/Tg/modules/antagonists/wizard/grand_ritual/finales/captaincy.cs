// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/finales/captaincy.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_grand_finale_usurp : datum_grand_finale
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/captaincy.dm:9
    public override async DmTask trigger(mob_living invoker)
    {
        if (invoker is not mob_living_carbon_human candidate)
            return;
        message_admins(Dm.text("[] has replaced the Captain", key_name(invoker)));
        var captains = Dm.list();
        var crew = Dm.list();
        Dm.output_to(world, sound(Dm.resource("sound/effects/magic/timeparadox2.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
        foreach (var human in Dm.each<mob_living_carbon_human>(GLOB.human_list))
        {
            if (human.mind == null)
                continue;
            await human.Unconscious(3 * SECONDS);
            if (Dm.eq(human, invoker) || Dm.truthy(is_human_invader(human)))
                continue;
            to_chat(human, span_notice(I18n.T("The world spins and dissolves. Your past flashes before your eyes, backwards.\nLife strolls back into the ocean and shrinks into nothingness, planets explode into storms of solar dust, the stars rush back to greet each other at the beginning of things and then... you snap back to the present. \nEverything is just as it was and always has been. \n\nA stray thought sticks in the forefront of your mind. \n[] \nIs... that right?",
                span_hypnophrase(I18n.T("I'm so glad that [] is our legally appointed Captain!", invoker.real_name)))));
            if (is_captain_job(human.mind.assigned_role))
            {
                captains.Add(human);
                await demote_to_assistant(human);
            }
            else if (human.stat != DEAD)
                crew.Add(human);
        }
        await dress_candidate(candidate);
        GLOB.manifest.modify(invoker.real_name, JOB_CAPTAIN, JOB_CAPTAIN);
        minor_announce(I18n.T("Captain [] on deck!", invoker.real_name));
        foreach (var former in Dm.each<mob_living_carbon_human>(captains))
            await create_vendetta(former.mind, invoker.mind);
        foreach (var other in Dm.each<mob_living_carbon_human>(crew))
            if (prob(10))
                await create_vendetta(other.mind, invoker.mind);
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/captaincy.dm:52
    public async DmTask demote_to_assistant(mob_living_carbon_human former)
    {
        Dm.@new<obj_effect_particle_effect_fluid_smoke>(get_turf(former)).lifetime = 2 * SECONDS;
        await former.unequip_everything();
        if (isplasmaman(former))
        {
            await former.equipOutfit(typeof(datum_outfit_plasmaman));
            former.@internal = former.get_item_for_held_index(2) as obj_item_tank;
        }
        else
            await former.equipOutfit(typeof(datum_outfit_job_assistant));
        GLOB.manifest.modify(former.real_name, JOB_ASSISTANT, JOB_ASSISTANT);
        var tiles = Dm.list();
        foreach (var tile in Dm.each<turf>(get_area_turfs(typeof(area_station_maintenance), subtypes: TRUE)))
            if (tile is not turf_open_space && !Dm.truthy(await tile.is_blocked_turf()))
                tiles.Add(tile);
        if (tiles.len > 0)
            await do_teleport(former, Dm.pick(tiles) as turf, no_effects: TRUE);
        Dm.@new<obj_effect_particle_effect_fluid_smoke>(get_turf(former)).lifetime = 2 * SECONDS;
    }

    // tg: code/modules/antagonists/wizard/grand_ritual/finales/captaincy.dm:76
    public async DmTask dress_candidate(mob_living_carbon_human human)
    {
        qdel(human.get_item_by_slot(ITEM_SLOT_ID) as datum);
        qdel(human.get_item_by_slot(ITEM_SLOT_EARS) as datum);
        var left = human.get_item_by_slot(ITEM_SLOT_LPOCKET) as obj_item;
        var right = human.get_item_by_slot(ITEM_SLOT_RPOCKET) as obj_item;
        var belt = human.get_item_by_slot(ITEM_SLOT_BELT) as obj_item;
        if (belt != null)
            await belt.moveToNullspace();
        qdel(human.get_item_by_slot(ITEM_SLOT_ICLOTHING) as datum);
        await human.equipOutfit(typeof(datum_outfit_job_wizard_captain));
        await equip_to_slot_then_hands(human, ITEM_SLOT_BELT, belt);
        await equip_to_slot_then_hands(human, ITEM_SLOT_LPOCKET, left);
        await equip_to_slot_then_hands(human, ITEM_SLOT_RPOCKET, right);
    }
}
