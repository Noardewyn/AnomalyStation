// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/forgottenship.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the forgotten Cybersun ship's password, which its pamphlet tells and its voice-activated vault door answers to, the
// captain's sleeper that gives off an encrypted GPS signal, and the ship's data (the vending machine, papers, surgery disk, AI laws and
// areas; their var blocks are generated).

// forgottenship ruin
// tg: code/modules/mapfluff/ruins/spaceruin_code/forgottenship.dm:2  GLOBAL_VAR_INIT(fscpassword, generate_password())
public partial class datum_controller_global_vars : datum_controller
{
    public object fscpassword;

    // tg: code/modules/mapfluff/ruins/spaceruin_code/forgottenship.dm:2
    public virtual void InitGlobalfscpassword()
    {
        fscpassword = generate_password();
        Dm.append(ref gvars_datum_init_order, nameof(fscpassword));
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/forgottenship.dm:4
    public static object generate_password()
    {
        // DEVIATION(DV939): the alphabet is read from tg's strings file; a world booted without the strings (a bare test world) has none, and pick would
        // fail the whole boot of the global variables, so the word is empty there.
        object word = Dm.num(length(GLOB.phonetic_alphabet)) != 0 ? pick(GLOB.phonetic_alphabet) : "";
        return Dm.text("[] []", word, rand(1000, 9999));
    }
}

/////////// forgottenship objects

// tg: code/modules/mapfluff/ruins/spaceruin_code/forgottenship.dm:9
public partial class obj_machinery_door_password_voice_sfc : obj_machinery_door_password_voice
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/forgottenship.dm:12
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        password = Dm.text("[]", GLOB.fscpassword);
        return dot;
    }
}

/////////// forgottenship lore

// tg: code/modules/mapfluff/ruins/spaceruin_code/forgottenship.dm:59
public partial class obj_item_paper_fluff_ruins_forgottenship_password : obj_item_paper_fluff_ruins_forgottenship
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/forgottenship.dm:62
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        default_raw_text = Dm.text("Welcome to most advanced cruiser owned by Cyber Sun Industries!<br>You might notice, that this cruiser is equipped with 12 prototype laser turrets making any hostile boarding attempts futile.<br>Other facilities built on the ship are: Simple atmospheric system, Camera system with built-in X-ray visors and Safety module, enabling emergency engines in case of... you know, emergency.<br>Emergency system will bring you to nearest syndicate pod containing everything needed for human life.<br><br><b>In case of emergency, you must remember the pod-door activation code - []</b><br><br>Cyber Sun Industries (C) 2484.", GLOB.fscpassword);
        icon_state = "paper_words";
        inhand_icon_state = "paper";
        return base.Initialize(mapload, __extra);
    }
}

/////////// forgottenship items

// tg: code/modules/mapfluff/ruins/spaceruin_code/forgottenship.dm:88
public partial class obj_structure_fluff_empty_sleeper_syndicate_captain : obj_structure_fluff_empty_sleeper_syndicate
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/forgottenship.dm:93
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_gps), "Old Encrypted Signal"));
        return dot;
    }
}
