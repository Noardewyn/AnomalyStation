// The blob strands' shared body (DV916): blob_strands.gdshader draws the tubes near the eye, blob_strands_far.gdshader (BLOB_FAR) the
// ribbons of the far blocks (BlobCarpet.RibbonMesh), with the same motion: a far ribbon moves exactly as the near tube it stands for.
#include "res://shaders/blob_carpet.gdshaderinc"

uniform float tile_size = 2.0;
uniform float contain = -0.3; // how far (metres) a strand's surface may reach past its tile's sides (negative: it stays that far inside them)
uniform float ceiling = 1.9; // how tall (metres) a stretched strand may grow
uniform float hit_rise = 0.2;
uniform float hit_core = 1.2;
uniform float hit_radius = 2.0;
uniform float hit_hold = 0.35;
uniform float hit_relax = 0.6;
uniform float hit_splay = 0.4;
uniform float hit_tense = 0.18;
uniform float hit_shiver = 0.04;
uniform float hit_shade = 0.22;
uniform float sense_tilt = 0.45;
uniform float sense_curl = 0.25;
uniform float sense_stretch = 0.5;
uniform float keep = 0.45;
uniform float max_tilt = 1.4;
instance uniform float born_epoch = 0.0; // the layer clock when the block was built (seconds): the instances' growth times count from it
varying vec3 v_light;
varying float v_stiff; // how stiff a hit leaves the strand, 0..1 (it darkens it)
#ifdef BLOB_NEAR_FADE
uniform float near_fade = 0.9;
#endif

// how stiff a hit leaves a strand `age` seconds after it: eased stiff, held, eased back to slack, never past it (CarpetMotion.Stiffen)
float blob_stiffen(float age) {
	return smoothstep(0.0, hit_rise, age) * (1.0 - smoothstep(hit_rise + hit_hold, hit_rise + hit_hold + hit_relax, age));
}

void vertex() {
	v_layer = floor(COLOR.a + 0.5) + blob_frame();
	float up = UV2.y;
	float bend = up * up;
	float phase = INSTANCE_CUSTOM.x;
	// the strand's root on the floor: the instance's origin (MODEL_MATRIX holds the instance's transform), so the whole strand reads one
	// place for the fields below and keeps its round section
	vec3 root = MODEL_MATRIX[3].xyz;
#ifdef BLOB_FAR
	// the ribbon: its x is its signed half width here (the mesh's x times the strand's radius); it is drawn on the strand's axis below
	float half_width = VERTEX.x - root.x;
	VERTEX.x = root.x;
#endif
	float top = length(MODEL_MATRIX[1].xyz);
	// the field (CarpetMotion.Field): a slow lean over the world, two waves on each axis crossing the blob, so neighbouring strands lean
	// together and the motion ripples across the blob
	vec2 cell = root.xz / swarm_scale;
	float t = now * swarm_speed * TAU;
	vec2 field = vec2(sin(cell.x * 0.8 + cell.y * 0.6 - t) + 0.5 * sin(cell.y * 1.3 - cell.x * 0.4 - t * 1.3 + 1.7),
		sin(cell.y * 0.9 - cell.x * 0.5 - t * 0.9 + 0.6) + 0.5 * sin(cell.x * 1.1 + cell.y * 0.7 - t * 1.2 + 2.9)) / 1.5;
	// the idle sway (CarpetMotion.Idle): the strand's lean, its own slow wave running from root to tip (a way, speed and size from its
	// phase; the tip wave_lag behind the root, sweeping an ellipse) and the field, all of it growing with the square of the height below,
	// so the root stays put and the strand bends as one smooth curve
	float speed = 0.8 + 0.4 * fract(phase * 0.618034);
	float size = 0.7 + 0.6 * fract(phase * 0.414214);
	float wave = now * wave_speed * TAU * speed - wave_lag * up + phase;
	vec2 way = vec2(cos(phase * 2.39996), sin(phase * 2.39996));
	vec2 swing = way * sin(wave) + vec2(-way.y, way.x) * (0.5 * cos(wave));
	vec2 offset = vec2(cos(INSTANCE_CUSTOM.z), sin(INSTANCE_CUSTOM.z)) * INSTANCE_CUSTOM.y + (swing * (wave_amplitude * size) + field * swarm_amplitude) * top;
	// near the eye the hits and the mobs act on the strand (CarpetMotion.React, the same for its whole height): a hit bristles the strands
	// near it, out from it (the strongest hit counts, so hits in a row keep them bristled; the ways out add up weighed by it, so the splay
	// turns smoothly from one hit to the next); a mob draws them toward itself, curls their tips and stretches them
	vec2 tilt = vec2(0.0);
	vec2 curl = vec2(0.0);
	vec2 away = vec2(0.0);
	float stiff = 0.0;
	float stretch = 0.0;
	float eye = length(root - CAMERA_POSITION_WORLD);
	bool close = eye < detail_distance;
	if (close) {
		for (int i = 0; i < 8; i++) {
			float age = now - impacts[i].w;
			if (age < 0.0 || age > hit_rise + hit_hold + hit_relax) { continue; }
			vec2 outward = root.xz - impacts[i].xz;
			float d = length(outward);
			if (d > hit_radius) { continue; }
			float s = blob_stiffen(age) * (1.0 - smoothstep(hit_core, hit_radius, d));
			stiff = max(stiff, s);
			away += outward / max(d, 0.05) * s;
		}
		for (int i = 0; i < 4; i++) {
			if (mobs[i].w < 0.5) { continue; }
			vec2 toward = mobs[i].xz - root.xz;
			float d = length(toward);
			if (d > sense_radius || d < 0.05) { continue; }
			float g = 1.0 - smoothstep(0.25 * sense_radius, sense_radius, d);
			tilt += toward / d * g * sense_tilt;
			curl += toward / d * g * sense_curl;
			stretch = max(stretch, g);
		}
	}
	away /= max(length(away), 1.0);
	// faded out toward detail_distance, so nothing pops as the eye moves (CarpetMotion.Detail)
	float near = 1.0 - smoothstep(detail_distance - detail_fade, detail_distance, eye);
	tilt *= near;
	curl *= near;
	stiff *= near;
	away *= near;
	stretch *= near;
	// the bend (CarpetMotion.Bend): a bristling strand lets go of its sway and of the mobs' pull, goes rigid and straight, splays out
	// from the hits, pulls taller and shivers; the mobs' angle grows from root to tip and their curl bends the tip further; the angle turns the strand about its root, so it
	// keeps its length as it tilts; a mob lengthens it, never past the ceiling
	float slack = 1.0 - stiff;
	tilt *= slack;
	curl *= slack;
	vec2 splay = away * hit_splay;
	vec2 angle = tilt * (0.4 + 0.6 * up) + curl * (up * up * up) + splay;
	float theta = min(length(angle), max_tilt);
	vec2 dir = angle / max(length(angle), 1e-4);
	float tip = min(length(tilt + curl + splay), max_tilt);
	float grow = min((1.0 + hit_tense * stiff) * (1.0 + sense_stretch * stretch * slack), ceiling / (top * cos(tip)));
	float floor_y = NODE_POSITION_WORLD.y;
	// the growth time is seconds from the block's build (BlobCarpetLayer.StrandBuffer): small, so a half float keeps it exact
	float h = up * top * grow * blob_rise(born_epoch + INSTANCE_CUSTOM.w);
	vec2 sway = offset * bend * slack + vec2(sin(now * 107.0 + phase * 7.0), cos(now * 97.0 + phase * 5.0)) * (hit_shiver * stiff * up);
	// the strand's axis at this height, kept so its surface stays within `contain` of the tile (x grows east, z south; a tile spans
	// tile_size from a multiple): the axis keeps the strand's radius here (Tendril.RadiusAt; the instance's x scale is its root radius)
	// further in. The C# twin is CarpetMotion.ContainAxis.
	float radius = length(MODEL_MATRIX[0].xyz) * sqrt(max(1.0 - up * up * up, 0.0));
	vec2 tile_min = floor(root.xz / tile_size) * tile_size;
	vec2 axis = clamp(root.xz + sway + dir * sin(theta) * h, tile_min - (contain - radius), tile_min + tile_size + (contain - radius));
	// and kept `keep` plus its radius from every mob's middle, so a strand reaching for a mob never passes through it (CarpetMotion.KeepOut)
	if (close) {
		for (int i = 0; i < 4; i++) {
			vec2 off = axis - mobs[i].xz;
			float r = length(off);
			if (mobs[i].w > 0.5 && r < keep + radius) { axis = mobs[i].xz + off / max(r, 1e-4) * (keep + radius); }
		}
	}
	VERTEX.xz += axis - root.xz;
#ifdef BLOB_FAR
	// turned about the strand to face the eye, and shaded as the round strand it stands for: the normal swings from facing the eye to
	// the side at the edges
	vec2 view = normalize(VERTEX.xz - CAMERA_POSITION_WORLD.xz + vec2(1e-4, 0.0));
	vec2 side = vec2(-view.y, view.x);
	VERTEX.xz += side * half_width;
	NORMAL = normalize(vec3(-view.x, 0.0, -view.y) + vec3(side.x, 0.0, side.y) * sign(half_width) * 0.9);
#endif
	VERTEX.y = floor_y + cos(theta) * h;
	v_stiff = stiff;
	// the floors' lighting (the light grid, the sky, the sun's share) reckoned per vertex, not per pixel: a strand is thin and spans one tile,
	// whose grid light is a smooth blend, and the strands cover much of the screen many times over
	vec3 wn = normalize(NORMAL);
	vec3 p = VERTEX + wn * 0.01;
	v_light = anomaly_grid_light(p) + anomaly_sky_light(p, wn);
	anomaly_sun_share = anomaly_sun_share_at(p, wn, length(VERTEX - CAMERA_POSITION_WORLD));
}

void fragment() {
#ifdef BLOB_NEAR_FADE
	// blob_strands_inside.gdshader: a strand within near_fade metres of the eye dissolves in a dither, so a creature inside the jelly sees past it
	float dither = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
	if (length(VERTEX) < near_fade * (0.5 + 0.5 * dither)) {
		discard;
	}
#endif
	// a bristling strand darker, never brighter
	vec3 albedo = blob_albedo(UV, COLOR.rgb) * (1.0 - hit_shade * v_stiff);
	ALBEDO = albedo;
	ROUGHNESS = 0.7;
	EMISSION = albedo * v_light;
}
