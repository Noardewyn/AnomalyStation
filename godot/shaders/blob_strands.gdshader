// The blob's tendrils near the eye (DV916, BlobCarpet.cs): every strand an instance of one tapered tube one unit high (UV2.y: how far up a
// vertex is), a block's strands one MultiMesh. An instance carries its root and size (its transform), its tint with its tile's first
// picture layer in the colour's alpha, and in its custom data its phase, its lean (metres) and the lean's way, and when its tile grew. All
// the motion is in blob_strands.gdshaderinc: the strand bends as one smooth curve, a slow wave running up it from root to tip and a slow
// field over the world leaning neighbours together; near the eye the strands by a recent hit ease into a bristle (rigid, straight, splayed
// out, taller, shivering) and relax, those near a living mob reach toward it, and a new tile's strands rise out of the floor. The root
// stays put; the tip moves most, and the strand's surface never reaches more than `contain` metres past its tile's sides
// (CarpetMotion.ContainAxis).
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_disabled, world_vertex_coords;

#include "res://shaders/blob_strands.gdshaderinc"
