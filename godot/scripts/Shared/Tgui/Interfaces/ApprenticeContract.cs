// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/ApprenticeContract.tsx
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
namespace Anomaly.Client.Shared.Tgui.Interfaces;

public static class ApprenticeContract
{
    public static UiNode Render(TguiContext c)
    {
        var contract = new UiNode(UiKind.Section).With(new UiNode(UiKind.Box)
        {
            Text = "If you cannot reach any of your apprentices today, you can feed the contract back into your spellbook to refund it.",
            Wrap = true,
        });
        foreach (var (school, title, details) in new[]
        {
            ("destruction", "Apprentice of Destruction", "Knows Magic Missile and Fireball."),
            ("bluespace", "Student of Translocation", "Knows Teleport and Ethereal Jaunt."),
            ("healing", "Neophyte of Restoration", "Knows Charge and Forcewall and carries a Staff of Healing."),
            ("robeless", "Robeless Pupil", "Knows Knock and Mindswap."),
        })
        {
            contract.With(new UiNode(UiKind.Section) { Title = title }.With(
                new UiNode(UiKind.Box) { Text = details, Wrap = true },
                new UiNode(UiKind.Button) { Text = "Summon", OnClick = () => c.Act("buy", ("school", school)) }));
        }
        return c.Window(620, 600, null, contract);
    }
}
