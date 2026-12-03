using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/Sleeper.jsx. The window reads the sleeper's ui_data
// (sleepers.dm:166-233): the occupant's health and damages, and the chems it can inject, each button sending tg's "inject" act with
// the reagent's type path; the door button sends "door". The kit has no margin: the Box mt={1} between the health bar and the list is
// left out, and the sections' minHeight with it.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class Sleeper
{
    // tg: Sleeper.jsx:12
    private static readonly (string Label, string Type)[] DamageTypes =
    {
        ("Brute", "bruteLoss"),
        ("Burn", "fireLoss"),
        ("Toxin", "toxLoss"),
        ("Oxygen", "oxyLoss"),
    };

    // tg: Sleeper.jsx:63  the health bar's ranges
    private static readonly (string, double, double)[] HealthRanges =
    {
        ("good", 50, double.PositiveInfinity),
        ("average", 0, 50),
        ("bad", double.NegativeInfinity, 0),
    };

    // tg: Sleeper.jsx:31
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        bool open = data.Truthy("open");
        bool occupied = data.Truthy("occupied");
        UiValue occupant = data.Field("occupant");
        // tg: Sleeper.jsx:35  the chems sorted by their lower-cased names (JavaScript's < on strings compares UTF-16 code units)
        IEnumerable<UiValue> chems = (data.Field("chems")?.Items ?? Array.Empty<UiValue>())
            .OrderBy(chem => chem.Str("name").ToLowerInvariant(), StringComparer.Ordinal);
        string occupantName = occupant.Str("name");
        string stat = occupant.Str("stat");

        // tg: Sleeper.jsx:48  <Window width={310} height={465}>
        return c.Window(310, 465, null,
            // tg: Sleeper.jsx:50
            new UiNode(UiKind.Section)
            {
                Key = "occupant",
                Title = occupantName.Length > 0 ? occupantName : "No Occupant",
                Buttons = stat.Length > 0 ? new UiNode(UiKind.Box) { Key = "stat", Bold = true, Color = occupant.Str("statstate"), Text = stat } : null,
            }.With(occupied ? OccupantRows(occupant) : Array.Empty<UiNode>()),
            // tg: Sleeper.jsx:99
            new UiNode(UiKind.Section)
            {
                Key = "medicines",
                Title = "Medicines",
                Buttons = new UiNode(UiKind.Button)
                {
                    Key = "door",
                    Icon = open ? "door-open" : "door-closed",
                    Text = open ? "Open" : "Closed",
                    OnClick = () => c.Act("door"),
                },
            }.With(
                // tg: Sleeper.jsx:111
                chems.Select(chem => new UiNode(UiKind.Button)
                {
                    Key = "chem:" + chem.Str("name"),
                    Icon = "flask",
                    Text = chem.Str("name"),
                    Disabled = !occupied || !chem.Truthy("allowed"),
                    Width = "140px",
                    OnClick = () => c.Act("inject", ("chem", chem.Str("id"))),
                })));
    }

    // tg: Sleeper.jsx:60  the health bar, the four damages against the occupant's maximum health, and the brain
    private static IEnumerable<UiNode> OccupantRows(UiValue occupant)
    {
        double maxHealth = occupant.Num("maxHealth");
        return new[]
        {
            new UiNode(UiKind.ProgressBar)
            {
                Key = "health",
                Value = occupant.Num("health"),
                MinValue = occupant.Num("minHealth"),
                MaxValue = maxHealth,
                Ranges = HealthRanges,
            },
            new UiNode(UiKind.LabeledList).With(
                DamageTypes.Select(damage => new UiNode(UiKind.LabeledItem) { Label = damage.Label }.With(
                    new UiNode(UiKind.ProgressBar)
                    {
                        Key = damage.Type,
                        Value = occupant.Num(damage.Type),
                        MinValue = 0,
                        MaxValue = maxHealth,
                        Color = "bad",
                    })).Append(
                // tg: Sleeper.jsx:87
                new UiNode(UiKind.LabeledItem)
                {
                    Key = "brain",
                    Label = "Brain",
                    Color = occupant.Truthy("brainLoss") ? "bad" : "good",
                    Text = occupant.Truthy("brainLoss") ? "Abnormal" : "Healthy",
                })),
        };
    }
}
