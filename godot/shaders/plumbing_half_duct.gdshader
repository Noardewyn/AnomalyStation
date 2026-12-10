// The half duct under a plumbing machine (Render/PlumbingMarkers): tg's duct picture in the duct's colour, lit by the light grid as the ducts
// beside it are (placeholder_lit's lighting), so it reads as the same pipe running on under the machine.
shader_type spatial;
render_mode diffuse_burley, specular_disabled, cull_disabled;

#include "res://shaders/light_grid.gdshaderinc"
#include "res://shaders/world_light.gdshaderinc"

uniform sampler2D picture : source_color, filter_nearest, repeat_disable;
uniform vec4 color : source_color = vec4(1.0);

varying vec3 v_world;

void vertex() {
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec4 texel = texture(picture, UV) * color;
	if (texel.a < 0.5 || anomaly_ghosted(v_world, FRAGCOORD.xy)) { discard; }
	vec3 shown = anomaly_previewed(texel.rgb, v_world, 0.0);
	ALBEDO = shown;
	ROUGHNESS = 0.8;
	EMISSION = shown * anomaly_grid_light(v_world);
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	EMISSION += shown * anomaly_sky_light(v_world, wn);
	anomaly_sun_share = anomaly_sun_share_at(v_world, wn, length(VERTEX));
}
