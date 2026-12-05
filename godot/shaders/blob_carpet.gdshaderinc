// The blob carpet's shared part (DV916; blob_carpet.gdshader draws the carpet, blob_strands.gdshader its tendrils): tg's blob.dmi tile
// pictures as the layers of a Texture2DArray (state, dir, frame; the frame follows the clock as BYOND's icon animation does, 12 frames of
// 0.3 s), the motion's numbers (BlobCarpetMotion.cs), the last hits and the mobs near the blob, and the lighting the floors have
// (turf_kit.gdshader: the light grid plus Godot's shadowed lights).
#include "res://shaders/light_grid.gdshaderinc"
#include "res://shaders/world_light.gdshaderinc"

#ifdef BLOB_PLAIN_PICTURES
// no anisotropic filtering: a large surface seen edge on (the lining of a ceiling) costs many texture taps a pixel with it
uniform sampler2DArray pictures : source_color, filter_nearest_mipmap, repeat_disable;
#else
uniform sampler2DArray pictures : source_color, filter_nearest_mipmap_anisotropic, repeat_disable;
#endif
uniform bool has_pictures = false;
uniform float frames = 12.0;
uniform float frame_seconds = 0.3;
uniform float now = 0.0;
uniform float wave_speed = 0.45;
uniform float wave_amplitude = 0.1;
uniform float wave_lag = 1.4;
uniform float swarm_scale = 2.5;
uniform float swarm_speed = 0.15;
uniform float swarm_amplitude = 0.1;
uniform float sense_radius = 4.0;
uniform float rise_seconds = 0.5;
uniform float ripple = 0.02;
uniform float detail_distance = 20.0;
uniform float detail_fade = 5.0;
uniform vec4 impacts[8]; // xyz: where a blob tile was hit, w: when
uniform vec4 mobs[4]; // xyz: a living mob near the blob, w: 1 (0: none)

varying flat float v_layer;
varying vec3 v_world;

float blob_frame() {
	return mod(floor(now / frame_seconds), frames);
}

// how far a new tile has risen out of the floor, 0..1
float blob_rise(float born) {
	return smoothstep(0.0, 1.0, (now - born) / rise_seconds);
}

// the tile picture at uv in the vertex's layer, tinted
vec3 blob_albedo(vec2 raw_uv, vec3 tint) {
	vec3 albedo = vec3(0.6);
	if (has_pictures) {
		// one whole tile picture per face, texel centres as the floors read them (turf_kit.gdshader)
		vec2 uv = clamp(raw_uv, vec2(0.0), vec2(1.0));
		vec2 texels = vec2(textureSize(pictures, 0).xy);
		vec2 centre = (min(floor(uv * texels), texels - 1.0) + 0.5) / texels;
		albedo = textureGrad(pictures, vec3(centre, v_layer), dFdx(uv), dFdy(uv)).rgb;
	}
	return albedo * tint;
}
