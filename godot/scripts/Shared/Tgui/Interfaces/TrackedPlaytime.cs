using System.Globalization;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/TrackedPlaytime.jsx, a player's tracked playtime: the totals (ghost,
// living, admin), the jobs and the special roles as bars of hours, and for an admin the Job Playtime Exempt checkbox.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class TrackedPlaytime
{
    private const int FailTrackingDisabled = 1;
    private const int FailNoRecords = 2;

    // tg: TrackedPlaytime.jsx:61
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        double failReason = d.Num("failReason");
        UiNode content;
        if (failReason == FailTrackingDisabled)
            content = new UiNode(UiKind.Box) { Key = "fail", Text = "This server has disabled tracking." };
        else if (failReason == FailNoRecords)
            content = new UiNode(UiKind.Box) { Key = "fail", Text = "You have no records." };
        else
            content = new UiNode(UiKind.Box) { Key = "report" }.With(
                new UiNode(UiKind.Section) { Key = "total", Title = "Total" }.With(Playtimes("total", new[]
                {
                    ("Ghost", d.Num("ghostTime")), ("Living", d.Num("livingTime")), ("Admin", d.Num("adminTime")),
                })),
                new UiNode(UiKind.Section)
                {
                    Key = "jobs", Title = "Jobs",
                    Buttons = d.Truthy("isAdmin")
                        ? new UiNode(UiKind.Button) { Key = "exempt", Checkbox = d.Truthy("exemptStatus"), Text = "Job Playtime Exempt", OnClick = () => c.Act("toggle_exempt") }
                        : null,
                }.With(Playtimes("jobs", Entries(d.Get("jobPlaytimes")))),
                new UiNode(UiKind.Section) { Key = "special", Title = "Special" }.With(Playtimes("special", Entries(d.Get("specialPlaytimes")))));

        return c.Window(550, 650, "Tracked Playtime", new UiNode(UiKind.Box) { Key = "content", Scrollable = true }.With(content));
    }

    private static IEnumerable<(string Name, double Minutes)> Entries(UiValue playtimes)
        => (playtimes?.Fields ?? Array.Empty<KeyValuePair<string, UiValue>>()).Select(f => (f.Key, f.Value.Kind == UiValueKind.Number ? f.Value.Number : 0));

    // tg: TrackedPlaytime.jsx:16  PlaytimeSection
    private static UiNode Playtimes(string key, IEnumerable<(string Name, double Minutes)> playtimes)
    {
        List<(string Name, double Minutes)> sorted = playtimes.Where(p => p.Minutes != 0).OrderByDescending(p => p.Minutes).ToList();
        if (sorted.Count == 0)
            return new UiNode(UiKind.Box) { Key = key, Text = "No recorded playtime hours for this section." };

        double mostPlayed = sorted[0].Minutes;
        var table = new UiNode(UiKind.Table) { Key = key };
        foreach ((string name, double minutes) in sorted)
            table.With(new UiNode(UiKind.TableRow) { Key = name }.With(
                new UiNode(UiKind.TableCell) { Key = "name", Text = name },
                new UiNode(UiKind.TableCell) { Key = "bar" }.With(new UiNode(UiKind.ProgressBar)
                {
                    Value = minutes, MaxValue = mostPlayed, Text = (minutes / 60).ToString("0.0", CultureInfo.InvariantCulture) + "h",
                })));
        return table;
    }
}
