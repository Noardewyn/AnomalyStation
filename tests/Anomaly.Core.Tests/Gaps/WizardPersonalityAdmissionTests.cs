using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

public class WizardPersonalityAdmissionTests
{
    [Fact]
    public void LivingWizardReceivesPersonalitiesArrivesAtLairAndGainsRitual()
    {
        var room = new AudioRoom(9, 9);
        var wizard = room.Join(3, 3, "Magus");
        room.In(() =>
        {
            // The isolated world supplies a loaded lair, as the syndicate role fixtures supply their base.
            var lair = locate(7, 7, 1);
            SSmapping.loaded_lazy_templates ??= Dm.list();
            SSmapping.loaded_lazy_templates[LAZY_TEMPLATE_KEY_WIZARDDEN] = Dm.TRUE;
            var reservations = Dm.list();
            reservations.Add(new object[] { null });
            ((datum_lazy_template)GLOB.lazy_templates[LAZY_TEMPLATE_KEY_WIZARDDEN]).reservations = reservations;
            Dm.@new<obj_effect_landmark_start_wizard>(lair);
            var role = Dm.@new<datum_antagonist_wizard>();
            Waiting.NoSleep(wizard.mind.add_antag_datum(role));
            Assert.Same(role, wizard.mind.has_antag_datum(typeof(datum_antagonist_wizard)));
            Assert.True(HAS_TRAIT(wizard, TRAIT_INTROVERT));
            Assert.True(Dm.@in(typeof(datum_personality_callous), wizard.personalities));
            Assert.Same(lair, get_turf(wizard));
            Assert.NotNull(role.ritual);
            Assert.True(Dm.@in(role.ritual, wizard.actions));
            Assert.True(HAS_TRAIT(wizard.mind, TRAIT_MAGICALLY_GIFTED));
        });
        room.AssertNoRuntimes();
    }
}
