using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/ExperimentalCloner.tsx: the experimental cloner's
// control console (game/machinery/experimental_cloner/experimental_cloner_computer.dm ui_data): the stored record, the scanner with
// its occupant and the scan button, and the pod with its progress and the cloning button. Engine-free (compiled into the tests too).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class ExperimentalCloner
{
    // tg: ExperimentalCloner.tsx:34
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        bool linkedScanner = data.Truthy("linked_scanner");
        bool linkedPod = data.Truthy("linked_pod");
        bool isScanning = data.Truthy("is_scanning");
        bool isCloning = data.Truthy("is_cloning");
        string recordName = data.Str("record_name");
        bool hasRecord = data.Truthy("record_name");
        string scannerOccupant = data.Str("scanner_occupant");
        bool hasOccupant = data.Truthy("scanner_occupant");
        double progress = data.Num("cloning_progress");

        // tg: ExperimentalCloner.tsx:56  <Section title="Stored Subject" buttons={<Button icon="x" color="bad" ...>Clear</Button>}>
        UiNode stored = new UiNode(UiKind.Section)
        {
            Key = "stored",
            Title = "Stored Subject",
            Buttons = new UiNode(UiKind.Button)
            {
                Key = "clear", Icon = "x", Color = "bad", Text = "Clear", Disabled = !hasRecord,
                Tooltip = "Clear the currently stored cloning record.",
                OnClick = () => c.Act("clear_record"),
            },
        }.With(hasRecord
            ? new UiNode(UiKind.StackItem) { Key = "record" }.With(new UiNode(UiKind.Box)
            {
                Key = "record-name", Text = recordName + " (" + Fallback(data.Str("record_species"), "Unknown") + ")",
            })
            : new UiNode(UiKind.Box) { Key = "no-record", Text = "No stored DNA on record." });

        UiNode scanner = new UiNode(UiKind.Section) { Key = "scanner", Title = "Scanner", Fill = true };
        if (!linkedScanner)
            scanner.With(new UiNode(UiKind.StackItem) { Key = "no-scanner", TextAlign = "center" }.With(new UiNode(UiKind.Box) { Key = "no-scanner-text", Text = "No scanner connected." }));
        else
        {
            var column = new UiNode(UiKind.Stack) { Key = "scanner-column", Vertical = true };
            column.With(
                new UiNode(UiKind.StackItem) { Key = "occupant-label", Bold = true }.With(new UiNode(UiKind.Box) { Key = "occupant-label-text", Bold = true, Text = "Current Occupant:" }),
                new UiNode(UiKind.StackItem) { Key = "occupant" }.With(new UiNode(UiKind.Box) { Key = "occupant-text", Text = Fallback(scannerOccupant, "None") }));
            if (hasOccupant)
                column.With(
                    new UiNode(UiKind.StackItem) { Key = "species-label" }.With(new UiNode(UiKind.Box) { Key = "species-label-text", Bold = true, Text = "Occupant Species:" }),
                    new UiNode(UiKind.StackItem) { Key = "species" }.With(new UiNode(UiKind.Box) { Key = "species-text", Text = Fallback(data.Str("scanner_species"), "Unknown") }),
                    new UiNode(UiKind.Divider) { Key = "scan-divider" },
                    new UiNode(UiKind.Button)
                    {
                        Key = "scan", Color = "good", Text = isScanning ? "Scanning..." : "Scan Now", Disabled = isScanning,
                        OnClick = () => c.Act("start_scan"),
                    });
            scanner.With(new UiNode(UiKind.StackItem) { Key = "scanner-body", TextAlign = "center" }.With(column));
        }

        UiNode pod = new UiNode(UiKind.Section) { Key = "pod", Title = "Cloning Pod", Fill = true };
        if (!linkedPod)
            pod.With(new UiNode(UiKind.StackItem) { Key = "no-pod", TextAlign = "center" }.With(new UiNode(UiKind.Box) { Key = "no-pod-text", Text = "No pod connected." }));
        else
        {
            var column = new UiNode(UiKind.Stack) { Key = "pod-column", Vertical = true };
            if (isCloning)
            {
                column.With(
                    new UiNode(UiKind.StackItem) { Key = "cloning-label" }.With(new UiNode(UiKind.Box) { Key = "cloning-label-text", Bold = true, Text = "Currently Cloning:" }),
                    new UiNode(UiKind.StackItem) { Key = "cloning" }.With(new UiNode(UiKind.Box)
                    {
                        Key = "cloning-text", Text = data.Str("cloning_name") + " (" + Fallback(data.Str("cloning_species"), "Unknown") + ")",
                    }),
                    new UiNode(UiKind.StackItem) { Key = "progress" }.With(new UiNode(UiKind.ProgressBar)
                    {
                        Key = "progress-bar", Value = progress, MinValue = 0, MaxValue = 100, Color = "good",
                    }));
                if (progress == 100)
                    column.With(new UiNode(UiKind.StackItem) { Key = "kickstart" }.With(new UiNode(UiKind.Box) { Key = "kickstart-text", Text = "Beginning neural kickstart..." }));
            }
            else
                column.With(new UiNode(UiKind.Button)
                {
                    Key = "clone", Color = "good", Text = "Begin Cloning", Disabled = !hasRecord,
                    Tooltip = hasRecord ? null : "No DNA on record.",
                    OnClick = () => c.Act("start_clone"),
                });
            pod.With(new UiNode(UiKind.StackItem) { Key = "pod-body", TextAlign = "center" }.With(column));
        }

        // tg: ExperimentalCloner.tsx:34  <Window title="Experimental Cloner" width={500} height={300} theme="ntOS95">
        c.WindowTheme = "ntOS95";
        return c.Window(500, 300, "Experimental Cloner",
            stored,
            new UiNode(UiKind.Stack) { Key = "machines", Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "scanner-item", Width = "50%" }.With(scanner),
                new UiNode(UiKind.StackItem) { Key = "pod-item", Width = "50%" }.With(pod)));
    }

    // JS's `value ?? fallback`, with the server's null (an empty text here) as the missing value
    private static string Fallback(string value, string fallback) => string.IsNullOrEmpty(value) ? fallback : value;
}
