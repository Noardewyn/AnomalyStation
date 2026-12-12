using Godot;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Client.Shared.Maptext;
using Anomaly.Protocol;

namespace Anomaly.Client;

// BYOND's maptext on the things this layer draws (the map renderer draws the static things', MapRenderer.Maptext.cs):
// - a moving thing's own maptext lies on its picture card and turns, tilts and sways with it (a ticket's number, ticketmachine.dm:256);
// - a private image's maptext (tg's client.images: a signboard's text for the player hovering it, _signboard.dm:173-200) stands over the
//   thing the image hangs on, or on its tile, turned to the camera as the thing's picture is.
public partial class EntityLayer
{
    private const float TextLift = 0.004f; // metres in front of the picture
    private const float ImageTextLift = TileSpace.TileSize / 2f; // a private image's text stands half a tile toward the eye: in front of its host's model or card

    private WorldMaptext _worldMaptext;
    private readonly MaptextCollector _textCollector = new();
    private ReplicaWorld _textReplica;
    private readonly Dictionary<long, (TableRef Look, List<WorldTextQuad> Quads)> _imageTexts = new();
    private readonly List<long> _imageTextsGone = new();

    /// <summary>The maptext quads drawn on moving things' cards and over private images' hosts (a test's count).</summary>
    public int MaptextCount
    {
        get
        {
            int count = 0;
            foreach (Entry e in _list)
                count += e.Texts?.Count ?? 0;
            foreach ((_, List<WorldTextQuad> quads) in _imageTexts.Values)
                count += quads.Count;
            return count;
        }
    }

    private bool TextsReady()
    {
        if (_replica == null || _tables == null || Textures == null)
            return false;
        if (!ReferenceEquals(_textReplica, _replica))
        {
            _textReplica = _replica;
            _textCollector.Clear();
        }
        if (_worldMaptext == null)
        {
            _worldMaptext = new WorldMaptext(Textures.Library);
            AddChild(_worldMaptext);
        }
        return true;
    }

    // The thing's own maptext on its card, remade when its look or its picture's rectangle changes; none when it is not to be drawn.
    private void SyncTexts(Entry e, ComposedRaster raster, bool show)
    {
        TableRef look = show ? e.Entity.State.Appearance : default;
        SpriteRect rect = e.Billboard.Rect;
        if (look == e.TextLook && (e.Texts == null || rect == e.TextRect))
            return;
        ReleaseTexts(e);
        e.TextLook = look;
        e.TextRect = rect;
        if (!show || raster == null || !TextsReady())
            return;
        // the raw tables: an animation track names the text's entry as the wire has it
        MaptextItem[] items = _textCollector.Collect(_tables, look, rootOffset: false);
        if (items.Length == 0)
            return;
        List<WorldTextQuad> quads = _worldMaptext.Make(items, billboard: false, card: true);
        if (quads.Count == 0)
            return;
        // the icon's bottom left in the card's plane: the picture's rectangle is the composed raster's, whose origin is the icon's corner
        float pixel = (float)rect.PixelSize;
        float left = (float)rect.Left + raster.OriginX * pixel, bottom = (float)rect.Bottom + raster.OriginY * pixel;
        foreach (WorldTextQuad q in quads)
        {
            WorldTextRegion r = q.Region;
            q.Quad.Size = new Vector2(r.Width * pixel, r.Height * pixel);
            q.Quad.CenterOffset = new Vector3(left + r.CenterX * pixel, bottom + r.CenterY * pixel, TextLift);
            e.Billboard.AddText(q.Node);
        }
        e.Texts = quads;
    }

    private void ReleaseTexts(Entry e)
    {
        if (e.Texts == null)
            return;
        e.Billboard?.ClearTexts();
        _worldMaptext?.Release(e.Texts);
        e.Texts = null;
    }

    // Once a frame: the private images with maptext, over what they hang on (its node, or its tile when the map renderer draws it).
    private void UpdateImageTexts()
    {
        _imageTextsGone.Clear();
        foreach (long id in _imageTexts.Keys)
            if (_replica == null || !_replica.Images.TryGetValue(id, out ImageEntry still) || still.Appearance != _imageTexts[id].Look)
                _imageTextsGone.Add(id);
        foreach (long id in _imageTextsGone)
        {
            _worldMaptext?.Release(_imageTexts[id].Quads);
            _imageTexts.Remove(id);
        }
        if (_replica == null || _replica.Images.Count == 0 || !TextsReady())
            return;
        float pixel = TileSpace.TileSize / 32f;
        foreach (ImageEntry image in _replica.Images.Values)
        {
            if (image.Override || image.Appearance.IsNone)
                continue;
            if (!_imageTexts.TryGetValue(image.Id, out var shown))
            {
                MaptextItem[] items = _textCollector.Collect(_tables, image.Appearance, rootOffset: false);
                // kept under the level's ceiling (a pixel below it): tg's box over a board starts a tile up, where a 2 m wall's ceiling is
                List<WorldTextQuad> quads = items.Length == 0 ? new List<WorldTextQuad>() : _worldMaptext.Make(items, billboard: true, ceiling: TileSpace.LevelHeight / pixel - 1f);
                foreach (WorldTextQuad q in quads)
                {
                    // laid out from the bottom left of a tile-wide icon standing on its tile, as tg's maptext_x and maptext_y count
                    WorldTextRegion r = q.Region;
                    q.Quad.Size = new Vector2(r.Width * pixel, r.Height * pixel);
                    q.Quad.CenterOffset = new Vector3(-16f * pixel + r.CenterX * pixel, r.CenterY * pixel, ImageTextLift);
                    AddChild(q.Node);
                }
                _imageTexts[image.Id] = shown = (image.Appearance, quads);
            }
            if (shown.Quads.Count == 0)
                continue;
            bool visible = ImageAnchor(image, out Vector3 at);
            foreach (WorldTextQuad q in shown.Quads)
            {
                q.Node.Visible = visible;
                if (visible)
                    q.Node.GlobalPosition = at;
            }
        }
    }

    // Where a private image stands: its host's node (a moving thing), its host's tile (a static thing), or its own tile.
    private bool ImageAnchor(ImageEntry image, out Vector3 at)
    {
        at = default;
        long host = image.AttachedTo != 0 ? image.AttachedTo : image.Holder;
        if (host != 0 && _entries.TryGetValue(host, out Entry e) && e.Node != null && e.Node.IsInsideTree())
        {
            at = e.Node.GlobalPosition;
            return e.Node.Visible;
        }
        if (host != 0 && _replica.TryGet(host, out ReplicaEntity entity))
        {
            at = new Vector3(TileSpace.WorldX(entity.State.X), TileSpace.WorldY(entity.State.Z), TileSpace.WorldZ(entity.State.Y));
            return true;
        }
        if (image.TurfX != 0)
        {
            at = new Vector3(TileSpace.WorldX(image.TurfX), TileSpace.WorldY(image.TurfZ), TileSpace.WorldZ(image.TurfY));
            return true;
        }
        return false;
    }
}
