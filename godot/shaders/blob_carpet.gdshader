// The blob carpet (DV916, BlobCarpet.cs): the low layer of flesh the blob tiles are drawn as, one mesh per block of tiles. A vertex carries
// its tile's first picture layer (UV2.x), its tint (COLOR, already linear) and when its tile grew (CUSTOM0.x). The block's node stands on
// its level's floor, so VERTEX.y is the height above the floor: the carpet ripples slowly with its edge kept on the floor, and a new tile
// rises out of the floor.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_disabled;

#include "res://shaders/blob_carpet.gdshaderinc"

varying vec3 v_light;

void vertex() {
	v_layer = floor(UV2.x + 0.5) + blob_frame();
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += ripple * sin(world.x * 1.7 + now * 1.3) * cos(world.z * 1.9 - now * 1.1) * clamp(VERTEX.y / 0.1, 0.0, 1.0);
	VERTEX.y *= blob_rise(CUSTOM0.x);
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// the light grid and the sky per vertex (eight a tile side): the grid is a smooth blend over a tile
	vec3 wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_light = anomaly_grid_light(v_world + wn * 0.01) + anomaly_sky_light(v_world + wn * 0.01, wn);
}

void fragment() {
	vec3 albedo = blob_albedo(UV, COLOR.rgb);
	ALBEDO = albedo;
	ROUGHNESS = 0.7;
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	vec3 p = v_world + wn * 0.01;
	EMISSION = albedo * v_light;
	anomaly_sun_share = anomaly_sun_share_at(p, wn, length(VERTEX));
}
