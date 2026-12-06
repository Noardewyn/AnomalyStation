// The blob's tendrils of the far blocks (DV916): each strand a flat ribbon (BlobCarpet.RibbonMesh) turned to face the eye and shaded as
// round, with the motion of blob_strands.gdshader: a far clump draws every third strand, its middle first, as much wider as it keeps
// fewer (BlobCarpet.FarKeep), the same share of the view in fewer instances, each at a fifth of a tube's triangles, moving exactly as the
// near tube it stands for. Both faces are drawn, as the ribbon turns.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_disabled, world_vertex_coords;

#define BLOB_FAR
#include "res://shaders/blob_strands.gdshaderinc"
