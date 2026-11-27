using Anomaly.Protocol;

namespace Anomaly.Server;

// Protocol version 101 (MessagesV101.cs): a window action whose params are too long for an Action (a song pasted into an instrument, a
// paper's text) comes as its params' JSON in UiActPart messages, in order from offset 0. The whole action takes the Action's path: its
// checks, its rate limit and the queue, so the world sees an ordinary UiAct.
public sealed partial class ServerHost
{
    private void ReceiveUiActPart(Session s, ReadOnlySpan<byte> message)
    {
        if (s.State != SessionState.Joined) { Strike(s, "a command before Welcome"); return; }
        if (!Codec.TryDecode(message, out UiActPart part, out ProtocolError error)) { Strike(s, "a malformed UiActPart (" + error + ")"); return; }
        if (part.Offset == 0)
        {
            s.UiActBody = new System.IO.MemoryStream();
            s.UiActFirst = part;
        }
        UiActPart first = s.UiActFirst;
        if (s.UiActBody == null || part.Window != first.Window || part.Action != first.Action || part.Total != first.Total || part.Offset != s.UiActBody.Length)
        {
            Strike(s, "a UiActPart out of order");
            return;
        }
        s.UiActBody.Write(part.Bytes);
        if (s.UiActBody.Length < first.Total)
            return;
        byte[] json = s.UiActBody.ToArray();
        s.UiActBody = null;
        s.UiActFirst = null;
        UiValue parameters = Codec.DecodeUiActParams(json);
        if (parameters == null) { Strike(s, "a UiActPart whose params are not an object within the caps"); return; }
        AcceptAction(s, new ActionMessage(s.Jitter.LastTakenSeq, ActionKind.UiAct, 0, ClickButton.None, ClickModifiers.None, null)
        {
            UiWindow = first.Window,
            UiAction = first.Action,
            UiParams = parameters,
        });
    }
}
