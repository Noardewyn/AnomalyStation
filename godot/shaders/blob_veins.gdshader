// The veins hung in the blob's jelly (DV916, BlobJelly.Veins): each an instance of a unit tube (UV2.y: how far along it a vertex is) whose
// transform stretches it between its two points; it sags by its custom x at its middle and sways a little there, its ends fixed. Tinted
// and pictured as the strands are (COLOR: linear tint, picture layer in its alpha), and dark, so they read as veins through the jelly. Lit by
// the light grid alone (unshaded): inside the murky jelly the scene's lights and shadows on a thin dark vein do not show, and cost a light
// loop a pixel.
shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled, world_vertex_coords;

#include "res://shaders/blob_carpet.gdshaderinc"

uniform float vein_shade = 0.35;
varying vec3 v_light;

void vertex() {
	v_layer = floor(COLOR.a + 0.5) + blob_frame();
	float t = UV2.y;
	float belly = 4.0 * t * (1.0 - t);
	vec3 root = MODEL_MATRIX[3].xyz;
	VERTEX.y -= INSTANCE_CUSTOM.x * belly;
	VERTEX.xz += vec2(sin(now * 0.9 + root.x * 1.3 + root.z * 0.7), cos(now * 0.8 + root.z * 1.1 - root.x * 0.5)) * 0.02 * belly;
	vec3 wn = normalize(NORMAL);
	vec3 p = VERTEX + wn * 0.01;
	v_light = anomaly_grid_light(p) + anomaly_sky_light(p, wn);
}

void fragment() {
	// the picture only shades the tint: its dark pixels would make a thin vein black
	vec3 albedo = COLOR.rgb * (0.5 + 0.9 * dot(blob_albedo(UV, vec3(1.0)), vec3(0.2126, 0.7152, 0.0722))) * vein_shade;
	ALBEDO = albedo * (v_light + 0.15);
}
