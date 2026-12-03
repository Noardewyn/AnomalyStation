// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/pets/dog/dog_subtypes.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (gaps package C2).

//Less exciting dog breeds

// tg: code/modules/mob/living/basic/pets/dog/dog_subtypes.dm:4
public partial class mob_living_basic_pet_dog_pug : mob_living_basic_pet_dog
{
    // tg: code/modules/mob/living/basic/pets/dog/dog_subtypes.dm:17
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_swabable), CELL_LINE_TABLE_PUG, CELL_VIRUS_TABLE_GENERIC_MOB, 1f, 5f));
        return dot;
    }
}

// tg: code/modules/mob/living/basic/pets/dog/dog_subtypes.dm:78
public partial class mob_living_basic_pet_dog_breaddog : mob_living_basic_pet_dog
{
    // tg: code/modules/mob/living/basic/pets/dog/dog_subtypes.dm:99
    public override async DmTask on_craft_completion(DmList components = null, datum_crafting_recipe current_recipe = null, atom crafter = null)
    {
        await base.on_craft_completion(components, current_recipe, crafter);
        obj_item_organ_brain candidate = Dm.locate<obj_item_organ_brain>(contents);
        if (candidate == null || candidate.brainmob == null || candidate.brainmob.mind == null)
            return;
        await candidate.brainmob.mind.transfer_to(this);
        to_chat(this, I18n.T("[]<b> You're a harmless dog/bread hybrid that everyone loves. People can take bites out of you if they're hungry, but you regenerate health so quickly that it generally doesn't matter. You're remarkably resilient to any damage besides this and it's hard for you to really die at all. You should go around and bring happiness and free bread to the station!\t'I’m not alone, and you aren’t either'</b>", span_boldbig(I18n.T("You are a bread dog!"))));
        object default_name = "Kobun";
        object new_name = await sanitize_name(reject_bad_text(await tgui_input_text(this, I18n.T("You are \\the []. Would you like to change your name to something else?", this), "Name change", default_name, MAX_NAME_LEN)), cap_after_symbols: FALSE);
        if (Dm.truthy(new_name))
        {
            to_chat(this, span_notice(I18n.T("Your name is now <b>[]</b>!", new_name)));
            name = Dm.str(new_name);
            real_name = Dm.str(new_name);
        }
    }

    // tg: code/modules/mob/living/basic/pets/dog/dog_subtypes.dm:115
    public override object Life(object seconds_per_tick = null, params object[] __extra)
    {
        seconds_per_tick ??= SSMOBS_DT();
        object dot = base.Life(seconds_per_tick, __extra);
        if (!Dm.truthy(dot)) //dead or deleted
            return dot;
        if (IS_UNCONSCIOUS_OR_CRIT(this)) // consciousness check
            return dot;

        if (Dm.num(health) < Dm.num(maxHealth))
            Waiting.NoSleep(adjust_brute_loss(-4 * Dm.num(seconds_per_tick))); //Fast life regen

        foreach (mob_living_carbon humanoid_entities in Dm.each<mob_living_carbon>(view(3, this))) //Mood aura which stay as long you do not wear Sanallite as hat or carry(I will try to make it work with hat someday(obviously weaker than normal one))
            Waiting.NoSleep(humanoid_entities.add_mood_event("kobun", typeof(datum_mood_event_kobun)));
        return dot;
    }

    // tg: code/modules/mob/living/basic/pets/dog/dog_subtypes.dm:128
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        object dot = await base.attack_hand(user, modifiers, __extra);
        if (user is mob_living living_user && Dm.truthy(living_user.combat_mode) && user.reagents != null && !Dm.truthy(stat))
        {
            await ((datum_reagents)user.reagents).add_reagent(typeof(datum_reagent_consumable_nutriment), 0.4f);
            await ((datum_reagents)user.reagents).add_reagent(typeof(datum_reagent_consumable_nutriment_vitamin), 0.4f);
        }
        return dot;
    }
}
