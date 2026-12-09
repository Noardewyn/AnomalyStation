using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// A host seam, not tg code: BYOND's input(user, ...) as file|null opens the player's file dialog and hands the proc the file they pick. DEVIATION(DV1072):
// the port's client opens its own file dialog (FilePrompt), reads the file and sends it in parts (FilePart); the server checks the size against the prompt's cap
// before it keeps a byte and hands the world the file (DmUploadedFile: the client's name and bytes, neither trusted). One prompt a client at a time; no
// answer within FilePromptSeam.TimeoutDeciseconds is none. A world with no host (the Core tests) is a client with no file dialog: nobody answers.

/// <summary>The file prompt a client has open: what the host sends it, and the file that answers.</summary>
public sealed class FilePromptRequest
{
    internal FilePromptRequest(uint id, string title, string filter, int maxBytes)
    {
        Id = id;
        Title = title;
        Filter = filter;
        MaxBytes = maxBytes;
    }

    /// <summary>The prompt's number (the answer's parts carry it).</summary>
    public uint Id { get; }

    /// <summary>The dialog's title.</summary>
    public string Title { get; }

    /// <summary>The extensions the dialog offers (<c>.ogg</c>, <c>.txt,.lua</c>), or empty for any file.</summary>
    public string Filter { get; }

    /// <summary>The most bytes the answer may have.</summary>
    public int MaxBytes { get; }

    /// <summary>Whether the host has sent the prompt to the client.</summary>
    public bool Sent { get; set; }

    /// <summary>Whether the client has answered (a refusal to pick a file is an answer with no file).</summary>
    public bool Answered { get; internal set; }

    /// <summary>The file the client picked, null for none.</summary>
    public DmUploadedFile File { get; internal set; }
}

public partial class client
{
    /// <summary>The file prompt this client has open, or null. Presentation output, like <see cref="dm_tgui_output"/>: not world state.</summary>
    [NotHashed]
    public FilePromptRequest dm_file_prompt;

    /// <summary>The number of the prompt the client's last one expired or was refused: its late answer is dropped without a strike (an honest client may send it).</summary>
    [NotHashed]
    public uint dm_file_prompt_closed;
}

/// <summary>The file prompt: <see cref="Ask"/> is the proc a translated verb waits on, <see cref="Answer"/> is the host's way in.</summary>
public static class FilePromptSeam
{
    /// <summary>How long a prompt waits for its file, in deciseconds (5 minutes).</summary>
    public const float TimeoutDeciseconds = 5 * 60 * 10;

    /// <summary>The most bytes any prompt takes (the protocol's <c>Limits.MaxPickedFileBytes</c>).</summary>
    public const int MaxBytes = 8 * 1024 * 1024;

    /// <summary>The most bytes of a picked file's name.</summary>
    public const int MaxNameBytes = 128;

    private sealed class Counter
    {
        internal uint Last;
    }

    /// <summary>
    /// BYOND's <c>input(user, message, title) as file|null</c>: asks the client for a file with the given extensions and waits for it. Null when the
    /// client picks none, when it has no dialog open to answer, when it leaves or when the time is up; a client that already has a prompt open gets none.
    /// </summary>
    public static async DmTask<DmUploadedFile> Ask(object user, string message, string title, string filter, int maxBytes = MaxBytes)
    {
        client target = user switch { client c => c, mob m => m.client, _ => null };
        if (target == null || QDELETED(target))
            return null;
        if (target.dm_file_prompt != null)
        {
            to_chat(target, span_warning("You already have a file prompt open."), confidential: TRUE);
            return null;
        }

        string text = (string.IsNullOrEmpty(title) ? message : title) ?? "Select a file";
        text = TruncateBytes(text, 128);
        Counter counter = World.Current.GetExtension(static _ => new Counter());
        var request = new FilePromptRequest(++counter.Last, text, ValidFilter(filter) ? filter ?? "" : "", Math.Clamp(maxBytes, 1, MaxBytes));
        target.dm_file_prompt = request;
        float deadline = Dm.num(world.time) + TimeoutDeciseconds;
        while (!request.Answered && !QDELETED(target) && Dm.num(world.time) < deadline)
            await sleep(5);
        if (ReferenceEquals(target.dm_file_prompt, request))
        {
            target.dm_file_prompt = null;
            if (!request.Answered)
                target.dm_file_prompt_closed = request.Id;
        }

        return request.Answered ? request.File : null;
    }

    // Cuts text to a UTF-8 byte cap at a character boundary (the codec refuses a longer title, and a surrogate pair must not be split).
    private static string TruncateBytes(string text, int maxBytes)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(text) <= maxBytes)
            return text;
        int len = Math.Min(text.Length, maxBytes);
        while (len > 0 && System.Text.Encoding.UTF8.GetByteCount(text.AsSpan(0, len)) > maxBytes)
            len--;
        if (len > 0 && char.IsHighSurrogate(text[len - 1]))
            len--;
        return text[..len];
    }

    private static bool IsDeviceName(string stem)
        => stem.ToUpperInvariant() is "CON" or "PRN" or "AUX" or "NUL"
            || (stem.Length == 4 && stem[3] is >= '0' and <= '9' && stem[..3].ToUpperInvariant() is "COM" or "LPT");

    /// <summary>Whether a prompt's filter is empty (any file) or a comma list of <c>.extension</c>s of letters and digits.</summary>
    public static bool ValidFilter(string filter)
    {
        if (string.IsNullOrEmpty(filter))
            return true;
        foreach (string extension in filter.Split(','))
        {
            if (extension.Length < 2 || extension.Length > 9 || extension[0] != '.')
                return false;
            for (int i = 1; i < extension.Length; i++)
            {
                if (!char.IsAsciiLetterOrDigit(extension[i]))
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The host's answer for <paramref name="id"/>: a file (its name and bytes, null for a refusal to pick one). Returns null when the prompt took it
    /// and the reason it did not otherwise: no prompt open, another prompt's number or one answered already (the open prompt stays), a file over the
    /// prompt's cap or a file whose name is not a plain name (the prompt ends with no file).
    /// </summary>
    public static string Answer(client target, uint id, string name, byte[] bytes)
    {
        FilePromptRequest request = target?.dm_file_prompt;
        if (request == null || request.Id != id || request.Answered)
            return "it answers no file prompt of this client";
        // a file that cannot be taken ends the prompt as a client that picked none would: the proc waiting for it goes on
        if (bytes != null && bytes.Length > request.MaxBytes)
        {
            request.Answered = true;
            return "the file is over the prompt's " + request.MaxBytes + " bytes";
        }
        if (bytes is { Length: > 0 } && !PlainName(name))
        {
            request.Answered = true;
            return "the file's name is not a name";
        }
        request.File = bytes is { Length: > 0 } ? new DmUploadedFile(name, bytes) : null;
        request.Answered = true;
        return null;
    }


    /// <summary>
    /// Whether a name is a plain file name: 1 to <see cref="MaxNameBytes"/> bytes, no path separator, no control character, not a dot name, not ending
    /// in a dot or a space and not a device name of Windows (<c>CON.ogg</c>, <c>NUL</c>, <c>COM1.txt</c>), on every system, so a folder moves between them.
    /// </summary>
    public static bool PlainName(string name)
    {
        if (string.IsNullOrEmpty(name) || name == "." || name == ".." || System.Text.Encoding.UTF8.GetByteCount(name) > MaxNameBytes)
            return false;
        if (name[^1] is '.' or ' ' || IsDeviceName(name.Split('.')[0].TrimEnd(' ')))
            return false;
        foreach (char c in name)
        {
            if (c < ' ' || c == 127 || c == (char)92 || c is '/' or ':' or '|' or '?' or '*' or '"' or '<' or '>')
                return false;
        }

        return true;
    }
}
