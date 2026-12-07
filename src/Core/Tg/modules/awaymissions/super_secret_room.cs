// Translated from tgstation (snapshot 1d99bd7f): code/modules/awaymissions/super_secret_room.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the error handling room's speaking tile and the rupee. The var blocks are generated.

// tg: code/modules/awaymissions/super_secret_room.dm:1
public partial class obj_structure_speaking_tile : obj_structure
{
    // tg: code/modules/awaymissions/super_secret_room.dm:14
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        DmFileRef json_file = Dm.file("data/npc_saves/Poly.json");
        if (!Dm.truthy(Dm.fexists(json_file)))
            return dot;
        DmList json = Dm.json_decode(Dm.file2text(json_file)) as DmList;
        shenanigans = json["phrases"] as DmList;
        return dot;
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:22
    public override async DmTask<object> interact(mob user = null, params object[] __extra)
    {
        if (!isliving(user) || Dm.truthy(speaking))
            return null;
        speaking = TRUE;

        float spoken = times_spoken_to;
        if (spoken == 0)
        {
            await SpeakPeace(Dm.list("Welcome to the error handling room.", "Something's goofed up bad to send you here.", "You should probably tell an admin what you were doing, or make a bug report."));
            foreach (obj_structure_signpost_salvation sign in Dm.each<obj_structure_signpost_salvation>(orange(7)))
            {
                sign.SetInvisibility(INVISIBILITY_NONE);
                await do_smoke(1, this, sign.loc);
                break;
            }
        }
        else if (spoken == 1)
            await SpeakPeace(Dm.list("Take that ladder up.", "It'll send you back to the station.", "Hopefully you'll never need to see this place again."));
        else if (spoken == 2)
            await SpeakPeace(Dm.list("Curious about what happened?", "Somehow your corporeal form was sent to nullspace with you still in it.", "Lucky for you this room exists to save you from that horrible fate."));
        else if (spoken == 3)
            await SpeakPeace(Dm.list("So yeah, you're welcome.", "Anyway don't you have things to do?", "There's no real point to sticking around here forever."));
        else if (spoken == 4)
            await SpeakPeace(Dm.list("I'm flattered you care this much about this room.", "However it's not proper to just stand in here all shift and see what I'll say.", "I'm going to work hard to be more boring so you'll leave."));
        else if (spoken >= 5 && spoken <= 8)
            await SpeakPeace(Dm.list("..."));
        else if (spoken == 9)
            await SpeakPeace(Dm.list("Alright maybe that's <b>too</b> boring.", "I can't keep manually typing these lines out though.", "It's hard to explain but the code structure I'm using is kind of terrible."));
        else if (spoken == 10)
        {
            await SpeakPeace(Dm.list("Oh I have an idea!", "Lets outsource this endless banter to Poly!", "Then you'll be able to keep listening to this without getting bored!"));
            if (shenanigans == null || !Dm.truthy(length(shenanigans)))
                shenanigans = Dm.list("Except the poly file is missing...");
        }
        else if ((spoken >= 11 && spoken <= 14) || (spoken >= 16 && spoken <= 50) || (spoken >= 52 && spoken <= 99) || (spoken >= 103 && spoken <= 107)
            || (spoken >= 109 && spoken <= 203) || (spoken >= 205 && spoken <= 249) || (spoken >= 252 && spoken <= 665) || (spoken >= 667 && spoken <= 999)
            || (spoken >= 1001 && spoken <= 5642))
        {
            await SpeakPeace(Dm.list(pick(shenanigans), pick(shenanigans), pick(shenanigans)));
            if (Dm.eq(Dm.mod(times_spoken_to, 10), 0))
                await SpeakPeace(Dm.list(Dm.text("That's [] times you've spoken to me by the way.", times_spoken_to)));
        }
        else if (spoken == 15)
            await SpeakPeace(Dm.list("See? Isn't this fun?", "Now you can mash this for hours without getting bored.", "Anyway I'll leave you it."));
        else if (spoken == 51)
            await SpeakPeace(Dm.list("The fun never ends around here.", "The Poly text files stores up to 500 statements.", "But you've probably heard a few repeats by now."));
        else if (spoken == 100)
            await SpeakPeace(Dm.list("And that's a solid hundred.", "Good hustle I guess.", "You've probably heard a lot of repeats by now."));
        else if (spoken == 101)
            await SpeakPeace(Dm.list("I hope you're getting the reference this room is presenting.", "As well as the more obscure meta reference this conversation is presenting.", "This stuff has layers."));
        else if (spoken == 102)
            await SpeakPeace(Dm.list("I am very tempted to just stretch this out forever.", "It's technically easier than doing this.", "Just an option."));
        else if (spoken == 108)
            await SpeakPeace(Dm.list("But you have my respect for being this dedicated to the joke.", "So tell you what we're going to do, we're going to set a goal.", "250 is your final mission."));
        else if (spoken == 204)
            await SpeakPeace(Dm.list("Notice how there was no special message at 200?", "The slow automation of what used to be meaningful milestones?", "It's all part of the joke."));
        else if (spoken == 250)
            await SpeakPeace(Dm.list("Congratulations.", "By my very loose calculations you've now wasted a decent chunk of the round doing this.", "But you've seen this meme to its conclusion, and that's an experience in itself, right?"));
        else if (spoken == 251)
        {
            await SpeakPeace(Dm.list("Anyway, here.", "I can't give you anything that would impact the progression of the round.", "But you've earned this at least."));
            var the_ride = Dm.@new<obj_item_reagent_containers_cup_glass_trophy_silver_cup>(get_turf(user));
            the_ride.name = "Overextending The Joke: Second Place";
            the_ride.desc = "There's a point where this needed to stop, and we've clearly passed it.";
        }
        else if (spoken == 252)
            await SpeakPeace(Dm.list("You know what this means right?", "Of course it's not over!", "The question becomes now is it more impressive to solider on to an unknown finish, or to have to common sense to stop here?"));
        else if (spoken == 666)
            await SpeakPeace(Dm.list("The darkness in your heart won't be filled by simple platitudes.", "You won't stop now, you're in this to the end.", "Will you reach the finish line before the round ends?"));
        else if (spoken == 1000)
            await SpeakPeace(Dm.list("The ends exists somewhere beyond meaningful milestones.", "There will be no more messages until then.", "You disgust me."));
        else if (spoken == 5643)
        {
            // NOT TRANSLATED: user.client.give_award(/datum/award/achievement/misc/time_waste, user), the achievements are not ported
            var never_ends = Dm.@new<obj_item_reagent_containers_cup_glass_trophy_gold_cup>(get_turf(user));
            never_ends.name = "Overextending The Joke: First Place";
            never_ends.desc = "And so we are left alone with our regrets.";
        }
        else
            y += 2;
        speaking = FALSE;
        times_spoken_to++;
        return null;
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:91
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        await interact(user);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:95
    public override async DmTask<object> attack_paw(mob user = null, DmList modifiers = null)
    {
        return await interact(user);
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:98
    public override async DmTask<object> attack_hulk(mob_living_carbon_human user = null, params object[] __extra)
    {
        return null;
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:101
    public override async DmTask<object> attack_larva(mob user = null, DmList modifiers = null)
    {
        return await interact(user);
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:104
    public override async DmTask<object> attack_ai(mob user = null)
    {
        return await interact(user);
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:108
    public override async DmTask<object> attack_animal(mob user = null, DmList modifiers = null)
    {
        return await interact(user);
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:111
    public virtual async DmTask SpeakPeace(DmList statements = null)
    {
        float last = length(statements); // for(var/i in 1 to statements.len): the bound is evaluated once
        for (float i = 1; i <= last; i++)
        {
            await say(span_deadsay(Dm.text("[]", statements[i])), sanitize: FALSE);
            if (i != last)
                await sleep(3 * SECONDS);
        }
    }
}

// tg: code/modules/awaymissions/super_secret_room.dm:118
public partial class obj_item_rupee : obj_item
{
    // tg: code/modules/awaymissions/super_secret_room.dm:125
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        object newcolor = pick_weight(Dm.list(Dm.kv(COLOR_GREEN, 10), Dm.kv(COLOR_BLUE, 5), Dm.kv(COLOR_RED, 3), Dm.kv(COLOR_PURPLE, 1)));
        Waiting.NoSleep(add_atom_colour(newcolor, FIXED_COLOUR_PRIORITY));
        Waiting.NoSleep(AddElement(typeof(datum_element_connect_loc), Initialize__loc_connections));
        return dot;
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:129  var/static/list/loc_connections (a proc-level static, rules 10.6)
    private static ref DmList Initialize__loc_connections => ref TgState.Current.obj_item_rupee__Initialize__loc_connections;

    // tg: code/modules/awaymissions/super_secret_room.dm:134
    [SignalHandler]
    public virtual void on_entered(datum source = null, atom_movable AM = null, params object[] __extra)
    {
        if (!ismob(AM))
            return;
        Waiting.Detach(put_in_crossers_hands(AM as mob)); // INVOKE_ASYNC(src, PROC_REF(put_in_crossers_hands), AM)
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:140
    public virtual async DmTask put_in_crossers_hands(mob crosser = null)
    {
        if (Dm.truthy(await crosser.put_in_hands(this)))
        {
            if (this != crosser.get_active_held_item())
                crosser.swap_hand();
            await equip_to_best_slot(crosser);
        }
    }

    // tg: code/modules/awaymissions/super_secret_room.dm:146
    public override async DmTask equipped__proc(mob user = null, object slot = null, float? initial = null)
    {
        playsound(get_turf(loc), Dm.resource("sound/misc/server-ready.ogg"), 50, TRUE, -1);
        await base.equipped__proc(user, slot, initial);
    }
}

public sealed partial class TgState
{
    // tg: code/modules/awaymissions/super_secret_room.dm:129  var/static/list/loc_connections = list(COMSIG_ATOM_ENTERED = PROC_REF(on_entered))
    internal DmList obj_item_rupee__Initialize__loc_connections = Dm.list(
        Dm.kv(COMSIG_ATOM_ENTERED, nameof(obj_item_rupee.on_entered)));
}
