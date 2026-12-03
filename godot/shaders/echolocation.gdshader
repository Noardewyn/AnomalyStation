// DV900: the psyker's echolocation in first person (Render/EcholocationPass.cs, Shared/Play/EchoView.cs). tg turns the game planes black
// with white outlines over its echo fullscreen; here a quad over the whole view, drawn last, paints the fullscreen's dark picture with
// its drifting echo particles, and over it the edges of the surfaces whose tile the echo reaches (a tile's echo, 0 to 1, from the
// echo window: tg's image times), found as outline.gdshader finds them (the depth's second difference and the normals). A flat run of
// floor or wall has no edge of its own, so the seams between its tiles are drawn too, paler: a wall reads as its tiles between its top
// and its foot, and an open floor shows each tile's echo fading in and out. The door and danger marks (tg's echolocate.dmi) are drawn on
// their tiles: the door's on the tile's surfaces, the danger's flat at the level's floor height (a hole has no floor to draw on).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, blend_mix, fog_disabled, shadows_disabled;

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;
uniform sampler2D normal_tex : hint_normal_roughness_texture, filter_nearest;
// the echo window: a texel a tile, red its echo, green its danger mark, blue its door mark (EchoView.Fill)
uniform sampler2D echoes : filter_nearest, repeat_disable;
uniform vec2 echo_origin = vec2(0.0);
uniform float echo_window = 32.0;
uniform float tile_size = 2.0;
uniform float floor_y = 0.0;
uniform float level_height = 3.0;
uniform float width = 1.0;
uniform vec4 line_colour : source_color = vec4(1.0);
// how bright the seams between the tiles of a flat surface are, against the edges' 1
uniform float seam_strength = 0.45;
// the echo fullscreen's picture (tg's "echo" or "echopsyker"), stretched over the view
uniform sampler2D backdrop : source_color, hint_default_black, filter_linear, repeat_disable;
uniform vec4 backdrop_tint : source_color = vec4(0.0, 0.0, 0.0, 1.0);
uniform bool has_backdrop = false;
uniform sampler2D danger_mark : source_color, hint_default_transparent, filter_nearest, repeat_disable;
uniform sampler2D door_mark : source_color, hint_default_transparent, filter_nearest, repeat_disable;
// the echo particles: xy their middle (a share of the view from its top left), z their alpha, w their turn (radians); their look's
// x is the icon state (0 to 2: tg's echo1, echo2, echo3), y their size as a share of the view's height
uniform int particle_count = 0;
uniform vec4 particles[16];
uniform vec4 particle_looks[16];
uniform sampler2D particle_0 : source_color, hint_default_transparent, filter_nearest, repeat_disable;
uniform sampler2D particle_1 : source_color, hint_default_transparent, filter_nearest, repeat_disable;
uniform sampler2D particle_2 : source_color, hint_default_transparent, filter_nearest, repeat_disable;

void vertex() {
    POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

vec3 view_at(vec2 uv, mat4 inv_projection) {
    vec4 view = inv_projection * vec4(uv * 2.0 - 1.0, texture(depth_tex, uv).r, 1.0);
    return view.xyz / view.w;
}

vec3 normal_at(vec2 uv) {
    return texture(normal_tex, uv).xyz * 2.0 - 1.0;
}

// the screen textures wrap at the view's borders: a neighbour past them is not looked at (it would be the other side's surface)
bool on_screen(vec2 uv) {
    return uv.x >= 0.0 && uv.y >= 0.0 && uv.x <= 1.0 && uv.y <= 1.0;
}

// the tile a world point is on, as a pair of world tile indices (x east, y north)
vec2 tile_of(vec3 world) {
    return vec2(floor(world.x / tile_size), floor(-world.z / tile_size));
}

// the window's texel of the tile under a world point (TileSpace: tile x spans world x from (x - 1) to x tiles, tile y world z from -y to -(y - 1))
vec4 echo_of(vec3 world) {
    vec2 tile = vec2(floor(world.x / tile_size) + 1.0, floor(-world.z / tile_size) + 1.0) - echo_origin;
    if (tile.x < 0.0 || tile.y < 0.0 || tile.x >= echo_window || tile.y >= echo_window
        || world.y < floor_y - 0.1 || world.y > floor_y + level_height + 0.1) {
        return vec4(0.0);
    }
    return texture(echoes, (tile + 0.5) / echo_window);
}

float mark_of(sampler2D mark, vec2 uv) {
    vec4 c = texture(mark, clamp(uv, 0.0, 1.0));
    return c.a * dot(c.rgb, vec3(0.3333));
}

vec4 particle_of(int index, vec2 local) {
    if (index == 0) return texture(particle_0, local);
    if (index == 1) return texture(particle_1, local);
    return texture(particle_2, local);
}

void fragment() {
    vec2 uv = SCREEN_UV;
    float aspect = VIEWPORT_SIZE.x / VIEWPORT_SIZE.y;
    // the black behind it all: the fullscreen's own picture and its particles
    vec3 colour = has_backdrop ? texture(backdrop, uv).rgb : backdrop_tint.rgb;
    for (int i = 0; i < particle_count; i++) {
        vec4 p = particles[i];
        vec4 look = particle_looks[i];
        vec2 d = (uv - p.xy) * vec2(aspect, 1.0) / max(look.y, 0.0001);
        float co = cos(p.w), si = sin(p.w);
        vec2 local = vec2(co * d.x + si * d.y, -si * d.x + co * d.y) + 0.5;
        if (local.x < 0.0 || local.y < 0.0 || local.x > 1.0 || local.y > 1.0) {
            continue;
        }
        vec4 sprite = particle_of(int(look.x + 0.5), local);
        colour = mix(colour, sprite.rgb, sprite.a * p.z);
    }

    // the surface under the pixel and its echo (none for a far pixel: the sky, space; Godot's depth is reversed, 0 is the far plane)
    float raw = texture(depth_tex, uv).r;
    bool is_far = raw <= 0.000001;
    vec3 view = view_at(uv, INV_PROJECTION_MATRIX);
    vec3 world = (INV_VIEW_MATRIX * vec4(view, 1.0)).xyz;
    float c = -view.z;
    vec3 n = normal_at(uv);
    vec3 wn = (INV_VIEW_MATRIX * vec4(n, 0.0)).xyz;
    // the point a little into its own surface: a wall's face takes the wall's tile, not the floor's it borders
    vec4 echo = is_far ? vec4(0.0) : echo_of(world - wn * 0.02);
    if (echo.r > 0.0) {
        vec2 px = width * max(1.0, VIEWPORT_SIZE.y / 1080.0) / VIEWPORT_SIZE;
        vec2 ox = vec2(px.x, 0.0), oy = vec2(0.0, px.y);
        // creases and silhouettes: the depth's second difference across the pixel, along each axis whose both neighbours are in view
        float crease = 0.0;
        if (on_screen(uv - ox) && on_screen(uv + ox)) {
            crease += abs(-view_at(uv - ox, INV_PROJECTION_MATRIX).z - view_at(uv + ox, INV_PROJECTION_MATRIX).z - 2.0 * c);
        }
        if (on_screen(uv - oy) && on_screen(uv + oy)) {
            crease += abs(-view_at(uv - oy, INV_PROJECTION_MATRIX).z - view_at(uv + oy, INV_PROJECTION_MATRIX).z - 2.0 * c);
        }
        float edge = smoothstep(0.03, 0.09, crease / max(c, 0.001));
        // corners: the normals' bend to the neighbours in view
        float least = 1.0;
        if (on_screen(uv - ox)) { least = min(least, dot(n, normal_at(uv - ox))); }
        if (on_screen(uv + ox)) { least = min(least, dot(n, normal_at(uv + ox))); }
        if (on_screen(uv - oy)) { least = min(least, dot(n, normal_at(uv - oy))); }
        if (on_screen(uv + oy)) { least = min(least, dot(n, normal_at(uv + oy))); }
        edge = max(edge, smoothstep(0.25, 0.6, 1.0 - least));
        // the seams between the tiles of a floor (both ways) or of a wall's face (along it; none across its height), drawn on each pixel
        // whose neighbour is on another tile of the same surface, by its own tile's echo: the last echoed tile's outer seam shows too
        if (wn.y > 0.7 || abs(wn.y) < 0.3) {
            vec2 along = wn.y > 0.7 ? vec2(1.0) : (abs(wn.x) > abs(wn.z) ? vec2(0.0, 1.0) : vec2(1.0, 0.0));
            vec2 here = tile_of(world - wn * 0.02);
            float seam = 0.0;
            for (int k = 0; k < 4; k++) {
                vec2 next = uv + (k == 0 ? ox : (k == 1 ? -ox : (k == 2 ? oy : -oy)));
                if (!on_screen(next) || texture(depth_tex, next).r <= 0.000001) {
                    continue;
                }
                vec3 other = (INV_VIEW_MATRIX * vec4(view_at(next, INV_PROJECTION_MATRIX), 1.0)).xyz;
                vec2 differs = step(0.5, abs(tile_of(other - wn * 0.02) - here)) * along;
                if (dot(normal_at(next), n) > 0.9 && differs.x + differs.y > 0.0) {
                    seam = 1.0;
                }
            }
            edge = max(edge, seam * seam_strength);
        }
        // the door's mark on the door tile's surfaces: across a wall face by its height, on a floor by the tile
        if (echo.b > 0.0) {
            vec2 across = abs(wn.y) > 0.7 ? vec2(fract(world.x / tile_size), fract(world.z / tile_size))
                : vec2(abs(wn.x) > abs(wn.z) ? fract(-world.z / tile_size) : fract(world.x / tile_size),
                    1.0 - clamp((world.y - floor_y) / level_height, 0.0, 1.0));
            edge = max(edge, mark_of(door_mark, across));
        }
        colour = mix(colour, line_colour.rgb, clamp(edge, 0.0, 1.0) * echo.r * line_colour.a);
    }

    // the danger's mark, flat at the floor's height where the view ray crosses it before the surface (a space tile, a chasm, lava)
    vec4 toward = INV_PROJECTION_MATRIX * vec4(uv * 2.0 - 1.0, 1.0, 1.0);
    vec3 dir = normalize((INV_VIEW_MATRIX * vec4(normalize(toward.xyz / toward.w), 0.0)).xyz);
    vec3 eye = INV_VIEW_MATRIX[3].xyz;
    float surface = is_far ? 1e9 : length(view);
    if (dir.y < -0.0001 && eye.y > floor_y) {
        float t = (floor_y + 0.02 - eye.y) / dir.y;
        if (t <= surface + 0.01) {
            vec3 hit = eye + dir * t;
            vec4 under = echo_of(hit);
            if (under.g > 0.0) {
                vec2 across = vec2(fract(hit.x / tile_size), fract(hit.z / tile_size));
                colour = mix(colour, line_colour.rgb, mark_of(danger_mark, across) * under.g * line_colour.a);
            }
        }
    }
    ALBEDO = colour;
    ALPHA = 1.0;
}
