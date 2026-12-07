// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/charged/tesla_blast.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/charged/tesla_blast.dm:1
public partial class datum_action_cooldown_spell_charged_beam_tesla : datum_action_cooldown_spell_charged_beam
{
    // tg: code/modules/spells/spell_types/charged/tesla_blast.dm:28
    [DmParams("origin", "to_beam", "bolt_energy", "bounces")]
    public override async DmTask send_beam(atom origin = null, atom to_beam = null, object bolt_energy = null, params object[] __extra)
    {
        var energy = Dm.num(bolt_energy ?? 30);
        var remaining_bounces = Dm.num(Dm.arg(__extra, 0) ?? 5);
        while (to_beam is mob_living_carbon target && !QDELETED(target))
        {
            origin.Beam(target, icon_state: Dm.text("lightning[]", rand(1, 12)), time: 0.5f * SECONDS);
            playsound(get_turf(target), Dm.resource("sound/effects/magic/lightningshock.ogg"), 50, TRUE, -1);
            if (Dm.truthy(target.can_block_magic(antimagic_flags)))
            {
                target.visible_message(
                    span_warning(I18n.T("[] absorbs the spell, remaining unharmed!", target)),
                    span_userdanger(I18n.T("You absorb the spell, remaining unharmed!")));
            }
            else
                await target.electrocute_act(energy, "Lightning Bolt", flags: SHOCK_NOGLOVES);

            if (remaining_bounces < 1)
                return;
            origin = target;
            to_beam = await get_target(target) as atom;
            energy = Math.Max(energy - energy_lost_per_bounce, energy_lost_per_bounce);
            remaining_bounces--;
        }
    }

    // tg: code/modules/spells/spell_types/charged/tesla_blast.dm:50
    public override async DmTask<object> get_target(atom center = null)
    {
        var possibles = Dm.list();
        foreach (var to_check in Dm.each<mob_living_carbon>(view(target_radius, center)))
        {
            if (to_check == center || to_check == owner)
                continue;
            if (!Dm.truthy(length(await get_path_to(center as atom_movable, to_check, max_distance: target_radius, simulated_only: FALSE))))
                continue;
            possibles.Add(to_check);
        }
        return possibles.len == 0 ? null : pick(possibles);
    }
}
