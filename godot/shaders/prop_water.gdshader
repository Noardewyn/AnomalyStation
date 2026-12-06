// The water shader (docs/ai/specs/models.md, a part's "shader": "water" or "swirl"): running water drawn in tg's pixels, with no texture and no
// particles. Upright faces (a shower's spray, a tap's stream) show columns of drops falling down them and a few drops bouncing where they reach
// the bottom; level faces (the floor under a shower, a filling basin) show splash rings opening where drops land. "swirl" turns a level face into
// water spinning down a drain (a toilet's flush). Lit by the light grid as the props are, blended over what is behind it.
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, diffuse_burley, specular_disabled, shadows_disabled;

#include "res://shaders/light_grid.gdshaderinc"

uniform vec3 tint = vec3(0.45, 0.7, 0.9); // the water's colour (linear: the part's colour or its glTF base colour)
uniform float opacity = 0.7; // its glTF alpha
uniform vec3 box_min = vec3(-0.5); // the piece's bounds (ModelLibrary), in the mesh's frame
uniform vec3 box_max = vec3(0.5);
uniform bool swirl = false;

const float PIXELS = 24.0; // pixels a metre: a little finer than tg's 16, so a tap's thin stream has a few columns

varying vec3 v_local;
varying vec3 v_normal;
varying vec3 v_world;

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

void vertex() {
	v_local = VERTEX;
	v_normal = NORMAL;
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// Drops falling down an upright face: columns across the face, dashes running down each at its own pace.
vec2 falling(vec3 p, vec3 n) {
	vec2 across = normalize(vec2(-n.z, n.x) + vec2(1e-4, 0.0));
	float column = floor(dot(p.xz, across) * PIXELS);
	float y = floor(p.y * PIXELS) / PIXELS;
	float speed = 2.6 + 1.4 * hash(vec2(column, 1.0));
	float f = fract((y + TIME * speed) / 0.3 + hash(vec2(column, 2.0)));
	float drop = step(f, 0.4) * step(0.25, hash(vec2(column, 3.0)));
	float height = (p.y - box_min.y) / max(box_max.y - box_min.y, 1e-3);
	float alpha = (0.2 + 0.8 * drop) * smoothstep(1.0, 0.85, height);
	// at the bottom drops bounce: pixels that flash for a moment
	vec2 cell = vec2(column, floor(p.y * PIXELS));
	float bounce = step(height, 0.08) * step(0.8, hash(cell + floor(TIME * 14.0)));
	return vec2(alpha + bounce, drop * 0.4 + bounce);
}

// Splash rings on a level face: in each cell a drop lands at its own spot and moment, and a ring opens from it.
vec2 rings(vec2 p) {
	vec2 q = floor(p * PIXELS) / PIXELS;
	float size = 0.14;
	vec2 base = floor(q / size);
	float ring = 0.0;
	for (int i = -1; i <= 1; i++) {
		for (int j = -1; j <= 1; j++) {
			vec2 c = base + vec2(float(i), float(j));
			vec2 spot = (c + vec2(hash(c), hash(c + 5.0))) * size;
			float age = fract(TIME * (1.2 + hash(c + 9.0)) + hash(c + 13.0));
			float radius = age * size * 0.8;
			float edge = 1.0 - step(0.75 / PIXELS, abs(length(q - spot) - radius));
			ring = max(ring, edge * (1.0 - age));
		}
	}
	return vec2(0.5 + ring, ring);
}

// Water spinning down the drain: spiral bands round the middle of the piece, darker toward the hole.
vec2 swirling(vec2 p) {
	vec2 centre = (box_min.xz + box_max.xz) * 0.5;
	vec2 half_size = max((box_max.xz - box_min.xz) * 0.5, vec2(1e-3));
	vec2 d = (floor(p * PIXELS) / PIXELS - centre) / half_size;
	float r = length(d);
	float a = atan(d.y, d.x);
	float band = step(0.55, 0.5 + 0.5 * sin(a * 3.0 + r * 9.0 - TIME * 9.0));
	return vec2(0.75 + 0.25 * band, band * (1.0 - r) + 0.15) * vec2(1.0, smoothstep(0.0, 0.35, r));
}

void fragment() {
	vec3 n = normalize(v_normal);
	vec2 look = swirl ? swirling(v_local.xz) : abs(n.y) < 0.6 ? falling(v_local, n) : rings(v_local.xz);
	float alpha = look.x;
	float shine = look.y;
	if (!swirl && abs(n.y) >= 0.6) {
		// a level face's edge fades, so a basin's water and the wet floor have no hard rim
		vec2 centre = (box_min.xz + box_max.xz) * 0.5;
		vec2 half_size = max((box_max.xz - box_min.xz) * 0.5, vec2(1e-3));
		alpha *= 1.0 - smoothstep(0.7, 1.0, length((v_local.xz - centre) / half_size));
	}
	vec3 wn = normalize((MODEL_MATRIX * vec4(n, 0.0)).xyz);
	vec3 light = anomaly_grid_light(v_world) + anomaly_sky_light(v_world, wn);
	ALBEDO = vec3(0.0);
	ROUGHNESS = 1.0;
	EMISSION = mix(tint, vec3(1.0), clamp(shine, 0.0, 1.0) * 0.6) * light;
	ALPHA = clamp(opacity * alpha, 0.0, 1.0);
}
