using System.Linq;
using Anomaly.Client.Shared.Maptext;
using Anomaly.Core.DmShim;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Owner: ui-overhaul.md section 6 (package 2, slice A). Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>One prompt beside the crosshair: the key chip's label (null: no key shown) and the server's hint text.</summary>
public readonly record struct PromptLine(string Key, string Text);

/// <summary>
/// DV760: which actions the prompt beside the crosshair lists (<see cref="KeyChips.Prompts"/>). <see cref="Classic"/> is upstream's rule: tg's screentip
/// entries that have a key of their own; <see cref="Basic"/> the primary click, the interact key and the one other action that matters most;
/// <see cref="All"/> every action the message names, the radial's included; <see cref="Off"/> none (the name alone).
/// </summary>
public enum HintMode
{
    Off,
    Classic,
    Basic,
    All,
}

/// <summary>
/// Keys as a player reads them, and the prompts for what the crosshair is on (ui-overhaul.md section 6): every key shown comes from
/// the player's bindings (<see cref="KeyBindings"/>), never a literal.
/// </summary>
public static class KeyChips
{
    /// <summary>The most click and key lines drawn beside the crosshair; the stop-pulling line comes on top of them (<see cref="MaxPromptLines"/>).</summary>
    public const int MaxClickLines = 6;

    /// <summary>The most lines in all: <see cref="MaxClickLines"/> and the stop-pulling line.</summary>
    public const int MaxPromptLines = MaxClickLines + 1;

    /// <summary>DV760: the most lines <see cref="HintMode.All"/> draws, the stop-pulling line included.</summary>
    public const int MaxAllLines = 12;

    /// <summary>How far right of the free pointer's hot spot its arrow reaches, screen pixels (the system pointer at its usual size).</summary>
    public const float PointerReach = 20f;

    /// <summary>
    /// A binding name as a player reads it: <c>MouseLeft</c> is <c>LMB</c>, <c>Ctrl_Shift_T</c> is <c>Ctrl+Shift+T</c>, <c>Key1</c> and
    /// <c>Kp1</c> are <c>1</c>, a punctuation key is its character, <c>Escape</c> is <c>Esc</c>; any other key keeps its Godot name.
    /// </summary>
    public static string Label(string binding)
    {
        if (string.IsNullOrEmpty(binding))
            return string.Empty;
        string[] parts = binding.Split('_');
        for (int i = 0; i < parts.Length; i++)
            parts[i] = KeyLabel(parts[i]);
        return string.Join("+", parts);
    }

    private static string KeyLabel(string key) => key switch
    {
        "MouseLeft" => "LMB",
        "MouseRight" => "RMB",
        "MouseMiddle" => "MMB",
        "Semicolon" => ";",
        "Apostrophe" => "'",
        "Bracketleft" => "[",
        "Bracketright" => "]",
        "Quoteleft" => "`",
        "Backslash" => "\\",
        "Comma" => ",",
        "Period" => ".",
        "Slash" => "/",
        "Minus" => "-",
        "Equal" => "=",
        "Escape" => "Esc",
        "Capslock" => "Caps Lock",
        "Pageup" => "Page Up",
        "Pagedown" => "Page Down",
        _ when key.Length == 4 && key.StartsWith("Key", StringComparison.Ordinal) && char.IsAsciiDigit(key[3]) => key[3..],
        _ when key.Length == 3 && key.StartsWith("Kp", StringComparison.Ordinal) && char.IsAsciiDigit(key[2]) => key[2..],
        _ => key,
    };

    /// <summary>The label of <paramref name="action"/>'s first bound key, or null when it is unbound.</summary>
    public static string KeyOf(KeyBindings bindings, PlayAction action)
    {
        IReadOnlyList<string> keys = bindings.KeysOf(action);
        return keys.Count == 0 ? null : Label(keys[0]);
    }

    /// <summary>
    /// The label of the first plain mouse button bound to <paramref name="action"/>, or null: the game acts on the primary and secondary
    /// click only from the mouse (GameScene.OnMouseButton), so a keyboard key bound to them is not what the player presses.
    /// </summary>
    public static string MouseButtonOf(KeyBindings bindings, PlayAction action)
    {
        foreach (string key in bindings.KeysOf(action))
        {
            if (KeyBindings.IsMouseButton(key))
                return Label(key);
        }
        return null;
    }

    // The actions a line is pressed with, in the order the prompt lists them (ui-overhaul.md section 12, "The hints, improved"): the left click with
    // the held item, the world interact key (tg's empty-hand click), then tg's screentip keys (code/__DEFINES/screentips.dm: RMB, Alt-LMB, Ctrl-LMB,
    // Shift-LMB), the move-pulled key, and the port's stop pulling.
    private static readonly PlayAction[] Order =
    {
        PlayAction.PrimaryClick, PlayAction.WorldInteract, PlayAction.SecondaryClick, PlayAction.AltInteract, PlayAction.Pull, PlayAction.Examine,
        PlayAction.MovePulled, PlayAction.StopPulling,
    };

    private static PlayAction? ActionOf(ContextHint hint) => hint.Action switch
    {
        ContextHintAction.Click => (hint.Button, hint.Modifiers) switch
        {
            (ClickButton.Left, ClickModifiers.None) => PlayAction.PrimaryClick,
            (ClickButton.Right, ClickModifiers.None) => PlayAction.SecondaryClick,
            (ClickButton.Left, ClickModifiers.Shift) => PlayAction.Examine,
            (ClickButton.Left, ClickModifiers.Ctrl) => PlayAction.Pull,
            (ClickButton.Left, ClickModifiers.Alt) => PlayAction.AltInteract, // tg's alt-click: Alt+left click, or the alt interact key
            _ => null, // Alt+right, Ctrl+right, Ctrl+Shift: no action of their own to name a key
        },
        ContextHintAction.StopPulling => PlayAction.StopPulling,
        _ => null, // the radial's drags and extras are no key press
    };

    /// <summary>
    /// What the wheel shows beside a click entry: the player's key for the action that click is (<see cref="ActionOf"/>: the primary and secondary click,
    /// examine, pull, the alt click), empty when that action has no key; <paramref name="tgChord"/>, tg's words for the chord, for a click no action is
    /// pressed with (Alt+right click, Ctrl+Shift-click, which work with any click).
    /// </summary>
    public static string ChordLabel(KeyBindings bindings, ClickButton button, ClickModifiers modifiers, string tgChord)
        => bindings != null && ActionOf(new ContextHint(button, modifiers, string.Empty)) is PlayAction action ? ChipOf(bindings, action) ?? string.Empty : tgChord;

    private static string ChipOf(KeyBindings bindings, PlayAction action) => action switch
    {
        PlayAction.PrimaryClick or PlayAction.SecondaryClick => MouseButtonOf(bindings, action),
        // tg's alt-click is also Alt with the primary click, which is not rebindable: its chip when the alt interact key is unbound
        PlayAction.AltInteract => KeyOf(bindings, action) ?? (MouseButtonOf(bindings, PlayAction.PrimaryClick) is string click ? "Alt+" + click : null),
        _ => KeyOf(bindings, action),
    };

    /// <summary>
    /// The prompt lines for the hovered target: one per way to act on it, in <see cref="Order"/>, each with the player's own key for it (the primary
    /// and secondary click's mouse button, <see cref="MouseButtonOf"/>; the first key of the others): tg's screentip entries, the first hint of each
    /// chord; the world interact key with the server's empty-hand line (<see cref="ContextHintsMessage.EmptyHand"/>, sent only while an item is held);
    /// the move-pulled key's "Move here" on a turf the server marks (<see cref="ContextHintsMessage.MoveHere"/>). A chord no action is pressed with, or
    /// whose action has no key, is left out. At most <see cref="MaxClickLines"/> lines, and the stop-pulling line after them when the server sent
    /// one, so it is never the line cut.
    /// </summary>
    public static List<PromptLine> Prompts(ContextHintsMessage hints, KeyBindings bindings, HintMode mode = HintMode.Classic) => mode switch
    {
        HintMode.Off => new List<PromptLine>(),
        HintMode.Classic => ClassicPrompts(hints, bindings),
        _ => AllPrompts(hints, bindings, mode == HintMode.Basic),
    };

    private static List<PromptLine> ClassicPrompts(ContextHintsMessage hints, KeyBindings bindings)
    {
        var found = new PromptLine?[Order.Length];
        void Found(PlayAction action, string label)
        {
            int rank = Array.IndexOf(Order, action);
            if (found[rank] == null && !string.IsNullOrEmpty(label) && ChipOf(bindings, action) is string key)
                found[rank] = new PromptLine(key, label);
        }
        if (hints != null)
        {
            foreach (ContextHint hint in hints.Hints)
            {
                if (ActionOf(hint) is PlayAction action)
                    Found(action, hint.Label);
            }
            Found(PlayAction.WorldInteract, hints.EmptyHand);
            if (hints.MoveHere)
                Found(PlayAction.MovePulled, I18n.T("Move here"));
        }
        var lines = new List<PromptLine>(MaxPromptLines);
        for (int rank = 0; rank < Order.Length; rank++)
        {
            if (found[rank] is PromptLine line && (Order[rank] == PlayAction.StopPulling || lines.Count < MaxClickLines))
                lines.Add(line);
        }
        return lines;
    }

    // DV694's labels for a click tg's screentip names nothing for (HintExtras.Clicks), each with its chord: a world thing's come as entries that are
    // no click, the wheel running them by label; an inventory item's as their click
    private static readonly (string Label, ClickButton Button, ClickModifiers Modifiers)[] ClickNames =
    {
        ("Left click", ClickButton.Left, ClickModifiers.None), ("Right click", ClickButton.Right, ClickModifiers.None),
        ("Ctrl-click", ClickButton.Left, ClickModifiers.Ctrl), ("Alt-click", ClickButton.Left, ClickModifiers.Alt),
        ("Alt+right click", ClickButton.Right, ClickModifiers.Alt), ("Ctrl+Shift-click", ClickButton.Left, ClickModifiers.Ctrl | ClickModifiers.Shift),
    };

    /// <summary>
    /// DV760: <paramref name="hints"/>, just arrived, turned in place into the answer upstream's server sends, for Classic and Off: without the "Pick up"
    /// line (no tg screentip writes that label). The surgery step (DV762) and the strip's in-hand use (DV761) are the server's and stay.
    /// </summary>
    public static void ToUpstream(ContextHintsMessage hints)
    {
        string pickUp = I18n.T("Pick up");
        hints?.Hints.RemoveAll(h => h.Action == ContextHintAction.Click && h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.None && h.Label == pickUp);
    }

    /// <summary>
    /// DV760: <paramref name="hints"/>, just arrived, readied for <paramref name="mode"/> in place, for the prompt, the wheel and the tooltip alike:
    /// upstream's answer in Classic and Off (<see cref="ToUpstream"/>); in Basic and All without an entry labelled by its click whose click a named
    /// line already has (the floor's "Left click" beside "Pick up"), the mirror of it.
    /// </summary>
    public static void Arrived(ContextHintsMessage hints, HintMode mode)
    {
        if (hints == null)
            return;
        if (mode is not (HintMode.Basic or HintMode.All))
        {
            ToUpstream(hints);
            return;
        }
        hints.Hints.RemoveAll(h => Unnamed(h) is ContextHint chord && hints.Hints.Exists(named => named.Action == ContextHintAction.Click
            && named.Button == chord.Button && named.Modifiers == chord.Modifiers && Unnamed(named) == null));
    }

    /// <summary>
    /// DV763: the theme of the box at the pointer over a HUD entry. Classic draws the screentip in tg's default theme, as upstream does, until the
    /// server's tooltip replaces it. Basic and All draw one box in the server tooltip's theme: the arrived one's, else the last one's, else
    /// <paramref name="hudStyle"/> (<see cref="HudStyleTheme"/>), else the default.
    /// </summary>
    public static string TipTheme(HintMode mode, string server, string last, string hudStyle)
        => mode == HintMode.Classic ? TooltipThemes.Default.Name : server ?? last ?? hudStyle ?? TooltipThemes.Default.Name;

    /// <summary>
    /// DV763: the theme the server gives its tooltips (tg's openToolTip, tooltip.dm:115: the player's ui_style lowercased), read from the HUD's
    /// own sheets (<c>icons/hud/screen_trasenknox.dmi</c> is "trasen-knox"); null where no sheet is one of tg's HUD styles.
    /// </summary>
    public static string HudStyleTheme(IEnumerable<string> sheets)
    {
        const string Prefix = "icons/hud/screen_", Suffix = ".dmi";
        foreach (string sheet in sheets)
        {
            if (sheet == null || !sheet.StartsWith(Prefix, StringComparison.Ordinal) || !sheet.EndsWith(Suffix, StringComparison.Ordinal))
                continue;
            string style = sheet[Prefix.Length..^Suffix.Length];
            if (TooltipThemes.HudStyles.FirstOrDefault(theme => theme.Replace("-", "") == style) is string found)
                return found;
        }
        return null;
    }

    /// <summary>An entry DV694 labels only by its click ("Left click", "Alt-click") as that click labelled "Use"; null for any other.</summary>
    public static ContextHint? AsUse(ContextHint hint) => Unnamed(hint);

    // DV760: an entry DV694 labels by its click, as that click with the label "Use"; null for any other
    private static ContextHint? Unnamed(ContextHint hint)
    {
        if (hint.Action is not (ContextHintAction.Click or ContextHintAction.Extra) || string.IsNullOrEmpty(hint.Label))
            return null;
        foreach ((string label, ClickButton button, ClickModifiers modifiers) in ClickNames)
        {
            if (hint.Label == I18n.T(label))
                return new ContextHint(button, modifiers, I18n.T("Use"));
        }
        return null;
    }

    // DV760: where a line of AllPrompts that has no action of its own comes from, in the order All lists them
    private enum Source { Chord, Drag, Radial }

    // DEVIATION(DV760): Basic's and All's lines, from every entry of the server's message. A click whose chord is an action's goes on that action's
    // key, as in Classic; an Alt chord with no action of its own on Alt and the mouse button (the client sends Alt with any click, GameScene.HeldModifiers);
    // every other entry (the drags, the radial's own actions, a second entry for a chord, a chord the client sends only from the radial) on the radial's
    // key, the wheel being where it is picked. Then the interact key's and the move-pulled key's lines, and Examine on a thing or turf in reach (tg's
    // examinate takes anything in view, which the hovered thing is). Basic keeps the primary click, the interact key and the first of: stop pulling,
    // move here, the right click, a drag, another radial action, the Alt click, the pull.
    private static List<PromptLine> AllPrompts(ContextHintsMessage hints, KeyBindings bindings, bool basic)
    {
        var lines = new List<PromptLine>();
        if (hints == null)
            return lines;
        var keyed = new PromptLine?[Order.Length];
        var others = new List<(Source Source, PromptLine Line)>();
        string radial = MouseButtonOf(bindings, PlayAction.SecondaryClick) is string hold ? I18n.T("Hold []", hold) : null;
        PromptLine? Keyed(PlayAction action) => keyed[Array.IndexOf(Order, action)];
        bool Fill(PlayAction action, string label)
        {
            int rank = Array.IndexOf(Order, action);
            if (keyed[rank] != null || string.IsNullOrEmpty(label) || ChipOf(bindings, action) is not string key)
                return false;
            keyed[rank] = new PromptLine(key, label);
            return true;
        }
        foreach (ContextHint sent in hints.Hints)
        {
            ContextHint hint = sent;
            if (Unnamed(sent) is ContextHint plain)
            {
                // DEVIATION(DV760): a click labelled by its own name: none in Basic, "Use" on its own key in All, none where it has no key
                if (basic)
                    continue;
                hint = plain;
                if (ActionOf(hint) is PlayAction own)
                {
                    Fill(own, hint.Label);
                    continue;
                }
                if (!hint.Modifiers.HasFlag(ClickModifiers.Alt))
                    continue;
            }
            if (string.IsNullOrEmpty(hint.Label) || ActionOf(hint) is PlayAction action && Fill(action, hint.Label))
                continue;
            bool alt = hint.Action == ContextHintAction.Click && hint.Modifiers is ClickModifiers.Alt or (ClickModifiers.Alt | ClickModifiers.Shift);
            string button = alt ? MouseButtonOf(bindings, hint.Button == ClickButton.Right ? PlayAction.SecondaryClick : PlayAction.PrimaryClick) : null;
            if (button != null && ActionOf(hint) == null)
                others.Add((Source.Chord, new PromptLine((hint.Modifiers.HasFlag(ClickModifiers.Shift) ? "Alt+Shift+" : "Alt+") + button, hint.Label)));
            else if (radial != null)
                others.Add((hint.Action is ContextHintAction.DropSelf or ContextHintAction.DropOntoSelf ? Source.Drag : Source.Radial, new PromptLine(radial, hint.Label)));
        }
        Fill(PlayAction.WorldInteract, hints.EmptyHand);
        if (hints.MoveHere)
            Fill(PlayAction.MovePulled, I18n.T("Move here"));
        if (!basic && hints.Name is not { Length: 0 } && hints.TargetKind is TargetKind.Entity or TargetKind.Turf)
            Fill(PlayAction.Examine, I18n.T("Examine"));
        int stopRank = Array.IndexOf(Order, PlayAction.StopPulling);
        var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (PromptLine? line in keyed)
        {
            if (line is PromptLine l)
                shown.Add(l.Text);
        }
        // a chord's line is its own key's, so it repeats a text only on another key
        List<PromptLine> extra = others.OrderBy(o => o.Source).Where(o => shown.Add(o.Source == Source.Chord ? o.Line.Key + " " + o.Line.Text : o.Line.Text))
            .Select(o => o.Line).ToList();
        if (basic)
        {
            foreach (PromptLine? line in new[] { Keyed(PlayAction.PrimaryClick), Keyed(PlayAction.WorldInteract) })
            {
                if (line is PromptLine l)
                    lines.Add(l);
            }
            PromptLine? FirstOf(Source source) => others.Where(o => o.Source == source && extra.Contains(o.Line)).Select(o => (PromptLine?)o.Line).FirstOrDefault();
            if ((keyed[stopRank] ?? Keyed(PlayAction.MovePulled) ?? Keyed(PlayAction.SecondaryClick) ?? FirstOf(Source.Drag) ?? FirstOf(Source.Radial)
                ?? Keyed(PlayAction.AltInteract) ?? Keyed(PlayAction.Pull)) is PromptLine one)
                lines.Add(one);
            return lines;
        }
        for (int rank = 0; rank < Order.Length; rank++)
        {
            if (rank != stopRank && keyed[rank] is PromptLine line)
                lines.Add(line);
        }
        lines.AddRange(extra);
        int room = MaxAllLines - (keyed[stopRank] == null ? 0 : 1);
        if (lines.Count > room)
            lines.RemoveRange(room, lines.Count - room);
        if (keyed[stopRank] is PromptLine stop)
            lines.Add(stop);
        return lines;
    }

    /// <summary>
    /// DV760: <paramref name="lines"/> as the options draw them: with no keys (<paramref name="keys"/> off) each line keeps only its text.
    /// </summary>
    public static List<PromptLine> WithKeys(List<PromptLine> lines, bool keys) => keys ? lines : lines.ConvertAll(l => l with { Key = null });

    /// <summary>
    /// DV763: the HTML of the tooltip at the pointer over a HUD entry: the server's tooltip (tg's title, description and force) when it has come,
    /// else <paramref name="name"/> as a paragraph, then one paragraph per hint line ("[key] text"); null with neither.
    /// </summary>
    public static string TooltipText(string server, string name, IEnumerable<PromptLine> lines)
    {
        string head = server ?? (string.IsNullOrEmpty(name) ? null : "<p>" + System.Net.WebUtility.HtmlEncode(name) + "</p>");
        return head == null ? null : head + string.Concat(lines.Select(l =>
            "<p>" + (l.Key == null ? "" : "[" + System.Net.WebUtility.HtmlEncode(l.Key) + "] ") + System.Net.WebUtility.HtmlEncode(l.Text) + "</p>"));
    }

    /// <summary>The server's newest hints when they answer a hover of <paramref name="target"/> (its id, or its cell for a turf or ceiling), else null.</summary>
    public static ContextHintsMessage AnswerFor(ContextHintsMessage newest, in ClickTarget target)
    {
        if (newest == null || !target.IsSet || newest.TargetKind != target.Kind)
            return null;
        return target.Kind is TargetKind.Ceiling or TargetKind.Turf
            ? newest.TurfX == target.X && newest.TurfY == target.Y && newest.TurfZ == target.Z ? newest : null
            : newest.Target == target.Id ? newest : null;
    }

    /// <summary>
    /// DV691: the name the prompt shows beside the crosshair, null for none. <paramref name="answer"/> is the server's answer for the target
    /// (<see cref="AnswerFor"/>), <paramref name="ownName"/> the client's name for it. Until the answer comes, a real server's player sees nothing
    /// (the thing may be out of reach); the fake server, which answers few hovers, shows the client's name. A zero-length name is the server's
    /// "out of reach": bare. A null name is tg's "no screentip" (every floor): the client's name.
    /// </summary>
    public static string PromptName(ContextHintsMessage answer, bool realServer, string ownName)
        => answer == null ? (realServer ? null : ownName) : answer.Name is { Length: 0 } ? "" : ownName;

    /// <summary>
    /// The thing's name the server gave, null for none: tg's "no screentip" (null) and DV691's "out of reach" (zero-length) give none, so the
    /// radial's title and the dev tools fall back to the client's own name; only the prompt goes bare (<see cref="PromptName"/>).
    /// </summary>
    public static string ServerName(ContextHintsMessage answer) => string.IsNullOrEmpty(answer?.Name) ? null : answer.Name;

    /// <summary>The turf name shown with the crosshair, qualified by the type on the replicated map.</summary>
    public static string TurfName(string path, string name)
    {
        path ??= string.Empty;
        name ??= path.StartsWith("/turf/closed", StringComparison.Ordinal) ? "wall"
            : path.StartsWith("/turf/open/space", StringComparison.Ordinal) ? "space" : "floor";
        int slash = path.StartsWith("/turf/", StringComparison.Ordinal) ? path.IndexOf('/', 6) : -1;
        return slash < 0 ? name : $"{name} ({path.Substring(slash + 1).Replace('_', ' ')})";
    }

    /// <summary>The prompt block's height in reference pixels: the name line and <paramref name="lines"/> prompt lines.</summary>
    public static float PromptHeight(int lines) => UiTokens.PromptNameLine + Math.Clamp(lines, 0, MaxAllLines) * UiTokens.PromptLine;

    /// <summary>
    /// How far right of the screen's middle the drawn crosshair reaches, screen pixels (Hud/OptionsPanel.cs, Crosshair, draws from the same
    /// numbers): the target crosshair's arms at the options' size <paramref name="scale"/>, or with a gun (DV96) the sight's lines out from
    /// the gap of the gun's cone <paramref name="coneDegrees"/> with a shot's whole bloom (<see cref="GunSightGap.Pixels"/>), so the prompts
    /// do not move with each shot; the lines' shadow included.
    /// </summary>
    public static float SightReach(bool gun, float coneDegrees, float fovDegrees, float heightPixels, float scale) => gun
        ? GunSightGap.Pixels(coneDegrees, fovDegrees, heightPixels, 0) + (GunSightGap.LinePixels + GunSightGap.ShadowPixels) * scale
        : (GunSightGap.ArmEndPixels + GunSightGap.ShadowPixels) * scale;

    /// <summary>
    /// Where the prompt block goes, in screen pixels: to the lower right of its anchor (the crosshair at the screen's middle, or the free
    /// pointer in cursor mode; the wireframes' Mockup 1), past what is drawn there (<paramref name="reach"/>, screen pixels right of the
    /// anchor: <see cref="SightReach"/> or <see cref="PointerReach"/>), as wide as its widest line (<paramref name="width"/>) up to
    /// <see cref="UiTokens.PromptMaxWidth"/>. It stays on the screen: where the right side has no room it goes to the anchor's left, mirrored,
    /// else it is narrowed; it is moved up or down to fit the screen's height. At the screen's middle its bottom stays above the balloon
    /// alert's row (<see cref="BalloonRow"/>) at every HUD scale.
    /// <paramref name="rightEdge"/> (the vitals' left edge less its gap, in the captured view; ui-overhaul.md section 6): the block never
    /// reaches past it; one wider is narrowed to end there, not moved (the caller cuts its text, <see cref="Ellipsize"/>), unless less than
    /// <see cref="UiTokens.PromptMinWidth"/> is left there (a very large HUD scale on a small screen), when it is placed as without the panel.
    /// </summary>
    public static HudRect PromptBlock(HudMetrics metrics, int lines, float width, float anchorX, float anchorY, float reach, float rightEdge = float.PositiveInfinity)
    {
        float u = UiTokens.TipUnit(metrics);
        float margin = UiTokens.ScreenMargin * u;
        float height = PromptHeight(lines) * u;
        float gap = Math.Max(0f, reach) + UiTokens.PromptOffsetX * u;
        float w = Math.Clamp(width, 0f, Math.Min(UiTokens.PromptMaxWidth * u, Math.Max(0f, metrics.Width - 2 * margin)));
        float left = anchorX + gap;
        float rightRoom = Math.Min(metrics.Width - margin, rightEdge) - left, leftRoom = anchorX - gap - margin;
        if (w > rightRoom && !float.IsPositiveInfinity(rightEdge) && rightRoom >= UiTokens.PromptMinWidth * u)
        {
            w = rightRoom;
        }
        else if (w > rightRoom)
        {
            if (w <= leftRoom)
                left = anchorX - gap - w;
            else if (leftRoom > rightRoom + 1f) // the right side unless the left has clearly more room (at the screen's middle they are even)
                (left, w) = (margin, Math.Max(0f, leftRoom));
            else
                w = Math.Max(0f, rightRoom);
        }
        left = Math.Clamp(left, 0f, Math.Max(0f, metrics.Width - margin - w)); // only a screen narrower than the sight moves it over the anchor
        // a block of more than four lines is raised so its bottom stays where a four-line block's is (above the balloon row under the crosshair)
        float top = Math.Min(anchorY + UiTokens.PromptOffsetY * u, anchorY + (UiTokens.PromptOffsetY + PromptHeight(LinesBelowAnchor)) * u - height);
        top = Math.Max(margin, Math.Min(top, metrics.Height - margin - height));
        return new HudRect(left, top, w, height);
    }

    // The most lines a block holds below its usual top; a taller one grows upwards.
    private const int LinesBelowAnchor = 4;

    /// <summary>The mark a cut text ends with.</summary>
    public const string Ellipsis = "…";

    /// <summary>
    /// <paramref name="text"/> as it fits in <paramref name="width"/> pixels by <paramref name="measure"/>: whole, or its longest start that fits
    /// with <see cref="Ellipsis"/> after it (just the mark, or nothing, when even that does not fit).
    /// </summary>
    public static string Ellipsize(string text, float width, Func<string, float> measure)
    {
        if (string.IsNullOrEmpty(text) || measure(text) <= width)
            return text ?? string.Empty;
        int low = 0, high = text.Length - 1; // the longest start (low characters) that fits with the mark
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (measure(text.Substring(0, mid).TrimEnd() + Ellipsis) <= width)
                low = mid;
            else
                high = mid - 1;
        }
        if (low == 0)
            return measure(Ellipsis) <= width ? Ellipsis : string.Empty;
        return text.Substring(0, low).TrimEnd() + Ellipsis;
    }

    /// <summary>The row the balloon alert under the crosshair takes, in screen pixels (ChatLines draws it from the same tokens).</summary>
    public static HudRect BalloonRow(HudMetrics metrics)
    {
        float u = UiTokens.Unit(metrics);
        float width = Math.Min(UiTokens.BalloonWidth * u, metrics.Width - 32f);
        float baseline = metrics.Height / 2f + UiTokens.BalloonBaseline * u;
        // the fallback font's ascent is about 1.07 of its size and its descent about 0.29: the row takes a little more of each
        float size = UiTokens.BalloonFont * u;
        return new HudRect((metrics.Width - width) / 2f, baseline - size * 1.1f, width, size * 1.45f);
    }
}
