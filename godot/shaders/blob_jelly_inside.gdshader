// The jelly blob's shell while the eye is in the jelly (DV916, blob_jelly.gdshaderinc): both faces, the back faces drawing the jelly from
// the eye to where the view leaves it, faded near the eye like a fog, so a creature inside sees round itself.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

#define JELLY_INSIDE
#include "res://shaders/blob_jelly.gdshaderinc"
