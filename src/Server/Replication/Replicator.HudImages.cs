using Anomaly.Core.DmShim;
using Anomaly.Protocol;
using Anomaly.Core.Tg;

namespace Anomaly.Server.Replication;

// DEVIATION(DV899): the images tg draws over the player's own tile on a HUD plane, with what they show in their vis_contents (the
// riding minigame's arrows and hearts, riding_minigame.dm:44-61: two images on the rider, ABOVE_HUD_PLANE, in his client.images).
// The player's own tile is the middle of tg's view, but the first-person client draws no image on its own body, so the children of
// such an image travel as screen objects instead: each its own screen entry, placed from the screen's middle by the image's pixel
// offsets (the minigame's pixel_w 32 is one tile right of the middle, pixel_z -32 one tile down) and moved inside that by its own
// pixel_x and pixel_y, as BYOND draws a vis_contents child. The HUD then draws them with their flicks and animate() chains as it
// draws any screen object. The holder image itself is left out of the private images (tg's two show "nothing"). An image with no
// child (the do_after progress bar on oneself) stays a private image.
public sealed partial class Replicator
{
    // Whether a session's player has the movable as such a child now: its animate() chains are kept for the private blocks, as a screen
    // object's are (a rising arrow is made and animated in the same tick, before any session has listed it).
    private bool IsHudImageChild(long id)
    {
        if (!_registry.TryGet(id, out object o) || o is not atom_movable { loc: null, gc_destroyed: null } child)
            return false;
        foreach (SessionState session in _sessions.Values)
            if (session.ShowsOnHud(child))
                return true;
        return false;
    }

    private sealed partial class SessionState
    {
        private readonly Dictionary<long, string> _hudImageLocs = new(); // a child's id -> the screen_loc it is sent with
        private readonly HashSet<image> _hudImages = new(ReferenceEqualityComparer.Instance);
        private client _hudClient; // the player the last collection read

        // Whether one of the player's HUD-plane images on his own mob holds the child.
        internal bool ShowsOnHud(atom_movable child)
        {
            mob own = _hudClient?.mob;
            DmList images = _hudClient?.images;
            if (own == null || images == null)
                return false;
            for (int i = 1; i <= images.Count; i++)
            {
                if (images[(float)i] is not image img || !ReferenceEquals(img.loc, own) || !OnHudPlane(img.plane))
                    continue;
                DmList vis = img.vis_contents;
                for (int k = 1; k <= vis.Count; k++)
                    if (ReferenceEquals(vis[(float)k], child))
                        return true;
            }
            return false;
        }

        // Adds to _current the vis_contents children of the player's HUD-plane images on his own mob, with their places.
        private void CollectHudImages(client player, float seeInvisible)
        {
            _hudImageLocs.Clear();
            _hudImages.Clear();
            _hudClient = player;
            mob own = player.mob;
            DmList images = player.images;
            if (own == null || images == null)
                return;
            for (int i = 1; i <= images.Count; i++)
            {
                if (images[(float)i] is not image img || !ReferenceEquals(img.loc, own) || img.vis_contents.Count == 0 || !OnHudPlane(img.plane))
                    continue;
                string loc = FromMiddle(img.pixel_x + img.pixel_w, img.pixel_y + img.pixel_z);
                DmList vis = img.vis_contents;
                for (int k = 1; k <= vis.Count && _hudImageLocs.Count < Limits.MaxScreenEntries; k++)
                {
                    if (vis[(float)k] is not atom_movable child || child.dm_id == 0 || child.gc_destroyed != null || child.invisibility > seeInvisible)
                        continue;
                    if (_hudImageLocs.TryAdd(child.dm_id, loc))
                        _current.Add(child);
                }
                _hudImages.Add(img);
            }
        }

        // tg's HUD planes (layers.dm: HUD_PLANE 40, ABOVE_HUD_PLANE 41), whatever z offset SET_PLANE_EXPLICIT gave the image: an offset
        // plane is PLANE_RANGE lower per level (GET_NEW_PLANE), below every plane of the first level. Read outside the world, so by
        // that arithmetic, not by SSmapping's table (PLANE_TO_TRUE).
        private static bool OnHudPlane(float plane)
        {
            for (int level = 0; plane < Defines.LOWEST_EVER_PLANE && level < 64; level++)
                plane += Defines.PLANE_RANGE;
            return plane == Defines.HUD_PLANE || plane == Defines.ABOVE_HUD_PLANE;
        }

        /// <summary>
        /// The screen_loc of a point <paramref name="x"/>, <paramref name="y"/> pixels from the lower left corner of the middle tile
        /// ("CENTER+1,CENTER-1:16").
        /// </summary>
        internal static string FromMiddle(float x, float y) => Axis(x) + "," + Axis(y);

        private static string Axis(float pixels)
        {
            int p = (int)MathF.Round(pixels);
            int tile = (int)Math.Floor(p / 32.0);
            int rest = p - tile * 32;
            string at = tile switch
            {
                0 => "CENTER",
                > 0 => "CENTER+" + tile.ToString(System.Globalization.CultureInfo.InvariantCulture),
                _ => "CENTER" + tile.ToString(System.Globalization.CultureInfo.InvariantCulture),
            };
            return rest == 0 ? at : at + ":" + rest.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
