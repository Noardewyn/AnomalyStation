using System.Collections.Generic;
using Godot;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;

namespace Anomaly.Client;

// DEVIATION(DV1341), protocol version 111: tg's mouse pointer icon (client.mouse_pointer_icon: a full-auto gun's weapon pointer, a ranged ability's target, an
// admin tool's, a press or release icon of drag_drop.dm:128/:141). The first-person client has no pointer, so while the server names one the
// crosshair shows that icon in the middle of the screen, its hotspot on the aim (PointerIcons), animated as the dmi animates.
public partial class GameScene
{
    private string _pointerIcon = string.Empty, _pointerState;
    private double _pointerSince;
    private readonly Dictionary<(string Icon, string State, int Frame), Texture2D> _pointerTextures = new();

    /// <summary>Shows the server's pointer icon on the crosshair, or the crosshair's own drawing when there is none; <paramref name="over"/>: the aim is on a thing.</summary>
    private void UpdatePointerIcon(double now, bool over)
    {
        string icon = _feed?.PointerIcon ?? string.Empty;
        IIcon sheet = null;
        string state = icon.Length > 0 && _dragTextures is AppearanceTextures textures && textures.Library.TryGetIcon(icon, out sheet)
            ? PointerIcons.StateFor(name => sheet.TryGetState(name, out _), over, dragging: false)
            : null;
        if (state == null || !sheet.TryGetState(state, out IIconState shown) || shown.Width <= 0)
        {
            _pointerIcon = string.Empty;
            _pointerState = null;
            _crosshair.SetPointer(null, Vector2.Zero);
            return;
        }
        if (icon != _pointerIcon || state != _pointerState)
        {
            // a new pointer starts its animation from its first frame, as BYOND's pointer does when it is set
            _pointerIcon = icon;
            _pointerState = state;
            _pointerSince = now;
        }
        int frame = shown.IsAnimated ? shown.FrameAt(now - _pointerSince) : 0;
        if (!_pointerTextures.TryGetValue((icon, state, frame), out Texture2D texture))
            _pointerTextures[(icon, state, frame)] = texture = ImageTexture.CreateFromImage(AppearanceTextures.ToImage(shown.Get(0, frame)));
        (float x, float y) = PointerIcons.Hotspot((sheet as IconSheet)?.Find(state)?.Hotspot, shown.Width, shown.Height);
        _crosshair.SetPointer(texture, new Vector2(x, y));
    }
}
