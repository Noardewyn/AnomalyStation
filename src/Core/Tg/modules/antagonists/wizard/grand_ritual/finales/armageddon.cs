// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/wizard/grand_ritual/finales/armageddon.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.Kernel;
using Anomaly.Core.DmShim;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

public partial class datum_grand_finale_armageddon : datum_grand_finale
{
    // tg: code/modules/antagonists/wizard/grand_ritual/finales/armageddon.dm:31
    public override async DmTask trigger(mob_living invoker)
    {
        var words = Dm.list("Flames and ruin!", "Dooooooooom!!", "HAHAHAHAHAHA!! AHAHAHAHAHAHAHAHAA!!",
            "Hee hee hee!! Hoo hoo hoo!! Ha ha haaa!!", "Ohohohohohoho!!", "Cower in fear, puny mortals!",
            "Tremble before my glory!", "Pick a god and pray!", "It's no use!",
            "If the gods wanted you to live, they would not have created me!", "God stays in heaven out of fear of what I have created!",
            "Ruination is come!", "All of creation, bend to my will!");
        priority_announce(Dm.pick(words), sound: "sound/effects/magic/voidblink.ogg", sender_override: invoker.real_name, color_override: "purple");
        var location = get_turf(invoker);
        await invoker.gib(DROP_ALL_REMAINS);
        var options = doom_options(SSmapping.is_planetary());
        await unleash_doom(Dm.pick(options), location);
    }

    public DmList doom_options(object planetary)
    {
        var options = Dm.list("singularity", "tesla");
        if (!Dm.truthy(planetary))
            options.Add("meteors");
        return options;
    }

    public DmTask unleash_doom(object option, turf location)
    {
        switch (option)
        {
            case "singularity":
                Dm.@new<obj_singularity>(location).energy = 300;
                break;
            case "tesla":
                Dm.@new<obj_energy_ball>(location).energy = 200;
                break;
            case "meteors":
                GLOB.meteor_mode ??= Dm.@new<datum_meteor_mode_controller>();
                GLOB.meteor_mode.meteordelay = 0;
                GLOB.meteor_mode.start_meteor();
                priority_announce(I18n.T("Meteors have been detected on collision course with the station."), I18n.T("Meteor Alert"), ANNOUNCER_METEORS);
                break;
        }
        return DmTask.CompletedTask;
    }
}
