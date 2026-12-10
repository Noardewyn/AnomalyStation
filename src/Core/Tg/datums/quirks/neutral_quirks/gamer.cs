// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/gamer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/neutral_quirks/gamer.dm:2
public partial class datum_quirk_gamer : datum_quirk
{
    // tg: code/datums/quirks/neutral_quirks/gamer.dm:1  #define GAMING_WITHDRAWAL_TIME (15 MINUTES)
    private const float GAMING_WITHDRAWAL_TIME = 15 * MINUTES;

    /// Timer for gaming withdrawal to kick in (a timer id, which the port's timers give as text)
    public object gaming_withdrawal_timer = TIMER_ID_NULL; // tg: code/datums/quirks/neutral_quirks/gamer.dm:13

    // tg: code/datums/quirks/neutral_quirks/gamer.dm:3
    public datum_quirk_gamer()
    {
        name = "Gamer";
        desc = "You are a hardcore gamer, and you have a need to game. You love winning and hate losing. You only like gamer food.";
        icon = "fa-gamepad";
        value = 0;
        gain_text = "<span class='notice'>You feel the sudden urge to game.</span>";
        lose_text = "<span class='notice'>You've lost all interest in gaming.</span>";
        medical_record_text = "Patient has a severe video game addiction.";
        mob_trait = "gamer";
    }

    // tg: code/datums/quirks/neutral_quirks/gamer.dm:11
    protected internal override void dm_init_vars()
    {
        base.dm_init_vars();
        mail_goodies = Dm.list(typeof(obj_item_toy_intento), typeof(obj_item_clothing_head_fedora)); // tg: code/datums/quirks/neutral_quirks/gamer.dm:11
    }

    // tg: code/datums/quirks/neutral_quirks/gamer.dm:15
    public override DmTask add(client client_source = null)
    {
        var tongue = quirk_holder.get_organ_slot(ORGAN_SLOT_TONGUE) as obj_item_organ_tongue;
        if (tongue != null)
        {
            // Gamer diet
            tongue.liked_foodtypes = JUNKFOOD;
        }
        RegisterSignal(quirk_holder, COMSIG_MOB_WON_VIDEOGAME, nameof(won_game));
        RegisterSignal(quirk_holder, COMSIG_MOB_LOST_VIDEOGAME, nameof(lost_game));
        RegisterSignal(quirk_holder, COMSIG_MOB_PLAYED_VIDEOGAME, nameof(gamed));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/neutral_quirks/gamer.dm:24
    public override DmTask post_add()
    {
        // The gamer starts off quelled
        gaming_withdrawal_timer = (_addtimer(Dm.@new<datum_callback>(this, nameof(enter_withdrawal)), GAMING_WITHDRAWAL_TIME, TIMER_STOPPABLE, file: "code/datums/quirks/neutral_quirks/gamer.dm", line: 26));
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/neutral_quirks/gamer.dm:28
    public override DmTask remove(params object[] __extra)
    {
        var tongue = quirk_holder.get_organ_slot(ORGAN_SLOT_TONGUE) as obj_item_organ_tongue;
        if (tongue != null)
            tongue.liked_foodtypes = Dm.num(Dm.initial(tongue, (obj_item_organ_tongue t) => t.liked_foodtypes));
        UnregisterSignal(quirk_holder, COMSIG_MOB_WON_VIDEOGAME);
        UnregisterSignal(quirk_holder, COMSIG_MOB_LOST_VIDEOGAME);
        UnregisterSignal(quirk_holder, COMSIG_MOB_PLAYED_VIDEOGAME);
        return DmTask.CompletedTask;
    }

    /**
     * Gamer won a game
     *
     * Executed on the COMSIG_MOB_WON_VIDEOGAME signal
     * This signal should be called whenever a player has won a video game.
     * (E.g. Orion Trail)
     */
    // tg: code/datums/quirks/neutral_quirks/gamer.dm:43
    [SignalHandler]
    public virtual void won_game()
    {
        // Epic gamer victory
        var human_holder = quirk_holder as mob_living_carbon_human;
        Waiting.NoSleep(human_holder.add_mood_event("gamer_won", typeof(datum_mood_event_gamer_won)));
    }

    /**
     * Gamer lost a game
     *
     * Executed on the COMSIG_MOB_LOST_VIDEOGAME signal
     * This signal should be called whenever a player has lost a video game.
     * (E.g. Orion Trail)
     */
    // tg: code/datums/quirks/neutral_quirks/gamer.dm:56
    [SignalHandler]
    public virtual void lost_game()
    {
        // Executed when a gamer has lost
        var human_holder = quirk_holder as mob_living_carbon_human;
        Waiting.NoSleep(human_holder.add_mood_event("gamer_lost", typeof(datum_mood_event_gamer_lost)));
        // Executed asynchronously due to say()
        Waiting.Detach(gamer_moment());
    }

    /**
     * Gamer is playing a game
     *
     * Executed on the COMSIG_MOB_PLAYED_VIDEOGAME signal
     * This signal should be called whenever a player interacts with a video game.
     */
    // tg: code/datums/quirks/neutral_quirks/gamer.dm:69
    [SignalHandler]
    public virtual void gamed()
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        // Remove withdrawal malus
        human_holder.clear_mood_event("gamer_withdrawal");
        // Reset withdrawal timer
        if (Dm.truthy(gaming_withdrawal_timer))
            deltimer(gaming_withdrawal_timer);
        gaming_withdrawal_timer = (_addtimer(Dm.@new<datum_callback>(this, nameof(enter_withdrawal)), GAMING_WITHDRAWAL_TIME, TIMER_STOPPABLE, file: "code/datums/quirks/neutral_quirks/gamer.dm", line: 78));
    }

    // tg: code/datums/quirks/neutral_quirks/gamer.dm:81
    public virtual async DmTask gamer_moment()
    {
        // It was a heated gamer moment...
        var human_holder = quirk_holder as mob_living_carbon_human;
        await human_holder.say(Dm.text(";[]!!", pick("SHIT", "PISS", "FUCK", "CUNT", "COCKSUCKER", "MOTHERFUCKER")), forced: name);
    }

    // tg: code/datums/quirks/neutral_quirks/gamer.dm:86
    public virtual async DmTask enter_withdrawal()
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        await human_holder.add_mood_event("gamer_withdrawal", typeof(datum_mood_event_gamer_withdrawal));
    }
}
