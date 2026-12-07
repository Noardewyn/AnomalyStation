// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/greentext.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/greentext.dm:11
public partial class datum_round_event_wizard_greentext : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/greentext.dm:11
    public override async DmTask<object> start()
    {
        var candidates = GLOB.player_list.Copy();
        foreach (var player in Dm.each<mob>(candidates))
            if (!ishuman(player))
                candidates.Remove(player);
        if (pick(candidates) is not mob_living_carbon_human human)
            return FALSE;
        Dm.@new<obj_item_greentext>(human.loc);
        to_chat(human, I18n.T("<font color='green'>The mythical greentext appear at your feet! Pick it up if you dare...</font>"));
        return null;
    }
}

// tg: code/modules/events/wizard/greentext.dm:45
public partial class obj_item_greentext : obj_item
{
    // tg: code/modules/events/wizard/greentext.dm:44
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(SSpoints_of_interest.make_point_of_interest(this));
        roundend_callback = Dm.@new<datum_callback>(this, nameof(check_winner));
        SSticker.OnRoundend(roundend_callback);
        return dot;
    }

    // tg: code/modules/events/wizard/greentext.dm:50
    public override async DmTask equipped__proc(mob user = null, object slot = null, float? initial = null)
    {
        await base.equipped__proc(user, slot, initial);
        to_chat(user, span_green(I18n.T("So long as you leave this place with greentext in hand you know will be happy...")));
        if (user.mind != null && length(user.mind.get_all_objectives()) > 0)
            to_chat(user, span_warning(I18n.T("... so long as you still perform your other objectives that is!")));
        holder = user as mob_living;
        if (!HAS_TRAIT(user, TRAIT_GREENTEXT_CURSED))
        {
            LAZYOR(ref color_altered_mobs, WEAKREF(user));
            ADD_TRAIT(user, TRAIT_GREENTEXT_CURSED, REF(this));
        }
        await user.add_atom_colour("#00ff00", ADMIN_COLOUR_PRIORITY);
    }

    // tg: code/modules/events/wizard/greentext.dm:61
    public override async DmTask<object> dropped(mob user = null, float? silent = null, params object[] __extra)
    {
        if (HAS_TRAIT(user, TRAIT_GREENTEXT_CURSED))
        {
            to_chat(user, span_warning(I18n.T("A sudden wave of failure washes over you...")));
            await user.add_atom_colour("#ff0000", ADMIN_COLOUR_PRIORITY);
        }
        holder = null;
        return await base.dropped(user, silent, __extra);
    }

    // tg: code/modules/events/wizard/greentext.dm:68
    public override object Destroy(float? force = null)
    {
        LAZYREMOVE(ref SSticker.round_end_events, roundend_callback);
        roundend_callback = null;
        if (Dm.truthy(LAZYLEN(color_altered_mobs)))
            Waiting.Detach(release_victims());
        return base.Destroy(force);
    }

    // tg: code/modules/events/wizard/greentext.dm:75
    public async DmTask release_victims()
    {
        var victims = Dm.list();
        foreach (var reference in Dm.each<datum_weakref>(color_altered_mobs))
            if (reference.resolve() is mob player)
                victims.Add(player);
        foreach (var player in Dm.each<mob>(Dm.truthy(quiet) ? victims : GLOB.player_list))
        {
            var messages = Dm.list(span_warning(I18n.T("A dark temptation has passed from this world!")));
            if (HAS_TRAIT(player, TRAIT_GREENTEXT_CURSED))
                messages.Add(span_green(I18n.T("You're finally able to forgive yourself...")));
            to_chat(player, messages.Join("\n"));
        }
        foreach (var player in Dm.each<mob>(victims))
        {
            REMOVE_TRAIT(player, TRAIT_GREENTEXT_CURSED, REF(this));
            if (!HAS_TRAIT(player, TRAIT_GREENTEXT_CURSED))
                await player.remove_atom_colour(ADMIN_COLOUR_PRIORITY);
        }
        LAZYNULL(ref color_altered_mobs);
    }

    // tg: code/modules/events/wizard/greentext.dm:95
    public async DmTask check_winner()
    {
        if (holder == null || !Dm.truthy(is_centcom_level(holder.z)))
            return;
        REMOVE_TRAIT(holder, TRAIT_GREENTEXT_CURSED, REF(this));
        await release_victims();
        to_chat(holder, span_green(I18n.T("At last it feels like victory is assured!")));
        await holder.mind.add_antag_datum(typeof(datum_antagonist_greentext));
        holder.log_message("won with greentext!!!", LOG_ATTACK, color: "green");
        resistance_flags = Dm.num(Dm.bitor(resistance_flags, ON_FIRE));
        qdel(this);
    }
}
