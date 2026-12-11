using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;

namespace Anomaly.Server;

// Protocol version 111: the mouse pointer icon. After the tick, tg's client.mouse_pointer_icon (set by mob/update_mouse_pointer, a full-auto
// gun, a ranged ability, a press or release icon of drag_drop.dm:128/:141) goes to its client when it changed; the first-person client has no
// pointer, so its crosshair shows that icon while one is set.
public sealed partial class ServerHost
{
    private void SendPointerIcon(Session s)
    {
        PointerIconMessage now = new(PointerIconPath(s.Client?.mouse_pointer_icon));
        if (now == s.PointerIcon)
            return;
        s.PointerIcon = now;
        Send(s, Channel.State, Codec.Encode(now));
    }

    /// <summary>The resource path of a <c>mouse_pointer_icon</c> value (a resource, an icon made of one, or a path), empty for none or one too long to send.</summary>
    internal static string PointerIconPath(object value)
    {
        string path = value switch
        {
            DmResource resource => resource.Path,
            Anomaly.Core.DmShim.icon made => (made.dm_file as DmResource)?.Path,
            string text => text,
            _ => null,
        };
        if (string.IsNullOrEmpty(path) || System.Text.Encoding.UTF8.GetByteCount(path) > Limits.MaxPointerIconPathBytes)
            return string.Empty;
        return path;
    }
}
