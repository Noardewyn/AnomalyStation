// The flesh lining the walls, closed doors, windows and ceiling round the jelly blob (DV916, BlobJelly.Lining): the carpet's picture and
// tint (blob_carpet.gdshader), lit by the light grid alone (unshaded) and its picture without anisotropic filtering. The lining covers
// large surfaces seen edge on (a ceiling from below), where the scene's light loop and anisotropic taps made it cost about as much as the
// rest of the blob together; a thin layer of flesh shows no shadows of its own worth that.
shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

#define BLOB_PLAIN_PICTURES
#include "res://shaders/blob_carpet.gdshaderinc"

uniform float lining_shade = 1.0;
varying vec3 v_light;

void vertex() {
	v_layer = floor(UV2.x + 0.5) + blob_frame();
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// the grid's light per vertex (eight a tile side), and a little fixed shading so the lumps read
	vec3 wn = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	vec3 p = v_world + wn * 0.01;
	float lumps = 0.8 + 0.4 * abs(dot(wn, normalize(vec3(0.35, 0.6, 0.25))));
	v_light = (anomaly_grid_light(p) + anomaly_sky_light(p, wn)) * lumps * lining_shade;
}

void fragment() {
	ALBEDO = blob_albedo(UV, COLOR.rgb) * v_light;
}
