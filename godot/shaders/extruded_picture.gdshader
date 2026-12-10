// A tg picture made solid in the world (SpriteExtrusion: the plant standing in a hydroponics tray, MapRenderer.AddStandingOverlays): its pixels sharp
// and its empty ones cut, lit by the light grid like every other world surface (docs/ai/specs/light-grid.md section 7), its faces shaded by a fixed key
// direction so the one-pixel sides read as the solid's edges.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_disabled;

#include "res://shaders/light_grid.gdshaderinc"
#include "res://shaders/world_light.gdshaderinc"

uniform sampler2D picture : source_color, filter_nearest, repeat_disable;
uniform float facet_contrast = 0.35;

varying vec3 v_world;
varying vec3 v_normal;

void vertex() {
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec4 texel = texture(picture, UV);
	if (anomaly_ghosted(v_world, FRAGCOORD.xy)) { discard; } // a shuttle the editor shows at its dock
	vec3 shown = anomaly_previewed(texel.rgb, v_world, 0.0); // the editor's preview
	ALBEDO = shown;
	ALPHA = texel.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	ROUGHNESS = 0.95;
	vec3 key = normalize(vec3(-0.45, 0.8, 0.35));
	float facet = 1.0 - facet_contrast + facet_contrast * clamp(dot(normalize(v_normal), key) * 0.5 + 0.5, 0.0, 1.0);
	EMISSION = shown * anomaly_grid_light(v_world) * facet;
	EMISSION += shown * anomaly_sky_light(v_world, normalize(v_normal));
	anomaly_sun_share = anomaly_sun_share_at(v_world, normalize(v_normal), length(VERTEX));
}
