// Translated from tgstation (snapshot 1d99bd7f): code/_globalvars/admin.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: spanname_to_formatting (the narrate verbs' span list) and the smites; the file's other globals are translated beside the code that uses them.

public partial class datum_controller_global_vars
{
    // tg: code/_globalvars/admin.dm:12  GLOBAL_LIST_INIT_TYPED(smites, /datum/smite, init_smites())
    public DmList smites;

    // tg: code/_globalvars/admin.dm:12
    public virtual void InitGlobalsmites()
    {
        smites = init_smites() as DmList;
    }

    ///A giant associative list of span names, and the associated key to create the text span. Used for narrate verbs.
    // tg: code/_globalvars/admin.dm:36  GLOBAL_LIST_INIT(spanname_to_formatting, list(...))
    public DmList spanname_to_formatting;

    // tg: code/_globalvars/admin.dm:36
    public virtual void InitGlobalspanname_to_formatting()
    {
        spanname_to_formatting = Dm.list(
            Dm.kv("Abductor", "abductor"),
            Dm.kv("Admin", "admin"),
            Dm.kv("Adminhelp", "adminhelp"),
            Dm.kv("Admin Notice", "adminnotice"),
            Dm.kv("Admin Observer OOC", "adminobserverooc"),
            Dm.kv("Admin OOC", "adminooc"),
            Dm.kv("Adminsay", "adminsay"),
            Dm.kv("AI Private Radio", "aiprivradio"),
            Dm.kv("Alert", "alert"),
            Dm.kv("Alien Alert", "alertalien"),
            Dm.kv("Syndie Alert", "alertsyndie"),
            Dm.kv("Alert Warning", "alertwarning"),
            Dm.kv("Alien", "alien"),
            Dm.kv("Average", "average"),
            Dm.kv("Bad", "bad"),
            Dm.kv("Big", "big"),
            Dm.kv("Binary Say", "binarysay"),
            Dm.kv("Blob", "blob"),
            Dm.kv("Blob Announce", "blobannounce"),
            Dm.kv("Blue", "blue"),
            Dm.kv("Blue Team Radio", "blueteamradio"),
            Dm.kv("Bold", "bold"),
            Dm.kv("Bold Announce", "boldannounce"),
            Dm.kv("Bold Danger", "bolddanger"),
            Dm.kv("Bold Italic", "bolditalic"),
            Dm.kv("Bold Nice Green", "boldnicegreen"),
            Dm.kv("Bold Notice", "boldnotice"),
            Dm.kv("Bold Warning", "boldwarning"),
            Dm.kv("Big Bold", "big bold"),
            Dm.kv("Captain-Cast", "captaincast"),
            Dm.kv("Centcom Radio", "centcomradio"),
            Dm.kv("Changeling", "changeling"),
            Dm.kv("Clown", "clown"),
            Dm.kv("Colossus", "colossus"),
            Dm.kv("Command Headset", "command_headset"),
            Dm.kv("Cult", "cult"),
            Dm.kv("Cult Bold", "cult_bold"),
            Dm.kv("Cult Bold Italic", "cult_bold_italic"),
            Dm.kv("Cult Italic", "cult_italic"),
            Dm.kv("Cult Large", "cult_large"),
            Dm.kv("Danger", "danger"),
            Dm.kv("Deadchat", "deadsay"),
            Dm.kv("Deconversion Message", "deconversion_message"),
            Dm.kv("Drone Radio", "drone"),
            Dm.kv("Engineering Radio", "engradio"),
            Dm.kv("Extremely Big", "extremelybig"),
            Dm.kv("Entertainment Radio", "enteradio"),
            Dm.kv("Game Say", "game say"),
            Dm.kv("Ghost Alert", "ghostalert"),
            Dm.kv("Green", "green"),
            Dm.kv("Green Announce", "greenannounce"),
            Dm.kv("Green Team Radio", "greenteamradio"),
            Dm.kv("Greentext", "greentext"),
            Dm.kv("Grey", "grey"),
            Dm.kv("Hierophant", "hierophant"),
            Dm.kv("Hierophant Warning", "hierophant_warning"),
            Dm.kv("Highlight", "highlight"),
            Dm.kv("His Grace", "his_grace"),
            Dm.kv("Holoparasite", "holoparasite"),
            Dm.kv("Holoparasite Bold", "holoparasite bold"),
            Dm.kv("Hypnosis", "hypnophrase"),
            Dm.kv("Icon", "icon"),
            Dm.kv("Info", "info"),
            Dm.kv("Info Plain", "infoplain"),
            Dm.kv("Interface", "interface"),
            Dm.kv("Looc", "looc"),
            Dm.kv("Medal", "medal"),
            Dm.kv("Medradio", "medradio"),
            Dm.kv("Message", "message"),
            Dm.kv("Mind Control", "mind_control"),
            Dm.kv("Monkey", "monkey"),
            Dm.kv("Narsie", "narsie"),
            Dm.kv("Narsie Small", "narsiesmall"),
            Dm.kv("Nice Green", "nicegreen"),
            Dm.kv("Notice", "notice"),
            Dm.kv("Notice Alien", "noticealien"),
            Dm.kv("OOC", "ooc"),
            Dm.kv("Papyrus", "papyrus"),
            Dm.kv("Phobia", "phobia"),
            Dm.kv("Prefix", "prefix"),
            Dm.kv("Purple", "purple"),
            Dm.kv("Radio", "radio"),
            Dm.kv("Really Big", "reallybig"),
            Dm.kv("Red", "red"),
            Dm.kv("Red Team Radio", "redteamradio"),
            Dm.kv("Red Text", "redtext"),
            Dm.kv("Golem Resonate", "resonate"),
            Dm.kv("Revenant Big Notice", "revenbignotice"),
            Dm.kv("Revenant Bold Notice", "revenboldnotice"),
            Dm.kv("Revenant Danger", "revendanger"),
            Dm.kv("Revenant Minor", "revenminor"),
            Dm.kv("Revenant Notice", "revennotice"),
            Dm.kv("Revenant Warning", "revenwarning"),
            Dm.kv("Robot", "robot"),
            Dm.kv("Rose", "rose"),
            Dm.kv("Comic Sans", "sans"),
            Dm.kv("Science Radio", "sciradio"),
            Dm.kv("Security Radio", "secradio"),
            Dm.kv("Service Radio", "servradio"),
            Dm.kv("Singing", "singing"),
            Dm.kv("Slime", "slime"),
            Dm.kv("Small", "small"),
            Dm.kv("Small Notice", "smallnotice"),
            Dm.kv("Small Notice Italic", "smallnoticeital"),
            Dm.kv("Spider Broodmother", "spiderbroodmother"),
            Dm.kv("Spider Scout", "spiderscout"),
            Dm.kv("Spider Breacher", "spiderbreacher"),
            Dm.kv("Suicide", "suicide"),
            Dm.kv("Supply Radio", "suppradio"),
            Dm.kv("Syndicate Radio", "syndradio"),
            Dm.kv("Tape Recorder", "tape_recorder"),
            Dm.kv("Tiny Notice", "tinynotice"),
            Dm.kv("Tiny Notice Italic", "tinynoticeital"),
            Dm.kv("Tiny Danger", "tinydanger"),
            Dm.kv("Tiny Nice Green", "tinynicegreen"),
            Dm.kv("Unconscious", "unconscious"),
            Dm.kv("User Danger", "userdanger"),
            Dm.kv("Warning", "warning"),
            Dm.kv("Yelling", "yell"),
            Dm.kv("Yellow Team Radio", "yellowteamradio"));
    }
}

public static partial class GlobalProcs
{
    // tg: code/_globalvars/admin.dm:5
    public static object init_smites()
    {
        DmList smites = Dm.list();
        foreach (Type smite_path in Dm.each_cast<Type>(subtypesof(typeof(datum_smite))))
        {
            // DEVIATION(DV1030): a smite whose system is not translated yet (an inert type) is not offered
            if (Attribute.IsDefined(smite_path, typeof(DmInertAttribute), inherit: false))
                continue;
            smites[Dm.initial(smite_path, "name")] = smite_path;
        }
        return smites;
    }
}
