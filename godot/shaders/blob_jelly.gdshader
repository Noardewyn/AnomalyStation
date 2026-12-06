// The jelly blob's shell seen from outside (DV916, blob_jelly.gdshaderinc): front faces only, so the shell's top seen from under it costs
// nothing; BlobCarpetLayer swaps in blob_jelly_inside.gdshader while the eye is in the jelly.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled, fog_disabled;

#include "res://shaders/blob_jelly.gdshaderinc"
