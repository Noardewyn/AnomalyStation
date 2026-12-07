using System;
using System.Collections.Generic;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// DEVIATION(DV764): the Alt clicks tg handles and never names (docs/ai/research/unnamed-clicks.md), each named from its tg click_alt in the
// words of its feedback text. A name is what the click does now; null where it does something only some other way. `dead` marks a handler that
// in every unnamed state only refuses or does nothing, so the click then is no action at all (HintNames.DoesNothing). Every row's handler is
// tg's click_alt of the row's type (the file and line in docs/ai/research/unnamed-clicks.md).
public static partial class HintNames
{
    private static (Type, string, ScreentipHint, Func<mob, atom, string>, bool) Alt<T>(Func<mob, T, string> name, bool dead = false) where T : atom
        => (typeof(T), "click_alt", AltClick, (user, target) => target is T t ? name(user, t) : null, dead);

    private static string T(string text) => I18n.T(text);

    private static IEnumerable<(Type, string, ScreentipHint, Func<mob, atom, string>, bool)> AltClicks() =>
    [
        // code/game/machinery
        Alt<obj_item_grenade_barrier>((_, _) => T("Change mode")),
        Alt<obj_machinery_computer_dna_console>((_, c) => c.diskette != null ? T("Remove disk") : null, true),
        Alt<obj_machinery_computer_piratepad_control_civilian>((_, c) => c.inserted_scan_id != null ? T("Remove ID") : null, true),
        Alt<obj_machinery_computer_prisoner>((_, c) => c.contained_id != null ? T("Remove ID") : null, true),
        Alt<obj_machinery_defibrillator_mount>((_, m) => m.defib != null && !Dm.truthy(m.clamps_locked) ? T("Remove defibrillator") : null, true),
        Alt<obj_machinery_dna_infuser>((_, m) => !Dm.truthy(m.infusing) && m.infusing_from != null ? T("Remove sample") : null, true),
        Alt<obj_machinery_harvester>((_, m) => Dm.truthy(m.panel_open) ? T("Rotate output")
            : !Dm.truthy(m.harvesting) && !Dm.truthy(m.state_open) && m.occupant != null ? T("Start harvesting") : null, true),
        Alt<obj_machinery_sleeper>((_, m) => Dm.truthy(m.state_open) ? T("Close") : T("Open")),
        Alt<obj_machinery_space_heater_improvised_chem_heater>((_, m) => m.beaker != null ? T("Remove beaker") : null, true),
        Alt<obj_machinery_stasis>((_, m) => Dm.world.time < Dm.num(m.stasis_can_toggle) ? null : Dm.truthy(m.stasis_enabled) ? T("Turn off") : T("Turn on"), true),

        // code/game/objects
        Alt<obj_item_airlock_painter_decal_cyborg>((_, _) => null, true),
        Alt<obj_item_airlock_painter>((_, p) => p.ink != null ? T("Remove ink") : null, true),
        Alt<obj_item_analyzer>((_, a) => Dm.truthy(a.cooldown) ? null : T("Check barometer"), true),
        Alt<obj_item_borg_apparatus_organ_storage>((_, a) => a.stored != null ? T("Drop organ") : null, true),
        Alt<obj_item_borg_apparatus>((user, a) => a.stored != null && issilicon(user) ? T("Drop item") : null, true),
        Alt<obj_item_borg_cleaner_box>((_, b) => Dm.truthy(b.locked) ? T("Unlock") : T("Lock")),
        Alt<obj_item_broadcast_camera>((_, c) => Dm.truthy(c.active_microphone) ? T("Microphone off") : T("Microphone on")),
        Alt<obj_item_construction_plumbing>((_, _) => T("Open menu")),
        Alt<obj_item_desynchronizer>((_, _) => T("Set duration")),
        Alt<obj_item_flamethrower>((_, f) => f.ptank != null ? T("Remove tank") : null),
        Alt<obj_item_geiger_counter>((_, g) => Dm.truthy(g.scanning) ? T("Reset count") : null, true),
        Alt<obj_item_healthanalyzer>((_, h) => Dm.eq(h.mode, SCANNER_NO_MODE) ? null
            : Dm.eq(h.mode, SCANNER_VERBOSE) ? T("Hide limb damage") : T("Show limb damage"), true),
        Alt<obj_item_implantpad>((_, p) => Dm.truthy(p.inserted_case) ? T("Remove case") : null, true),
        Alt<obj_item_lipstick>((_, _) => T("Change style")),
        Alt<obj_item_pillow>((_, p) => p.pillow_trophy != null ? T("Remove tag") : null, true),
        Alt<obj_item_plunger>((_, _) => T("Set layer")),
        Alt<obj_item_quantum_keycard>((_, k) => k.qpad != null ? T("Unlink") : null, true),
        Alt<obj_item_radio_headset>((user, h) => user is mob_living && Dm.truthy(h.command)
            ? Dm.truthy(h.use_command) ? T("Loud mode off") : T("Loud mode on") : null, true),
        Alt<obj_item_reagent_containers_borghypo>((_, _) => T("Set amount")),
        Alt<obj_item_rwd>((_, _) => T("Change cable layer")),
        Alt<obj_item_spear_explosive>((_, _) => T("Set war cry")),
        Alt<obj_item_stack_medical_mesh>((_, _) => null, true),
        Alt<obj_item_stack_wrapping_paper>((_, _) => T("Change colors")),
        Alt<obj_item_storage_belt_sheath>((_, s) => Dm.truthy(Dm.length(s.contents)) ? T("Draw") : null, true),
        Alt<obj_item_storage_bubblegum_wrapper>((_, w) => Dm.locate<obj_item_food_bubblegum>(w.contents) != null ? T("Take gum") : null, true),
        Alt<obj_item_storage_lockbox_medal>((_, b) => Dm.truthy(b.atom_storage.locked) ? null : Dm.truthy(b.open) ? T("Close lid") : T("Open lid"), true),
        Alt<obj_item_swapper>((_, s) => !QDELETED(s.linked_swapper) ? T("Unlink") : null, true),
        Alt<obj_item_tank_internals>((user, t) => user is mob_living_carbon c ? c.@internal == t ? T("Turn off internals") : T("Turn on internals") : null),
        Alt<obj_item_taperecorder>((_, r) => r.mytape != null && !Dm.truthy(r.playing) && !Dm.truthy(r.recording) ? T("Play") : null),
        Alt<obj_item_training_toolbox>((_, _) => T("Press Lap")),
        Alt<obj_structure_chair_bronze>((_, c) => Dm.truthy(Dm.bitand(c.datum_flags, DF_ISPROCESSING)) ? T("Stop spinning") : T("Spin")),
        Alt<obj_structure_closet_crate_secure_loot>((_, c) => Dm.truthy(c.locked) ? T("Enter code") : Dm.truthy(c.opened) ? T("Close") : T("Open")),
        Alt<obj_structure_etherealball>((_, b) => Dm.truthy(b.anchored) ? T("Unlock") : T("Lock")),
        Alt<obj_structure_sacrificealtar>((_, a) => Dm.truthy(a.has_buckled_mobs()) ? T("Sacrifice") : null, true),
        Alt<obj_structure_training_machine>((_, m) => Dm.truthy(m.has_buckled_mobs()) ? T("Unbuckle")
            : m.attached_item != null && !Dm.truthy(Dm.bitand(m.obj_flags, EMAGGED)) ? T("Remove item") : null, true),

        // code/modules
        Alt<obj_structure_sign_painting>((_, p) => p.current_canvas != null ? T("Change frame") : null, true),
        Alt<obj_machinery_atmospherics_components_unary>((user, _) => HAS_TRAIT(user, TRAIT_VENTCRAWLER_NUDE) || HAS_TRAIT(user, TRAIT_VENTCRAWLER_ALWAYS)
            ? T("Crawl in") : null, true),
        Alt<obj_machinery_portable_atmospherics_pipe_scrubber>((_, _) => null, true),
        Alt<obj_machinery_portable_atmospherics>((_, p) => Dm.truthy(p.holding) ? T("Remove tank") : null, true),
        Alt<obj_item_toy_cards_deck>((_, d) => HAS_TRAIT(d, TRAIT_WIELDED) ? T("Shuffle") : null, true),
        Alt<obj_item_supplypod_beacon>((_, b) => b.express_console != null ? T("Unlink") : null, true),
        Alt<obj_item_clothing_glasses_debug>((_, g) => Dm.truthy(g.xray) ? T("X-ray off") : T("X-ray on")),
        Alt<obj_item_clothing_glasses_eyepatch>((_, _) => T("Flip")),
        Alt<obj_item_clothing_head_costume_rice_hat>((_, h) => Dm.truthy(h.reversed) ? T("Raise") : T("Lower")),
        Alt<obj_item_clothing_head_fedora_inspector_hat>((_, _) => T("Set prefix")),
        Alt<obj_item_clothing_head_helmet_sec>((_, _) => T("Flip visor")),
        Alt<obj_item_clothing_head_helmet_space>((_, h) => Dm.truthy(h.has_visor) ? T("Adjust visor") : null),
        Alt<obj_item_clothing_head_soft>((_, _) => T("Flip")),
        Alt<obj_item_clothing_mask_animal>((_, m) => Dm.truthy(Dm.bitand(m.clothing_flags, VOICEBOX_TOGGLABLE))
            ? Dm.truthy(Dm.bitand(m.clothing_flags, VOICEBOX_DISABLED)) ? T("Voicebox on") : T("Voicebox off") : null),
        // held, not worn and not tied on the head: a mask ties up on the neck, a neckerchief unties
        Alt<obj_item_clothing_mask_bandana>((user, b) => Dm.truthy(user.is_holding(b)) && !Dm.truthy(Dm.bitand(b.slot_flags, ITEM_SLOT_HEAD))
            ? Dm.truthy(Dm.bitand(b.slot_flags, ITEM_SLOT_MASK)) ? T("Tie on neck") : T("Untie") : null),
        Alt<obj_item_clothing_mask_breath>((_, m) => Dm.truthy(m.adjustable) ? T("Adjust") : null),
        Alt<obj_item_clothing_mask_facescarf>((_, _) => T("Adjust")),
        Alt<obj_item_clothing_suit_hooded_wintercoat>((_, c) => Dm.truthy(c.can_altclick_zip) ? Dm.truthy(c.zipped) ? T("Unzip") : T("Zip") : null, true),
        Alt<obj_item_clothing_suit_space>((_, s) => Dm.truthy(s.cell_cover_open) ? T("Close cell cover") : T("Open cell cover")),
        Alt<obj_item_detective_scanner>((_, _) => T("Clear logs")),
        Alt<obj_machinery_icecream_vat>((_, v) => v.custom_ice_cream_beaker != null ? T("Remove beaker") : null, true),
        Alt<obj_machinery_biogenerator>((_, b) => b.beaker != null ? T("Remove beaker") : null, true),
        Alt<obj_item_clothing_suit_hooded_cloak_goliath>((user, c) => Dm.truthy(user.is_holding(c)) ? T("Adjust") : null),
        Alt<obj_item_stack_marker_beacon>((_, _) => T("Select color")),
        Alt<obj_machinery_mineral_ore_redemption>((_, m) => Dm.truthy(m.panel_open) ? T("Rotate input and output") : null, true),
        Alt<obj_structure_marker_beacon>((_, _) => T("Select color")),
        // unlock_with_id: refused when emagged, with the maintenance panel open or without access
        Alt<mob_living_basic_bot>((user, b) => !Dm.truthy(Dm.bitand(b.bot_access_flags, BOT_COVER_EMAGGED | BOT_COVER_MAINTS_OPEN)) && Dm.truthy(Waiting.NoSleep(b.allowed__proc(user)))
            ? Dm.truthy(Dm.bitand(b.bot_access_flags, BOT_COVER_LOCKED)) ? T("Unlock") : T("Lock") : null),
        Alt<obj_item_brain_processor_positronic>((_, _) => T("Set personality")),
        // the frame's own click_alt passes the click to its computer (computer.dm:239): the ID first, then a pAI
        Alt<obj_machinery_modular_computer>((user, m) => m.cpu == null || issilicon(user) ? null
            : m.cpu.stored_id != null ? T("Remove ID") : m.cpu.inserted_pai is obj_item_pai_card ? T("Remove pAI") : null, true),
        Alt<obj_item_paper_carbon>((_, _) => null, true),
        Alt<obj_item_paper>((_, _) => T("Fold plane")),
        Alt<obj_item_papercutter>((_, c) => c.stored_paper != null ? T("Take paper")
            : c.stored_blade != null && !Dm.truthy(c.blade_secured) ? T("Take blade") : null, true),
        Alt<obj_structure_pipe_cleaner>((_, _) => T("Pull up")),
        Alt<obj_item_gun_ballistic_automatic_l6_saw>((_, g) => Dm.truthy(g.cover_open) ? T("Close cover") : T("Open cover")),
        Alt<obj_item_gun_ballistic_bow>((_, b) => b.chambered != null ? T("Take arrow") : null, true),
        Alt<obj_item_reagent_containers_chem_pack>((_, p) => Dm.truthy(Dm.bitand((p.reagents as datum_reagents)?.flags, SEALED_CONTAINER)) ? null : T("Seal"), true),
        Alt<obj_item_sales_tagger>((_, _) => T("Set profit cut")),
        // only a mind whose antagonist can hijack (emergency_console.dm:45)
        Alt<obj_machinery_computer_emergency_shuttle>((user, _) => Dm.truthy(user.mind?.get_hijack_speed()) ? T("Hijack") : null, true),
        Alt<obj_machinery_transport_crossing_signal>((user, s) => Dm.truthy(s.panel_open) && Dm.eq((user.get_active_held_item() as obj_item)?.tool_behaviour, TOOL_WRENCH)
            ? T("Rotate") : null, true),
        // a rider's Alt click is the vehicle's (it takes the key out); anyone else's opens or shuts the hood
        Alt<obj_vehicle_ridden_golfcart>((user, c) => Dm.@in(user, c.buckled_mobs) ? c.inserted_key != null ? T("Remove key") : null
            : Dm.truthy(c.hood_open) ? T("Close hood") : T("Open hood"), true),
        Alt<obj_vehicle_ridden_lavaboat_dragon>((_, _) => T("Bottle")),
        Alt<obj_vehicle_ridden>((user, v) => v.inserted_key != null && v.is_occupant(user) ? T("Remove key") : null, true),
        Alt<obj_machinery_mailsorter>((_, m) => Dm.truthy(m.panel_open) ? T("Rotate output") : null, true),
    ];
}
