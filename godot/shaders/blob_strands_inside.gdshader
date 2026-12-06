// The blob's tendrils near the eye while the eye is in the jelly (DV916): blob_strands.gdshader's tubes, a strand within near_fade metres of
// the eye dissolving in a dither, so a creature inside the blob sees past it. Its discard costs the opaque pass, so BlobCarpetLayer swaps it
// in only while the eye is inside.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_disabled, world_vertex_coords;

#define BLOB_NEAR_FADE
#include "res://shaders/blob_strands.gdshaderinc"
