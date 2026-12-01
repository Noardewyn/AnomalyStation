// Translated from tgstation (snapshot 1d99bd7f): code/datums/bodypart_overlays/texture_bodypart_overlay.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the base texture's procs (gaps SP2c, D349: the cerulean's abyss texture derives from it), the checkered texture
// and the mesh textures worn clothing puts on the limbs (equipment_bodypart_texture).
// The type itself is declared here, in the earliest .dme file that declares it (rules 2.3).

/// Bodypart overlays focused on texturing limbs
// tg: code/datums/bodypart_overlays/texture_bodypart_overlay.dm:2
[DmPath("/datum/bodypart_texture")]
public partial class datum_bodypart_texture : datum
{
    // tg: code/datums/bodypart_overlays/texture_bodypart_overlay.dm:12
    [DmParams()]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        cached_texture_icon = Dm.icon(texture_icon, Dm.str(texture_icon_state));
    }

    // tg: code/datums/bodypart_overlays/texture_bodypart_overlay.dm:16
    public virtual void modify_bodypart_appearance(image appearance = null, object overlay_flags = null)
    {
        float filter_width = ICON_SIZE_X * (Dm.truthy(Dm.bitand(overlay_flags, LIMB_OVERLAY_WIDE_ICON)) ? 3 : 1);
        float filter_height = ICON_SIZE_Y * (Dm.truthy(Dm.bitand(overlay_flags, LIMB_OVERLAY_TALL_ICON)) ? 3 : 1);

        for (float i = 0; i <= filter_width; i += ICON_SIZE_X)
        {
            for (float j = 0; j <= filter_height; j += ICON_SIZE_Y)
                appearance.add_filter(Dm.text("bodypart_texture_[]_[]/[]", texture_icon_state, i, j), 1, layering_filter(cached_texture_icon, x: i, y: j, blend_mode: BLEND_INSET_OVERLAY) as DmList);
        }
    }

    // tg: code/datums/bodypart_overlays/texture_bodypart_overlay.dm:24
    public virtual object icon_render_key()
    {
        return type;
    }

    // tg: code/datums/bodypart_overlays/texture_bodypart_overlay.dm:27
    public virtual object can_texture_bodypart(obj_item_bodypart bodypart_owner = null)
    {
        foreach (datum_bodypart_texture other_texture in Dm.each_cast<datum_bodypart_texture>(bodypart_owner.bodypart_textures))
        {
            if (other_texture.overlay_priority > overlay_priority)
                return FALSE;
        }
        return TRUE;
    }
}

// tg: code/datums/bodypart_overlays/texture_bodypart_overlay.dm:43
public partial class datum_bodypart_texture_checkered : datum_bodypart_texture
{
    // tg: code/datums/bodypart_overlays/texture_bodypart_overlay.dm:48
    public override void modify_bodypart_appearance(image appearance = null, object overlay_flags = null)
    {
        base.modify_bodypart_appearance(appearance, overlay_flags);
        appearance.color = COLOR_WHITE;
    }
}

// tg: code/datums/bodypart_overlays/texture_bodypart_overlay.dm:57
public partial class datum_bodypart_texture_mesh : datum_bodypart_texture
{
    // tg: code/datums/bodypart_overlays/texture_bodypart_overlay.dm:78
    [DmParams()]
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        cached_displacement_icon = Dm.icon(displacement_icon, displacement_icon_state);
        cached_lighting_icon = Dm.icon(lighting_icon, lighting_icon_state);
    }

    // tg: code/datums/bodypart_overlays/texture_bodypart_overlay.dm:83
    public override void modify_bodypart_appearance(image appearance = null, object overlay_flags = null)
    {
        if (Dm.truthy(Dm.bitand(overlay_flags, LIMB_OVERLAY_CORE)))
            return; // the bodypart itself doesn't need mesh

        base.modify_bodypart_appearance(appearance, overlay_flags);
        // adds an outline so the texture doesn't end abruptly
        appearance.add_filter("outline", 3, outline_filter(1, outline_color, OUTLINE_SHARP) as DmList);
        // forces white (blends better with the texture)
        appearance.color = COLOR_WHITE;

        float filter_width = ICON_SIZE_X * (Dm.truthy(Dm.bitand(overlay_flags, LIMB_OVERLAY_WIDE_ICON)) ? 3 : 1);
        float filter_height = ICON_SIZE_Y * (Dm.truthy(Dm.bitand(overlay_flags, LIMB_OVERLAY_TALL_ICON)) ? 3 : 1);
        for (float i = 0; i <= filter_width; i += ICON_SIZE_X)
        {
            for (float j = 0; j <= filter_height; j += ICON_SIZE_Y)
            {
                // adds a displacement map so the outline lines up with the bottom of the sprite
                appearance.add_filter(Dm.text("displacement_[]/[]", i, j), 2, displacement_map_filter(cached_displacement_icon, x: i, y: j, size: 1) as DmList);
                // adds a bit of lighting to make the texture look less flat
                appearance.add_filter(Dm.text("lighting_[]/[]", i, j), 4, layering_filter(cached_lighting_icon, x: i, y: j, blend_mode: BLEND_MULTIPLY) as DmList);
            }
        }
    }
}
