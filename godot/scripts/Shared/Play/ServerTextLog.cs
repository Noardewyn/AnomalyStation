namespace Anomaly.Client.Shared;

/// <summary>
/// The client log's line for a server text (the chat and the console's plain text): one line per text, its line breaks and other control characters as spaces, and the whole
/// text, which is at most <c>Limits.MaxServerTextBytes</c> on the wire. A player's own message is limited where it is typed (the say box's
/// <c>Limits.MaxSayEntryChars</c>, tg's <c>MAX_MESSAGE_LEN</c> on the server), not here.
/// </summary>
public static class ServerTextLog
{
    public const string Prefix = "[anomaly] server: ";

    /// <summary>
    /// The text on one line, whole: every control character but the tab (a line feed, a carriage return, a vertical tab, a form feed, U+0085) and
    /// the Unicode line and paragraph separators (U+2028, U+2029) become a space, so no text can split its log line or fake another.
    /// </summary>
    public static string OneLine(string plain)
    {
        if (string.IsNullOrEmpty(plain))
            return string.Empty;
        var line = new System.Text.StringBuilder(plain.Length);
        foreach (char c in plain)
            line.Append(c != '\t' && (char.IsControl(c) || c is '\u2028' or '\u2029') ? ' ' : c);
        return line.ToString();
    }

    /// <summary>The log line for <paramref name="plain"/>.</summary>
    public static string LineOf(string plain) => Prefix + OneLine(plain);
}