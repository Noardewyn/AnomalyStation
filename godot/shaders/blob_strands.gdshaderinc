// The blob strands' shared body (DV916): blob_strands.gdshader draws the tubes near the eye, blob_strands_far.gdshader (BLOB_FAR) the
// ribbons of the far blocks (BlobCarpet.RibbonMesh), with the same motion.
#include "res://shaders/blob_carpet.gdshaderinc"

uniform float tile_size = 2.0;
uniform float contain = 0.25; // how far (metres) a tip may lean past its tile's sides
instance uniform float born_epoch = 0.0; // the layer clock when the block was built (seconds): the instances' growth times count from it
varying vec3 v_light;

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
	vec2 offset = vec2(cos(INSTANCE_CUSTOM.z), sin(INSTANCE_CUSTOM.z)) * INSTANCE_CUSTOM.y;
	// the swarm: a slow field over the world, so neighbouring strands move together and slide past each other
	vec2 cell = root.xz / swarm_scale;
	float t = now * swarm_speed;
	offset += vec2(sin(cell.x + t) * cos(cell.y * 1.3 - t * 0.7), sin(cell.y + t * 1.1) * cos(cell.x * 1.2 + t * 0.9)) * swarm_amplitude;
	float speed = wave_speed * (0.7 + 0.6 * fract(phase * 0.618));
	// waves running up the strand, its own phase and speed
	offset += vec2(sin(up * 5.0 - now * speed + phase), cos(up * 4.0 - now * speed * 0.8 + phase * 1.7)) * wave_amplitude;
	offset += vec2(sin(cell.y * 2.3 + t * 1.7), cos(cell.x * 2.1 - t * 1.9)) * swarm_amplitude * 0.4;
	if (length(root - CAMERA_POSITION_WORLD) < detail_distance) {
		// a hit: the strands round it recoil away and ripple back as it fades
		for (int i = 0; i < 8; i++) {
			float age = now - impacts[i].w;
			if (age < 0.0 || age > hit_seconds) { continue; }
			vec2 away = root.xz - impacts[i].xz;
			float d = length(away);
			if (d > hit_radius) { continue; }
			offset += away / max(d, 0.05) * (1.0 - d / hit_radius) * exp(-age * 4.0 / hit_seconds) * cos(age * 14.0) * hit_strength;
		}
		// a living mob near it: the strands reach toward it
		for (int i = 0; i < 4; i++) {
			if (mobs[i].w < 0.5) { continue; }
			vec2 toward = mobs[i].xz - root.xz;
			float d = length(toward);
			if (d > sense_radius || d < 0.05) { continue; }
			offset += toward / d * (1.0 - d / sense_radius) * sense_lean;
		}
	}
	// the strand's axis at this height, kept so its surface stays within `contain` of the tile (x grows east, z south; a tile spans
	// tile_size from a multiple): the axis keeps the strand's radius here (Tendril.RadiusAt; the instance's x scale is its root radius)
	// further in. The C# twin is CarpetMotion.ContainAxis.
	float radius = length(MODEL_MATRIX[0].xyz) * sqrt(max(1.0 - up * up * up, 0.0));
	vec2 tile_min = floor(root.xz / tile_size) * tile_size;
	vec2 axis = clamp(root.xz + offset * bend, tile_min - (contain - radius), tile_min + tile_size + (contain - radius));
	VERTEX.xz += axis - root.xz;
#ifdef BLOB_FAR
	// turned about the strand to face the eye, and shaded as the round strand it stands for: the normal swings from facing the eye to
	// the side at the edges
	vec2 view = normalize(VERTEX.xz - CAMERA_POSITION_WORLD.xz + vec2(1e-4, 0.0));
	vec2 side = vec2(-view.y, view.x);
	VERTEX.xz += side * half_width;
	NORMAL = normalize(vec3(-view.x, 0.0, -view.y) + vec3(side.x, 0.0, side.y) * sign(half_width) * 0.9);
#endif
	float floor_y = NODE_POSITION_WORLD.y;
	// the growth time is seconds from the block's build (BlobCarpetLayer.StrandBuffer): small, so a half float keeps it exact
	VERTEX.y = floor_y + (VERTEX.y - floor_y) * blob_rise(born_epoch + INSTANCE_CUSTOM.w);
	// the floors' lighting (the light grid, the sky, the sun's share) reckoned per vertex, not per pixel: a strand is thin and spans one tile,
	// whose grid light is a smooth blend, and the strands cover much of the screen many times over
	vec3 wn = normalize(NORMAL);
	vec3 p = VERTEX + wn * 0.01;
	v_light = anomaly_grid_light(p) + anomaly_sky_light(p, wn);
	anomaly_sun_share = anomaly_sun_share_at(p, wn, length(VERTEX - CAMERA_POSITION_WORLD));
}

void fragment() {
	vec3 albedo = blob_albedo(UV, COLOR.rgb);
	ALBEDO = albedo;
	ROUGHNESS = 0.7;
	EMISSION = albedo * v_light;
}
