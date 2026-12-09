using System.Text;

namespace Anomaly.Core.DmShim;

/// <summary>
/// The value of BYOND's <c>input(...) as file</c> for a file a client picked: the name the client gave it and its bytes. Both are the client's
/// word: a translated proc checks them before it keeps them (<see cref="Dm.fcopy"/> of one writes the bytes, <see cref="Dm.file2text"/> reads
/// them as text). Converting it to text gives its name, as <c>"[file]"</c> does for the file BYOND caches.
/// </summary>
public sealed class DmUploadedFile
{
    /// <summary>A file named <paramref name="name"/> (the base name the client's dialog gave it) holding <paramref name="bytes"/>.</summary>
    public DmUploadedFile(string name, byte[] bytes)
    {
        Name = name ?? "";
        Bytes = bytes ?? Array.Empty<byte>();
    }

    /// <summary>The file's name as the client gave it.</summary>
    public string Name { get; }

    /// <summary>The file's bytes.</summary>
    public byte[] Bytes { get; }

    /// <summary>The bytes as UTF-8 text (an invalid sequence becomes U+FFFD).</summary>
    public string Text => Encoding.UTF8.GetString(Bytes);

    /// <inheritdoc/>
    public override string ToString() => Name;
}
