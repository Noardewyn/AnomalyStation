// Translated from tgstation (snapshot 1d99bd7f): code/game/machinery/experimental_cloner/experimental_cloning_record.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the data the experimental cloner keeps to clone someone (name, DNA, quirks, brain traumas, age, build, athletics,
// voice and height), taken from a subject, copied and applied to a clone. The var block is generated.

/// Data we store to clone someone
// tg: code/game/machinery/experimental_cloner/experimental_cloning_record.dm:2
public partial class datum_experimental_cloning_record : datum
{
    /// Record data from a human subject
    // tg: code/game/machinery/experimental_cloner/experimental_cloning_record.dm:25
    public virtual async DmTask create_profile(mob_living_carbon_human subject = null)
    {
        name = subject.real_name;
        dna = await Dm.new_async(subject.dna.type) as datum_dna;
        await subject.dna.copy_dna(dna);
        age = subject.age;
        physique = subject.physique;
        object skill_level = subject.mind?.get_skill_level(typeof(datum_skill_athletics));
        athletics_level = Dm.truthy(skill_level) ? skill_level : SKILL_LEVEL_NONE;
        height = subject.mob_height;

        quirks = Dm.list();
        foreach (datum_quirk quirk in Dm.each<datum_quirk>(subject.quirks))
            LAZYADD(ref quirks, quirk.type);

        brain_traumas = Dm.list();
        foreach (datum_brain_trauma trauma in Dm.each<datum_brain_trauma>(subject.get_traumas()))
            LAZYADD(ref brain_traumas, trauma.type);

        voice = subject.voice;
        voice_filter = subject.voice_filter;
    }

    /// Duplicates our data
    // tg: code/game/machinery/experimental_cloner/experimental_cloning_record.dm:46
    public virtual async DmTask<object> create_copy()
    {
        datum_experimental_cloning_record new_record = Dm.@new<datum_experimental_cloning_record>();
        new_record.name = name;
        new_record.dna = await Dm.new_async(dna.type) as datum_dna;
        await dna.copy_dna(new_record.dna);
        new_record.age = age;
        new_record.physique = physique;
        new_record.athletics_level = athletics_level;
        new_record.quirks = quirks.Copy();
        new_record.brain_traumas = brain_traumas.Copy();
        new_record.voice = voice;
        new_record.voice_filter = voice_filter;
        return new_record;
    }

    /// Apply record data to a clone
    // tg: code/game/machinery/experimental_cloner/experimental_cloning_record.dm:60
    public virtual async DmTask apply_profile(mob_living_carbon_human subject = null)
    {
        subject.name = Dm.str(name);
        subject.real_name = Dm.str(name);
        subject.age = Dm.num(age);
        subject.physique = Dm.str(physique);
        subject.mind?.set_level(typeof(datum_skill_athletics), athletics_level, silent: TRUE);
        subject.voice = voice;
        subject.voice_filter = Dm.str(voice_filter);

        await dna.copy_dna(subject.dna, Dm.bitor(COPY_DNA_SE, COPY_DNA_SPECIES));

        foreach (object quirk_type in Dm.each(quirks))
            await subject.add_quirk((Type)quirk_type, add_unique: FALSE, announce: FALSE);

        foreach (object trauma_type in Dm.each(brain_traumas))
            await subject.gain_trauma(trauma_type);

        foreach (obj_item_bodypart limb in Dm.each<obj_item_bodypart>(subject.get_bodyparts()))
            await limb.update_limb(is_creating: TRUE);

        await subject.updateappearance(mutcolor_update: TRUE);
        await subject.domutcheck();
        await subject.regenerate_icons();
    }
}
