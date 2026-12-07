// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/wizard.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/wizard/wizard.dm:4
// Admin and respawn hooks remain outside ordinary role admission.
[DmPath("/datum/antagonist/wizard")]
public partial class datum_antagonist_wizard : datum_antagonist
{
    // tg: code/modules/antagonists/wizard/wizard.dm:80
    public override async DmTask on_gain()
    {
        if (owner == null)
            throw Dm.CRASH("Wizard datum with no owner.", "code/modules/antagonists/wizard/wizard.dm", 82);
        assign_ritual();
        await equip_wizard();
        if (owner.current is mob_living living)
        {
            await living.add_personality(typeof(datum_personality_introvert));
            await living.add_personality(typeof(datum_personality_callous));
        }
        if (Dm.truthy(give_objectives))
            await create_objectives();
        if (Dm.truthy(move_to_lair))
            await send_to_lair();
        await base.on_gain();
        if (Dm.truthy(allow_rename))
            rename_wizard();
        owner.add_traits(Dm.list(TRAIT_MAGICALLY_GIFTED, TRAIT_SEE_BLESSED_TILES), REF(this));
        foreach (var blessed_hud in Dm.each<datum_atom_hud_alternate_appearance_basic_blessed_aware>(GLOB.active_alternate_appearances))
            blessed_hud.check_hud(owner.current);
        owner.set_assigned_role(SSjob.get_job_type(typeof(datum_job_space_wizard)) as datum_job);
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:99
    public override object Destroy(float? force = null)
    {
        qdel(ritual);
        ritual = null;
        return base.Destroy(force);
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:123
    public virtual void assign_ritual()
    {
        ritual = Dm.@new<datum_action_cooldown_grand_ritual>(this);
        RegisterSignal(ritual, COMSIG_GRAND_RITUAL_FINAL_COMPLETE, nameof(on_ritual_complete));
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:249
    public void on_ritual_complete(datum source)
    {
        var success = Dm.@new<datum_objective_custom>();
        success.owner = owner;
        success.explanation_text = I18n.T("Complete the Grand Ritual at least seven times.");
        success.completed = TRUE;
        objectives = Dm.list(success);
        UnregisterSignal(ritual, COMSIG_GRAND_RITUAL_FINAL_COMPLETE);
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:127
    public virtual async DmTask send_to_lair()
    {
        await SSmapping.lazy_load_template(LAZY_TEMPLATE_KEY_WIZARDDEN);
        if (owner.current == null)
            return;
        if (GLOB.wizardstart.len == 0)
        {
            SSjob.send_to_late_join(owner.current);
            to_chat(owner, I18n.T("HOT INSERTION, GO GO GO"));
        }
        await owner.current.forceMove(Dm.pick(GLOB.wizardstart) as atom);
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:138
    public virtual async DmTask create_objectives()
    {
        var roll = rand(1, 100);
        if (roll <= 30 || roll is >= 61 and <= 85)
        {
            var kill = Dm.@new<datum_objective_assassinate>();
            kill.owner = owner;
            await kill.find_target();
            objectives.Add(kill);
        }
        if (roll is >= 31 and <= 85)
        {
            var steal = Dm.@new<datum_objective_steal>();
            steal.owner = owner;
            await steal.find_target();
            objectives.Add(steal);
        }
        Type finalType = roll <= 60 ? typeof(datum_objective_escape)
            : roll <= 85 ? typeof(datum_objective_survive) : typeof(datum_objective_hijack);
        if (Dm.locate_type(finalType, objectives) == null)
        {
            var final = (datum_objective)Dm.@new(finalType);
            final.owner = owner;
            objectives.Add(final);
        }
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:184
    public override async DmTask on_removal()
    {
        // DEVIATION(DV1008): Keep victory tied to the Wizard role across body transfers until completion or removal.
        if (ritual != null)
            UnregisterSignal(ritual, COMSIG_GRAND_RITUAL_FINAL_COMPLETE);
        foreach (var spell in Dm.each<datum_action_cooldown_spell>(owner.current.actions?.Copy()))
        {
            if (!Dm.eq(spell.target, owner))
                continue;
            qdel(spell);
            Dm.remove(owner.current.actions, spell);
        }
        owner.remove_traits(Dm.list(TRAIT_MAGICALLY_GIFTED, TRAIT_SEE_BLESSED_TILES), REF(this));
        await base.on_removal();
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:194
    public virtual async DmTask equip_wizard()
    {
        if (owner.current is not mob_living_carbon_human human)
            return;
        if (Dm.truthy(strip))
            await human.delete_equipment();
        human.set_species(typeof(datum_species_human));
        if (human.age < wiz_age)
            human.age = wiz_age;
        await human.equipOutfit(outfit_type);
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:221 (set waitfor = FALSE)
    public virtual void rename_wizard() => Waiting.WaitforFalse(rename_wizard__body());

    private async DmTask rename_wizard__body()
    {
        var randomname = I18n.T("[] []", pick(GLOB.wizard_first), pick(GLOB.wizard_second));
        var wiz_mob = owner.current;
        var newname = await sanitize_name(reject_bad_text(await tgui_input_text(wiz_mob,
            I18n.T("You are the []. Would you like to change your name to something else?", name), I18n.T("Name change"), randomname, MAX_NAME_LEN)));
        if (!Dm.truthy(newname))
            newname = randomname;
        await wiz_mob.fully_replace_character_name(wiz_mob.real_name, newname);
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:206
    public override DmTask<object> ui_static_data(mob user = null) =>
        DmTask<object>.FromResult(Dm.list(Dm.kv("objectives", get_objectives()), Dm.kv("can_change_objective", can_assign_self_objectives)));

    // tg: code/modules/antagonists/wizard/wizard.dm:212
    public override DmTask<object> ui_data(mob user = null)
    {
        var progress = Dm.list(Dm.kv("remaining", GRAND_RITUAL_FINALE_COUNT - (ritual?.times_completed ?? 0)),
            Dm.kv("next_area", ritual?.target_area == null ? "" : Dm.initial(ritual.target_area, "name")));
        return DmTask<object>.FromResult(Dm.list(Dm.kv("ritual", progress)));
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:414
    public override object roundend_report()
    {
        var parts = Dm.list(printplayer(owner));
        if (ritual != null)
            parts.Add(I18n.T("<br><B>Grand Rituals completed:</B> []<br>", ritual.times_completed));
        int count = 1;
        var success = TRUE;
        foreach (var goal in Dm.each<datum_objective>(objectives))
        {
            if (!Dm.truthy(goal.check_completion()))
                success = FALSE;
            parts.Add(I18n.T("<B>Objective #[]</B>: [] []", count++, goal.explanation_text, goal.get_roundend_success_suffix()));
        }
        parts.Add(Dm.truthy(success) ? span_greentext(I18n.T("The wizard was successful!")) : span_redtext(I18n.T("The wizard has failed!")));
        var purchases = Dm.list();
        foreach (var log in Dm.each<DmList>(GLOB.wizard_spellbook_purchases_by_key[owner.key] as DmList))
        {
            var amount = Dm.num(log[LOG_SPELL_AMOUNT]);
            var bought = Dm.initial(log[LOG_SPELL_TYPE], (datum_spellbook_entry entry) => entry.name);
            purchases.Add(amount > 1 ? Dm.text("[]x []", amount, bought) : bought);
        }
        if (purchases.len > 0)
        {
            parts.Add(span_bold(I18n.T("[] used the following spells:", owner.name)));
            parts.Add(purchases.Join(", "));
        }
        else
            parts.Add(span_bold(I18n.T("[] didn't buy any spells!", owner.name)));
        return parts.Join("<br>");
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:235
    public override async DmTask<object> apply_innate_effects(mob_living mob_override = null)
    {
        var wizard = mob_override ?? owner.current;
        wizard.add_faction(ROLE_WIZARD);
        add_team_hud(wizard);
        if (ritual != null)
            await ritual.Grant(owner.current);
        return null;
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:241
    public override async DmTask remove_innate_effects(mob_living mob_override = null)
    {
        (mob_override ?? owner.current).remove_faction(ROLE_WIZARD);
        if (ritual != null)
            await ritual.Remove(mob_override ?? owner.current);
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:258
    public override object get_admin_commands()
    {
        DmList dot = base.get_admin_commands() as DmList;
        dot["Send to Lair"] = Dm.@new<datum_callback>(this, nameof(admin_send_to_lair));
        return dot;
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:262
    public virtual async DmTask admin_send_to_lair(mob admin = null)
    {
        await owner.current.forceMove(pick(GLOB.wizardstart) as atom);
    }

    // tg: code/modules/antagonists/wizard/wizard.dm:461
    public override async DmTask<object> on_respawn(mob new_character = null)
    {
        await new_character.forceMove(pick(GLOB.wizardstart) as atom);
        await equip_wizard();
        return TRUE;
    }
}

public partial class datum_antagonist_wizard_apprentice : datum_antagonist_wizard
{
    // tg: code/modules/antagonists/wizard/wizard.dm:279
    public override void assign_ritual() { }
}

public partial class datum_antagonist_wizard_academy : datum_antagonist_wizard
{
    // tg: code/modules/antagonists/wizard/wizard.dm:389
    public override void assign_ritual() { }
}
