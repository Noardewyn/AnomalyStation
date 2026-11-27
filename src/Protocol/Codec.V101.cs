using System.Text;

namespace Anomaly.Protocol;

// Version 101 (MessagesV101.cs, docs/ai/specs/protocol.md section 102):
//
//   UiActPart (client to server, State): [u8 id = 34] [varuint window 1..MaxUiWindows] [string action 1..48 bytes]
//     [varuint total 1..MaxUiActLongBytes] [varuint offset < total] [varuint length 1..4096, offset + length <= total] [bytes]:
//     a part of the action's params as UTF-8 JSON (an object), sent in order from offset 0.
//
// Every rule of the earlier codecs holds: TryDecode never throws, and a message that decodes encodes back to the same bytes.

public static partial class Codec
{
    /// <summary>The <see cref="UiActPart"/> messages of a window action whose params are <paramref name="parameters"/>, in the order they are sent.</summary>
    public static List<byte[]> EncodeUiActParts(int window, string action, UiValue parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.Kind != UiValueKind.Object)
            throw Bad("a long UI act whose params are not an object");
        byte[] json = Encoding.UTF8.GetBytes(parameters.ToJson());
        if (json.Length > Limits.MaxUiActLongBytes)
            throw new ProtocolException(ProtocolError.TooLong, "a UI act's params of " + json.Length + " bytes, over " + Limits.MaxUiActLongBytes);
        var parts = new List<byte[]>();
        for (int offset = 0; offset < json.Length; offset += Limits.MaxUiActPartBytes)
            parts.Add(Encode(new UiActPart(window, action, json.Length, offset, json.AsSpan(offset, Math.Min(Limits.MaxUiActPartBytes, json.Length - offset)).ToArray())));
        return parts;
    }

    /// <summary>Encodes a <see cref="UiActPart"/> for the State channel.</summary>
    public static byte[] Encode(UiActPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (!ValidUiActPart(part.Window, part.Action, part.Total, part.Offset, part.Bytes?.Length ?? 0))
            throw Bad("a UI act part out of range");
        Span<byte> buffer = stackalloc byte[Limits.MaxUiActPartMessageBytes];
        var w = new WireWriter(buffer);
        w.WriteMessageId(MessageId.UiActPart);
        w.WriteVarUInt((ulong)part.Window);
        w.WriteString(part.Action, Limits.MaxUiActionBytes);
        w.WriteVarUInt((ulong)part.Total);
        w.WriteVarUInt((ulong)part.Offset);
        w.WriteVarUInt((ulong)part.Bytes.Length);
        w.WriteBytes(part.Bytes);
        return buffer.Slice(0, Finish(ref w, Limits.MaxUiActPartMessageBytes)).ToArray();
    }

    private static bool ValidUiActPart(long window, string action, long total, long offset, long length)
        => window >= 1 && window <= Limits.MaxUiWindows && !string.IsNullOrEmpty(action) && Encoding.UTF8.GetByteCount(action) <= Limits.MaxUiActionBytes
        && total >= 1 && total <= Limits.MaxUiActLongBytes && offset >= 0 && offset < total && length >= 1 && length <= Limits.MaxUiActPartBytes && offset + length <= total;

    /// <summary>Decodes a <see cref="UiActPart"/>: a window, an action, a total within the cap, the part inside it, at most 4096 bytes.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> message, out UiActPart value, out ProtocolError error)
    {
        value = null;
        if (!Begin(message, MessageId.UiActPart, Limits.MaxUiActPartMessageBytes, out error))
            return false;
        try
        {
            var r = new WireReader(message);
            r.ReadMessageId();
            ulong window = r.ReadVarUInt();
            string action = r.ReadString(Limits.MaxUiActionBytes);
            ulong total = r.ReadVarUInt(), offset = r.ReadVarUInt(), length = r.ReadVarUInt();
            if (window > int.MaxValue || total > int.MaxValue || offset > int.MaxValue || length > int.MaxValue
                || !ValidUiActPart((long)window, action, (long)total, (long)offset, (long)length))
                throw Bad("a UI act part out of range");
            byte[] bytes = r.ReadBytes((int)length).ToArray();
            r.ExpectEnd();
            value = new UiActPart((int)window, action, (int)total, (int)offset, bytes);
            return true;
        }
        catch (ProtocolException e)
        {
            value = null;
            error = e.Error;
            return false;
        }
    }

    /// <summary>
    /// The params of a long window action from its whole JSON (<see cref="UiActPart"/>): an object of at most <see cref="Limits.MaxUiValues"/>
    /// values and <see cref="Limits.MaxUiDepth"/> levels, else null.
    /// </summary>
    public static UiValue DecodeUiActParams(byte[] json)
    {
        UiValue value;
        try
        {
            value = UiValue.FromJson(Encoding.UTF8.GetString(json));
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or ArgumentException or InvalidOperationException or FormatException)
        {
            return null;
        }
        int count = 0;
        return value.Kind == UiValueKind.Object && Fits(value, 0, ref count) ? value : null;

        static bool Fits(UiValue v, int depth, ref int count)
        {
            if (++count > Limits.MaxUiValues || depth > Limits.MaxUiDepth)
                return false;
            if (v.Kind == UiValueKind.Object)
            {
                foreach (KeyValuePair<string, UiValue> field in v.Fields)
                    if (!Fits(field.Value, depth + 1, ref count))
                        return false;
            }
            else if (v.Kind == UiValueKind.Array)
            {
                foreach (UiValue item in v.Items)
                    if (!Fits(item, depth + 1, ref count))
                        return false;
            }
            return true;
        }
    }
}
