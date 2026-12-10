// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/all_nighter.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The class is hand-written: the generated var block types bodypart_overlay as a type path.

// tg: code/datums/quirks/negative_quirks/all_nighter.dm:3
public partial class datum_quirk_all_nighter : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/all_nighter.dm:1  #define SLEEP_BANK_MULTIPLIER 10
    private const float SLEEP_BANK_MULTIPLIER = 10;

    ///essentially our "sleep bank". sleeping charges it up and its drained while awake
    public float five_more_minutes = 0; // tg: code/datums/quirks/negative_quirks/all_nighter.dm:26
    ///the overlay we put over the eyes
    public datum_bodypart_overlay_simple_bags bodypart_overlay; // tg: code/datums/quirks/negative_quirks/all_nighter.dm:28

    // tg: code/datums/quirks/negative_quirks/all_nighter.dm:4
    public datum_quirk_all_nighter()
    {
        name = "All Nighter";
        desc = "You didn't get any sleep last night, and people can tell! You'll constantly be in a bad mood and will have a tendency to sleep longer. Stimulants or a nap might help, though.";
        icon = "fa-moon";
        value = -4;
        mob_trait = "heavy_sleeper";
        gain_text = "<span class='danger'>You feel exhausted.</span>";
        lose_text = "<span class='notice'>You feel well rested.</span>";
        medical_record_text = "Patient appears to be suffering from sleep deprivation.";
        hardcore_value = 2;
        quirk_flags = 7;
    }

    // tg: code/datums/quirks/negative_quirks/all_nighter.dm:15
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        mail_goodies = Dm.list(typeof(obj_item_clothing_glasses_blindfold), typeof(obj_effect_spawner_random_bedsheet_any), typeof(obj_item_clothing_under_misc_pj_red), typeof(obj_item_clothing_head_costume_nightcap_red), typeof(obj_item_clothing_under_misc_pj_blue), typeof(obj_item_clothing_head_costume_nightcap_blue), typeof(obj_item_pillow_random)); // tg: code/datums/quirks/negative_quirks/all_nighter.dm:15
    }

    ///adds the corresponding moodlet and visual effects
    // tg: code/datums/quirks/negative_quirks/all_nighter.dm:32
    public override async DmTask add(client client_source = null)
    {
        RegisterSignal(quirk_holder, COMSIG_CARBON_REMOVE_LIMB, nameof(on_removed_limb));
        await quirk_holder.add_mood_event("all_nighter", typeof(datum_mood_event_all_nighter));
        await add_bags();
    }

    ///removes the corresponding moodlet and visual effects
    // tg: code/datums/quirks/negative_quirks/all_nighter.dm:38
    public override async DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, COMSIG_CARBON_REMOVE_LIMB);
        quirk_holder.clear_mood_event("all_nighter"); // tg passes the mood type too, which the proc ignores
        if (bodypart_overlay != null)
            await remove_bags();
    }

    ///if we have bags and lost a head, remove them
    // tg: code/datums/quirks/negative_quirks/all_nighter.dm:45
    [SignalHandler]
    public virtual void on_removed_limb(datum source = null, obj_item_bodypart removed_limb = null, object special = null, object dismembered = null)
    {
        if (bodypart_overlay != null && removed_limb is obj_item_bodypart_head)
            Waiting.NoSleep(remove_bags());
    }

    ///adds the bag overlay
    // tg: code/datums/quirks/negative_quirks/all_nighter.dm:52
    public virtual async DmTask add_bags()
    {
        var sleepy_head = quirk_holder as mob_living_carbon_human;
        var face = sleepy_head?.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart_head;
        if (face == null)
            return;
        bodypart_overlay = Dm.@new<datum_bodypart_overlay_simple_bags>(); //creates our overlay
        await face.add_bodypart_overlay(bodypart_overlay);
    }

    ///removes the bag overlay
    // tg: code/datums/quirks/negative_quirks/all_nighter.dm:61
    public virtual async DmTask remove_bags()
    {
        var sleepy_head = quirk_holder as mob_living_carbon_human;
        var face = sleepy_head?.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart_head;
        if (face != null)
            await face.remove_bodypart_overlay(bodypart_overlay);
        QDEL_NULL(ref bodypart_overlay);
    }

    /**
    *Here we actively handle our moodlet & eye bags, adding/removing them as necessary
    *
    **Logic:
    **Every second spent sleeping adds to the "sleep bank" with a multiplier of SLEEP_BANK_MULTIPLIER
    **Every waking second drains the sleep bank until empty
    **An empty sleep bank means you have bags beneath your eyes
    **An empty sleep bank AND a lack of stimulants means you have the negative moodlet
    */
    // tg: code/datums/quirks/negative_quirks/all_nighter.dm:81
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        float spt = Dm.num(seconds_per_tick);
        bool happy_camper = true;
        bool beauty_sleep = true;
        object all_nighter = quirk_holder.mob_mood?.get_mood_event("all_nighter");

        if (Dm.truthy(quirk_holder.IsSleeping()))
            five_more_minutes += SLEEP_BANK_MULTIPLIER * spt;
        else if (five_more_minutes > 0)
            five_more_minutes -= spt;
        else
        {
            beauty_sleep = false; //no sleep means eye bags

            // Defining which reagents count is handled by the reagents
            if (!HAS_TRAIT(quirk_holder, TRAIT_STIMULATED))
                happy_camper = false;
        }

        //adjusts the mood event accordingly
        if (Dm.truthy(all_nighter) && happy_camper)
            quirk_holder.clear_mood_event("all_nighter"); // tg passes the mood type too, which the proc ignores
        if (!Dm.truthy(all_nighter) && !happy_camper)
        {
            Waiting.NoSleep(quirk_holder.add_mood_event("all_nighter", typeof(datum_mood_event_all_nighter)));
            to_chat(quirk_holder, span_danger(I18n.T("You start feeling tired again.")));
        }

        //adjusts bag overlay accordingly
        if (bodypart_overlay != null && beauty_sleep)
            Waiting.NoSleep(remove_bags());
        if (bodypart_overlay == null && !beauty_sleep)
            Waiting.NoSleep(add_bags());
        return null;
    }
}
