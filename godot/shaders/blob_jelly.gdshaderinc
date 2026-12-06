// The jelly blob's shell (DV916, BlobJelly.cs): a see-through mass of jelly filling each blob tile up to the ceiling, one heightfield per
// block with pillowy sides at bare floor, full height against a wall and a low dip over a special. blob_jelly.gdshader draws it from
// outside (front faces only), blob_jelly_inside.gdshader (JELLY_INSIDE) when the eye is in the jelly (back faces too).
//
// A pixel of the shell is the cell membrane (wrinkles, pores, tg's tile picture as capillaries, its darkest pixels opaque veins, a dimple
// and a ring on a hit) over the jelly behind it: the ray is walked tile by tile through the level's cells (BlobJelly.PackCells: flat
// columns as tall as the shell, their tops rounded down near a bare side as the shell's are) from where it enters to where it first
// leaves the jelly or meets the scene, and the length it spends inside sets how milky and deeply tinted the pixel is, so the tendrils,
// veins and specials inside are softened by the jelly in front of them, more the deeper they are. Each stretch of jelly is counted once,
// by the face the ray enters it through (or, from inside, the face it leaves through), so stacked faces never count the same jelly twice.
// A core or node of the level adds its glow along the ray. Beyond detail_near the membrane's fine texture fades out.
#include "res://shaders/blob_carpet.gdshaderinc"

uniform float tile_size = 2.0;
uniform float level_height = 2.0;
uniform float shell_top = 1.845; // the jelly's top over its floor (BlobJelly.ShellTop)
uniform float edge_round = 0.6; // metres: how far in from a bare side the shell rounds down (BlobJelly.ShellEdge)
uniform sampler2DArray cells : filter_nearest; // BlobJelly.PackCells, a layer a level: r height share, g strong, b bare sides, a blob
uniform vec3 cells_size = vec3(1.0); // the map's width and height (tiles) and its levels
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
uniform float vein_dark = 0.02; // a picture pixel darker than this (linear) is a vein (tg's clear pixels, grey 48, are 0.03: not veins)
uniform float dent_depth = 0.3;
uniform float dent_radius = 1.2;
uniform float ring_height = 0.07;
uniform float ring_speed = 2.6;
uniform float hit_seconds = 1.6;
uniform float skin_peristalsis = 0.06; // metres: the slow waves running across the membrane
uniform float gel_absorb = 0.48; // per metre of jelly: 1 tile (2 m) 62%, 2 tiles 85%, 3 tiles 94%: a murky gelatinous body
uniform float gel_absorb_inside = 0.3; // seen from inside the mass (after the fog ramp): about 2 tiles stay readable
uniform float gel_face = 0.24; // the cell membrane's own share face-on (denser than a thin slice of the body)
uniform float gel_rim = 0.8; // and at the rim, where the view crosses more of it: its edge shows
uniform float gel_fog_near = 0.6; // inside the mass: no jelly counted nearer than this (metres)...
uniform float gel_fog_far = 3.0; // ...and all of it from here
uniform float entry_slack = 0.75; // metres the walk may go from the face before it first finds jelly (the shell breathes, dents and rounds)
uniform float detail_near = 10.0; // metres: the membrane's wrinkles, pores and capillaries fade out from here...
uniform float detail_far = 16.0; // ...and are gone (not worked out) from here
uniform vec4 glows[16]; // xyz: a core or node, w: 1
uniform int glow_count = 0;
uniform float glow_radius = 1.7;
uniform float glow_strength = 2.6;
varying float v_strong; // 1 on a strong or reflective blob (its picture layer is a shield's or a reflective blob's)
varying float v_reflective; // 1 on a reflective blob (blob_glow's layers)
varying vec3 v_wnormal;
varying flat float v_floor; // the block's floor (its node stands on it)
varying vec3 v_light; // the light grid and the sky at the vertex (eight a tile side: the grid is a smooth blend over a tile)

// how far (metres, inward) the hits push the shell at a world point: a dimple that springs back and a ring running out from it
float skin_dent(vec3 world) {
	float push = 0.0;
	for (int i = 0; i < 8; i++) {
		float age = now - impacts[i].w;
		if (age < 0.0 || age > hit_seconds) { continue; }
		float d = length(world.xz - impacts[i].xz);
		push += dent_depth * exp(-d * d / (dent_radius * dent_radius)) * smoothstep(0.0, 0.06, age) * exp(-age * 4.0);
		push += ring_height * sin(9.0 * (d - ring_speed * age)) * exp(-age * 2.2) * smoothstep(0.2, 0.8, d) * (1.0 - smoothstep(2.5, 5.0, d));
	}
	return push;
}

// the picture's uv at a world point: from above on the top, from the side on the steep sides (so the veins are not streaked down them)
vec2 skin_uv(vec2 raw_uv, vec3 world, vec3 wn) {
	if (abs(wn.y) > 0.6) { return raw_uv; }
	vec2 side = abs(wn.x) > abs(wn.z) ? vec2(-world.z, world.y) : vec2(world.x, world.y);
	return fract(side / tile_size);
}

float skin_luma(vec3 linear) {
	return dot(linear, vec3(0.2126, 0.7152, 0.0722));
}

// a fixed light from above and a wet highlight, so the shape of the membrane reads whatever the room light
float skin_shade(vec3 wn) {
	return 0.6 + 0.6 * max(dot(wn, normalize(vec3(0.35, 1.0, 0.25))), 0.0);
}

float skin_wet(vec3 wn, vec3 world, vec3 eye) {
	vec3 v = normalize(eye - world);
	return pow(max(dot(reflect(-v, wn), normalize(vec3(0.35, 1.0, 0.25))), 0.0), 18.0);
}

// the untinted picture pixel at uv in the vertex's layer (blob_albedo without its tint)
vec3 skin_picture(vec2 uv) {
	return blob_albedo(uv, vec3(1.0));
}

// the texel of tile column c on level `level` (its layer); zero off the map
vec4 jelly_cell(ivec2 c, int level) {
	if (c.x < 0 || c.y < 0 || c.x >= int(cells_size.x) || c.y >= int(cells_size.y) || level < 0 || level >= int(cells_size.z)) {
		return vec4(0.0);
	}
	return texelFetch(cells, ivec3(c, level), 0);
}

#define JELLY_EDGE_SAMPLES 6

// the quarter ellipse of the surface rule: the share of the shell's height left at `d` metres from a bare neighbour's square
float jelly_profile(float d) {
	float r = 1.0 - clamp(d / edge_round, 0.0, 1.0);
	return sqrt(1.0 - r * r);
}

// the share of a tile's shell height left at `f` metres (east, north) into the tile, given its bare neighbours (BlobJelly.EdgeShare,
// its C# twin: keep the two the same): each bare side or diagonal by its distance, the shares multiplied, as the shell's surface rule
float jelly_edge(int bare, vec2 f) {
	vec2 g = vec2(tile_size) - f;
	float e = 1.0;
	if ((bare & 1) != 0) { e *= jelly_profile(g.y); }
	if ((bare & 2) != 0) { e *= jelly_profile(g.x); }
	if ((bare & 4) != 0) { e *= jelly_profile(f.y); }
	if ((bare & 8) != 0) { e *= jelly_profile(f.x); }
	if ((bare & 16) != 0) { e *= jelly_profile(length(g)); }
	if ((bare & 32) != 0) { e *= jelly_profile(length(vec2(g.x, f.y))); }
	if ((bare & 64) != 0) { e *= jelly_profile(length(f)); }
	if ((bare & 128) != 0) { e *= jelly_profile(length(vec2(f.x, g.y))); }
	return e;
}

// whether a world point is in the jelly by the columns (BlobJelly.IsInside)
bool jelly_inside_at(vec3 q) {
	int level = int(floor(q.y / level_height));
	ivec2 c = ivec2(floor(vec2(q.x, -q.z) / tile_size));
	vec4 cell = jelly_cell(c, level);
	return cell.a > 0.5 && q.y - float(level) * level_height < cell.r * shell_top * jelly_edge(int(cell.b * 255.0 + 0.5), vec2(q.x, -q.z) - vec2(c) * tile_size);
}

// the part of [lo, hi] where o + d t stays below `limit` (or, `above`, over it)
void jelly_clip(inout float lo, inout float hi, float o, float d, float limit, bool above) {
	if (abs(d) < 1e-6) {
		if ((o > limit) != above) { hi = lo; }
		return;
	}
	float t = (limit - o) / d;
	if ((d > 0.0) == above) { lo = max(lo, t); } else { hi = min(hi, t); }
}

// how inside the jelly counts at ray distance t seen from inside the mass: none near the eye, all of it past gel_fog_far
float jelly_fog(float t) {
	return smoothstep(gel_fog_near, gel_fog_far, t);
}

// The jelly (metres, a strong blob's counted 1.7 times) the ray eye + dir t crosses from t0 to t1, walked tile by tile through the level's
// columns: each tile's stretch clipped to the column's height and, near a side facing bare floor, to the shell's quarter-ellipse rounding
// at the stretch's middle height. It stops where the ray first leaves the jelly (t_exit), when `limit` metres are counted (nothing further
// shows), or when it has gone entry_slack from t0 without finding any. `fog`: weigh each stretch by jelly_fog (from inside).
float jelly_length(vec3 eye, vec3 dir, float t0, float t1, int level, bool fog, float limit, out float t_exit) {
	float floor_y = float(level) * level_height;
	vec2 o = vec2(eye.x, -eye.z) / tile_size;
	vec2 d = vec2(dir.x, -dir.z) / tile_size;
	vec2 ds = vec2(abs(d.x) < 1e-6 ? 1e-6 : d.x, abs(d.y) < 1e-6 ? 1e-6 : d.y);
	ivec2 c = ivec2(floor(o + d * t0));
	ivec2 stp = ivec2(ds.x > 0.0 ? 1 : -1, ds.y > 0.0 ? 1 : -1);
	vec2 next = (vec2(c) + step(0.0, ds) - o) / ds;
	vec2 delta = abs(1.0 / ds);
	float inside = 0.0;
	bool was_in = false;
	float ta = t0;
	t_exit = t1;
	for (int i = 0; i < 24; i++) {
		float tb = min(min(next.x, next.y), t1);
		vec4 cell = jelly_cell(c, level);
		float lo = ta, hi = tb;
		bool counted = false;
		if (cell.a > 0.5) {
			float h = cell.r * shell_top;
			jelly_clip(lo, hi, eye.y, dir.y, floor_y - 0.05, true);
			jelly_clip(lo, hi, eye.y, dir.y, floor_y + h, false);
			int bare = int(cell.b * 255.0 + 0.5);
			if (bare != 0 && hi > lo) {
				// near bare floor the shell rounds down (jelly_edge): the stretch is sampled, its share inside counted, and where its last
				// samples are outside the ray has left the jelly within this tile
				float in_count = 0.0;
				float last_in = -1.0;
				for (int k = 0; k < JELLY_EDGE_SAMPLES; k++) {
					float tk = lo + (float(k) + 0.5) / float(JELLY_EDGE_SAMPLES) * (hi - lo);
					vec3 q = eye + dir * tk;
					vec2 f = vec2(q.x, -q.z) - vec2(c) * tile_size;
					if (q.y - floor_y < h * jelly_edge(bare, f)) {
						in_count += 1.0;
						last_in = float(k);
					}
				}
				float len = (hi - lo) * in_count / float(JELLY_EDGE_SAMPLES);
				if (in_count > 0.0 && last_in < float(JELLY_EDGE_SAMPLES) - 1.0) {
					hi = lo + (last_in + 1.0) / float(JELLY_EDGE_SAMPLES) * (hi - lo);
					inside += len * (fog ? jelly_fog(0.5 * (lo + hi)) : 1.0) * (1.0 + 0.7 * cell.g);
					t_exit = hi;
					break;
				}
				if (in_count > 0.0) {
					// its last sample inside: the ray goes on in the jelly
					inside += len * (fog ? jelly_fog(0.5 * (lo + hi)) : 1.0) * (1.0 + 0.7 * cell.g);
					was_in = true;
					counted = true;
				} else {
					hi = lo;
				}
			}
		} else {
			hi = lo;
		}
		if (counted) {
			// it left over the column's top or under its floor within this tile
			if (hi < tb - 1e-3) { t_exit = hi; break; }
		} else if (hi > lo) {
			float w = fog ? (jelly_fog(lo) + 2.0 * jelly_fog(0.5 * (lo + hi)) + jelly_fog(hi)) * 0.25 : 1.0;
			inside += (hi - lo) * w * (1.0 + 0.7 * cell.g);
			was_in = true;
			// it left the jelly within this tile: over its top, under its floor or past its rounded side
			if (hi < tb - 1e-3) { t_exit = hi; break; }
		} else if (was_in) {
			t_exit = ta;
			break;
		} else if (ta > t0 + entry_slack) {
			t_exit = ta;
			break;
		}
		if (tb >= t1 || inside > limit) { break; }
		if (next.x < next.y) { next.x += delta.x; c.x += stp.x; } else { next.y += delta.y; c.y += stp.y; }
		ta = tb;
	}
	return inside;
}

void vertex() {
	v_layer = floor(UV2.x + 0.5) + blob_frame();
	v_strong = UV2.x > 95.5 ? 1.0 : 0.0;
	v_reflective = UV2.x > 191.5 ? 1.0 : 0.0;
	v_floor = MODEL_MATRIX[3].y;
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// the edge stays on the floor; above it the shell breathes slowly, slow waves run across it (two crossing, a few seconds a wave) and a
	// hit dents it
	float lift = clamp(VERTEX.y / 0.3, 0.0, 1.0);
	float wave = sin(dot(world.xz, vec2(1.1, 0.7)) + world.y * 0.9 - now * 1.2) + 0.6 * sin(dot(world.xz, vec2(-0.6, 1.3)) - now * 0.8 + 1.7);
	float push = (0.03 * sin(world.x * 1.3 + now * 0.9) * cos(world.z * 1.1 - now * 0.7) + skin_peristalsis * wave / 1.6 - skin_dent(world)) * lift;
	// next to the lining (the skirt, UV2.y 1, and the top under the ceiling's) it only gives inward: outward it would pass the lining,
	// whose depth then hides the face the view leaves the jelly through (BlobJelly.Breath, its twin)
	float room = UV2.y > 0.5 ? 0.0 : 1.0 - smoothstep(shell_top - 0.35, shell_top - 0.15, VERTEX.y);
	VERTEX += NORMAL * min(push, push * room);
	VERTEX.y *= blob_rise(CUSTOM0.x);
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_wnormal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_light = anomaly_grid_light(v_world + v_wnormal * 0.01) + anomaly_sky_light(v_world + v_wnormal * 0.01, v_wnormal);
}

void fragment() {
	vec3 eye = CAMERA_POSITION_WORLD;
	vec3 ray = v_world - eye;
	float t_hit = length(ray);
	vec3 dir = ray / t_hit;
	int level = int(round(v_floor / level_height));
	vec3 pic = skin_picture(skin_uv(UV, v_world, v_wnormal));
	float luma = skin_luma(pic);
	vec3 wn = FRONT_FACING ? v_wnormal : -v_wnormal;
	vec3 light = v_light;
	if (FRONT_FACING && luma <= vein_dark) {
		// a vein of the membrane (the picture's darkest pixels): opaque flesh
		ALBEDO = (COLOR.rgb * 0.35 + pic) * light * skin_shade(wn);
		ALPHA = 1.0;
	} else {
		float depth = texture(depth_tex, SCREEN_UV).r;
		vec4 view = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
		// nothing drawn behind (space through a window: the far plane, w 0) is far away, never a division by zero; its NaN made the
		// glow and the walk flicker there
		float t_scene = abs(view.w) < 1e-6 ? 1e4 : min(length((INV_VIEW_MATRIX * vec4(view.xyz / view.w, 1.0)).xyz - eye), 1e4);
		float absorb = gel_absorb;
		float t0 = t_hit;
		float t_exit;
		float inside;
#ifdef JELLY_INSIDE
		if (!FRONT_FACING) {
			// from inside: the jelly from the eye to where the ray leaves it, drawn by the face it leaves through; a back face further on
			// belongs to jelly that its own front face draws
			absorb = gel_absorb_inside;
			t0 = 0.0;
			float t1 = min(t_hit, t_scene);
			inside = jelly_length(eye, dir, 0.0, t1, level, true, 3.5 / absorb, t_exit);
			if (!jelly_inside_at(eye) || t_exit < t1 - entry_slack) {
				discard;
			}
		} else
#endif
		{
			inside = jelly_length(eye, dir, t_hit, min(t_scene, t_hit + 30.0), level, false, 3.5 / absorb, t_exit);
		}
		float glow = 0.0;
		float glow_y = v_floor + 0.9;
		for (int i = 0; i < min(glow_count, 16); i++) {
			vec3 at = glows[i].xyz;
			if (abs(at.y - glow_y) > 0.5) { continue; } // a core or node of another level
			// along this fragment's own stretch of jelly only: a core seen past two stretches (the near side of its dip and the far one)
			// glows in each by how near it is, not fully in both, which doubled it to a white blot that came and went as the faces did
			float s = clamp(dot(at - eye, dir), t0, max(t0, min(t_exit, t_scene) + 0.5));
			vec3 off = eye + dir * s - at;
			glow += exp(-dot(off, off) / (glow_radius * glow_radius));
		}
		float rim = 0.0;
		float wet = 0.0;
		float surface = 0.0;
		float wrinkle = 0.0;
		float pore = 0.0;
		float capillary = 0.0;
		if (FRONT_FACING) {
			// the membrane's texture near the eye: fine wrinkles running across it, pores, and tg's tile picture at twice its scale as
			// capillaries; the wrinkles tilt the normal a little, so the wet sheen breaks up on them
			float detail = 1.0 - smoothstep(detail_near, detail_far, t_hit);
			if (detail > 0.0) {
				vec3 w = v_world;
				wrinkle = detail * sin(dot(w.xz, vec2(9.0, 4.0)) + w.y * 7.0 + 2.0 * sin(dot(w.xz, vec2(-3.0, 5.0)) + w.y * 2.0 + now * 0.3));
				vec3 cellp = floor(w * 9.0);
				float h = fract(sin(dot(cellp, vec3(12.9898, 78.233, 37.719))) * 43758.5453);
				pore = detail * step(0.86, h) * (1.0 - smoothstep(0.15, 0.35, length(fract(w * 9.0) - 0.5)));
				capillary = detail * (1.0 - smoothstep(vein_dark * 0.5, vein_dark * 2.5, skin_luma(skin_picture(fract(skin_uv(UV, v_world, v_wnormal) * 2.0)))));
				wn = normalize(wn + 0.12 * wrinkle * normalize(cross(wn, vec3(0.3, 0.1, 0.9))));
			}
			rim = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 2.0);
			// a reflective blob is glossier
			wet = skin_wet(wn, v_world, eye) * (1.0 + 2.0 * v_reflective);
			surface = clamp(mix(gel_face + 0.12 * v_strong, gel_rim, rim) + 0.08 * wrinkle + 0.25 * pore + 0.3 * capillary, 0.0, 1.0);
		}
		float cloud = 1.0 - exp(-absorb * inside);
		// the body: the strain's colour lightened and greyed toward milk, glowing dully as the jelly thickens (light scattered inside it),
		// so thick jelly shows its own colour rather than going dark; a light strain is already bright, so it is greyed and lightened less
		// (else it washes out to a grey-white body)
		float strain_luma = dot(COLOR.rgb, vec3(0.2126, 0.7152, 0.0722));
		float light_strain = smoothstep(0.35, 0.8, strain_luma);
		vec3 body = mix(COLOR.rgb, vec3(strain_luma), 0.4 * (1.0 - light_strain)) * mix(1.5, 1.05, light_strain) + vec3(0.06) * (1.0 - light_strain);
		// the membrane: the strain's colour a little deeper than the body, darker in its pores and capillaries, brighter in its rim
		vec3 membrane = COLOR.rgb * (0.85 + 0.15 * wrinkle) * mix(1.0, 0.45, max(pore, capillary)) + COLOR.rgb * 0.35 * rim;
		float shade = skin_shade(wn);
		// the membrane over the milky body (front to back: its share, then the body's in what it lets through)
		float alpha = 1.0 - (1.0 - surface) * (1.0 - cloud);
		vec3 colour = (membrane * surface + body * cloud * (1.0 - surface)) / max(alpha, 1e-3) * light * shade;
		// a soft rim sheen and wet highlights on the membrane; a core or node behind shows through the murk as a coloured blur
		float g = min(glow, 1.5);
		ALBEDO = colour + (vec3(0.14) * rim + vec3(0.45) * wet) * light + mix(COLOR.rgb, vec3(1.0), 0.25) * g * glow_strength;
		ALPHA = clamp(alpha * (1.0 - 0.45 * min(g, 1.0)) + 0.3 * wet, 0.0, 1.0);
	}
}
