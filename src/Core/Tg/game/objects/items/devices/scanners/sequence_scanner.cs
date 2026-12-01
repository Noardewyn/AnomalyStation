// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/devices/scanners/sequence_scanner.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (gaps J5, D298): the scanner as an item, reading a target's mutations, the genetic makeup scan, the sequence
// display and its recharge, and the DNA console's research database and makeup buffer.

// tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:1
public partial class obj_item_sequence_scanner : obj_item
{
    // tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:30
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        dot.Add(span_notice(I18n.T("Use primary attack to scan mutations, Secondary attack to scan genetic makeup")));
        if (Dm.num(length(genetic_makeup_buffer)) > 0)
            dot.Add(span_notice(I18n.T("It has the genetic makeup of \"[]\" stored inside its buffer", genetic_makeup_buffer["name"])));
        return dot;
    }

    // tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:36
    public override async DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        if (interacting_with is obj_machinery_computer_dna_console console)
        {
            if (console.stored_research != null)
            {
                to_chat(user, span_notice(I18n.T("[] linked to central research database.", name)));
                discovered = console.stored_research.discovered_mutations;
            }
            else
                to_chat(user, span_warning(I18n.T("No database to update from.")));
            return ITEM_INTERACT_SUCCESS;
        }

        if (!isliving(interacting_with))
            return NONE;

        add_fingerprint(user);

        //no scanning if its a husk or DNA-less Species
        if (!HAS_TRAIT(interacting_with, TRAIT_GENELESS) && !HAS_TRAIT(interacting_with, TRAIT_BADDNA))
        {
            user.visible_message(span_notice(I18n.T("[] analyzes []'s genetic sequence.", user, interacting_with)));
            balloon_alert(user, I18n.T("sequence analyzed"));
            playsound(user, Dm.resource("sound/items/healthanalyzer.ogg"), 50); // close enough
            gene_scan(interacting_with as mob_living_carbon, user);
            return ITEM_INTERACT_SUCCESS;
        }

        user.visible_message(span_notice(I18n.T("[] fails to analyze []'s genetic sequence.", user, interacting_with)), span_warning(I18n.T("[] has no readable genetic sequence!", interacting_with)));
        return ITEM_INTERACT_BLOCKING;
    }

    // tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:59
    public override async DmTask<object> interact_with_atom_secondary(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        if (interacting_with is obj_machinery_computer_dna_console console)
        {
            object buffer_index = await tgui_input_number(user, I18n.T("Slot:"), I18n.T("Which slot to export:"), 1, LAZYLEN(console.genetic_makeup_buffer), 1);
            console.genetic_makeup_buffer[buffer_index] = genetic_makeup_buffer;
            return ITEM_INTERACT_SUCCESS;
        }

        if (!isliving(interacting_with))
            return NONE;

        add_fingerprint(user);

        //no scanning if its a husk, DNA-less Species or DNA that isn't able to be copied by a changeling/disease
        if (!HAS_TRAIT(interacting_with, TRAIT_GENELESS) && !HAS_TRAIT(interacting_with, TRAIT_BADDNA) && !HAS_TRAIT(interacting_with, TRAIT_NO_DNA_COPY))
        {
            user.visible_message(span_warning(I18n.T("[] is scanning []'s genetic makeup.", user, interacting_with)));
            if (!Dm.truthy(await do_after(user, 3 * SECONDS, interacting_with)))
            {
                balloon_alert(user, I18n.T("scan failed!"));
                user.visible_message(span_warning(I18n.T("[] fails to scan []'s genetic makeup.", user, interacting_with)));
                return ITEM_INTERACT_BLOCKING;
            }
            makeup_scan(interacting_with as mob_living_carbon, user);
            balloon_alert(user, I18n.T("makeup scanned"));
            return ITEM_INTERACT_SUCCESS;
        }

        user.visible_message(span_notice(I18n.T("[] fails to analyze []'s genetic makeup.", user, interacting_with)), span_warning(I18n.T("[] has no readable genetic makeup!", interacting_with)));
        return ITEM_INTERACT_BLOCKING;
    }

    // tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:85
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        await display_sequence(user as mob_living);
        return null;
    }

    // tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:88
    public override async DmTask<object> attack_self_tk(mob user = null) => null;

    ///proc for scanning someone's mutations
    // tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:92
    public virtual void gene_scan(mob_living_carbon target = null, mob_living user = null)
    {
        if (target == null || !Dm.truthy(target.has_dna()))
            return;

        //add target mutations to list as well as extra mutations.
        //dupe list as scanner could modify target data
        buffer = LAZYLISTDUPLICATE(target.dna.mutation_index);
        DmList active_mutations = Dm.list();
        foreach (datum_mutation mutation in Dm.each<datum_mutation>(target.dna.mutations))
        {
            LAZYSET(ref buffer, mutation.type, GET_SEQUENCE(mutation.type));
            active_mutations.Add(mutation.type);
        }

        to_chat(user, span_notice(I18n.T("Subject []'s DNA sequence has been saved to buffer.", target.name)));
        foreach (object mutation in Dm.each(buffer))
        {
            //highlight activated mutations
            if (Dm.truthy(LAZYFIND(active_mutations, mutation)))
                to_chat(user, span_boldnotice(Dm.str(get_display_name(mutation))));
            else
                to_chat(user, span_notice(Dm.str(get_display_name(mutation))));
        }
    }

    // tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:162
    public virtual object get_display_name(object mutation = null)
    {
        datum_mutation mutation_instance = GET_INITIALIZED_MUTATION(mutation) as datum_mutation;
        if (mutation_instance == null)
            return "ERROR";
        if (Dm.@in(mutation, discovered))
            return Dm.text("[] ([])", mutation_instance.name, mutation_instance.alias);
        else
            return mutation_instance.alias;
    }

    ///proc for scanning someone's genetic makeup
    // tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:113
    public virtual void makeup_scan(mob_living_carbon target = null, mob_living user = null)
    {
        if (target == null || !Dm.truthy(target.has_dna()))
            return;

        genetic_makeup_buffer = Dm.list(
            Dm.kv("label", Dm.text("Analyzer Slot:[]", target.real_name)),
            Dm.kv("UI", target.dna.unique_identity),
            Dm.kv("UE", target.dna.unique_enzymes),
            Dm.kv("UF", target.dna.unique_features),
            Dm.kv("name", target.real_name),
            Dm.kv("blood_type", target.get_bloodtype()));
    }

    // tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:124
    public virtual async DmTask display_sequence(mob_living user = null)
    {
        if (!Dm.truthy(length(buffer)) || !Dm.truthy(ready))
            return;
        DmList options = Dm.list();
        foreach (object mutation in Dm.each(buffer))
            options.Add(get_display_name(mutation));

        object answer = await tgui_input_list(user, I18n.T("Analyze Potential"), I18n.T("Sequence Analyzer"), sort_list(options) as DmList);
        if (answer == null)
            return;
        if (!Dm.truthy(ready) || !Dm.truthy(await user.can_perform_action(this, Dm.bitor(Dm.bitor(NEED_LITERACY, NEED_LIGHT), FORBID_TELEKINESIS_REACH))))
            return;

        object sequence = null;
        foreach (object mutation in Dm.each(buffer)) //this physically hurts but i dont know what anything else short of an assoc list
        {
            if (Dm.eq(get_display_name(mutation), answer))
            {
                sequence = buffer[mutation];
                break;
            }
        }

        if (Dm.truthy(sequence))
        {
            string display = "";
            float blocks = Dm.num(length_char(sequence)) / DNA_MUTATION_BLOCKS - 1;
            for (int i = 0; i <= blocks; i++)
            {
                if (i != 0)
                    display += "-";
                display += copytext_char(sequence, 1 + i * DNA_MUTATION_BLOCKS, DNA_MUTATION_BLOCKS * (1 + i) + 1);
            }

            to_chat(user, Dm.text("[]<br>", span_boldnotice(display)));
        }

        ready = FALSE;
        icon_state = $"{icon_state}_recharging";
        _addtimer(Dm.@new<datum_callback>(this, nameof(recharge)), cooldown, TIMER_UNIQUE, file: "code/game/objects/items/devices/scanners/sequence_scanner.dm", line: 154);
    }

    // tg: code/game/objects/items/devices/scanners/sequence_scanner.dm:156
    public virtual void recharge()
    {
        icon_state = Dm.initial(this, nameof(icon_state)) as string;
        ready = TRUE;
    }
}
