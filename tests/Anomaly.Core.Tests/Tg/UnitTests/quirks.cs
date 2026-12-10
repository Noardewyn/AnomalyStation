// Translated from tgstation (snapshot 1d99bd7f): code/modules/unit_tests/quirks.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.UnitTests;

// PARTIAL: the icons' and the medical records' checks. ADAPTED: the medical records' check runs in the toy room
// (TgToyRoom) and skips the quirk types whose own procs are not ported yet (inert), as SSquirks leaves them out of the
// game; the quirks that write their record only when added (the prosthetic limb) are checked in BodyAndItemQuirkTests, as
// adding one needs SSquirks, which this harness's room does not start. The blood deficiency's mail check is NegativeQuirkTests'
// (it needs SSquirks too); quirk_validity needs the mock client to stand in for a
// client in add_quirk, which the port's add_quirk (typed to a client) does not take.

/// Ensure every quirk has a unique icon
// tg: code/modules/unit_tests/quirks.dm:2
public sealed class datum_unit_test_quirk_icons : TgUnitTest
{
    // tg: code/modules/unit_tests/quirks.dm:4
    public override async DmTask Run()
    {
        DmList used_icons = Dm.list();

        foreach (Type quirk_type in Dm.each<Type>(valid_subtypesof(typeof(datum_quirk))))
        {
            object icon = Dm.initial(quirk_type, (datum_quirk p) => p.icon);

            if (icon == null)
            {
                TEST_FAIL(Dm.text("[] has no icon!", quirk_type));
                continue;
            }

            if (Dm.@in(icon, used_icons))
            {
                TEST_FAIL(Dm.text("[] used in both [] and []!", icon, quirk_type, used_icons[icon]));
                continue;
            }

            used_icons[icon] = quirk_type;
        }
        await DmTask.CompletedTask;
    }
}

/// Ensures that all quirks correctly initialize when added to a mob
// tg: code/modules/unit_tests/quirks.dm:21
public sealed class datum_unit_test_quirk_initial_medical_records : TgUnitTest
{
    // The port's test room (tg's unit test map is not loaded): allocated atoms initialize on its floor.
    public override void New()
    {
        base.New();
        TgToyRoom.Install(this);
    }

    // tg: code/modules/unit_tests/quirks.dm:23
    public override async DmTask Run()
    {
        mob_living_carbon_human patient = allocate<mob_living_carbon_human_consistent>();

        foreach (Type quirk_type in Dm.each<Type>(valid_subtypesof(typeof(datum_quirk))))
        {
            if (Dm.initial(quirk_type, (datum_quirk p) => p.medical_record_text) != null)
                continue;
            if (InertSeam.IsInertType(quirk_type))
                continue;
            // a quirk that writes its record when added needs SSquirks to add it, which this room does not start: the same check
            // runs in BodyAndItemQuirkTests, where it does
            if (SSquirks == null)
                continue;

            //Add quirk to a patient - so we can pass quirks that add a medical record after being assigned someone
            await patient.add_quirk(quirk_type);

            datum_quirk quirk = patient.get_quirk(quirk_type) as datum_quirk;

            TEST_ASSERT_NOTNULL(quirk?.medical_record_text, Dm.text("[] has no medical record description!", quirk_type));

            patient.remove_quirk(quirk_type);
        }
    }
}
