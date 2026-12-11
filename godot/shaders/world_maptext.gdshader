// Gaps W1 (protocol version 74): BYOND's maptext on a world atom (Render/WorldMaptext.cs). The text box is drawn once into a texture; this quad covers the
// part of the box that can show (the box, or its alpha mask's bounds: Shared/Maptext/WorldMaptextPlacement.cs) and samples the box moved right by
// `shift` pixels (its animated maptext_x: tg's status display scrolls its long lines), clipped to the box. Unlit, as a screen's glowing text.
// On a moving thing's picture card (Render/Billboard.cs) it follows the card: the same turn to the eye, tilt, sway and place in its tile's
// draw order, from the card's own instance values.
shader_type spatial;
render_mode cull_back, unshaded, depth_draw_opaque, shadows_disabled;
#include "res://shaders/depth_order.gdshaderinc"

uniform sampler2D text : source_color, filter_nearest, repeat_disable;
// the quad's top left in box pixels (y down from the box's top), and its size in pixels
uniform vec4 region;
// the box's size in pixels
uniform vec2 box;
uniform float shift = 0.0;
// turned to the camera about the vertical axis with the picture it is on (a billboard's: picture_billboard_ontop.gdshader)
uniform bool billboard = false;
// on a picture card: picture_billboard.gdshader's turn, with the card's instance values (Billboard.AddText)
uniform bool card = false;
instance uniform bool face_eye = false;
instance uniform bool lie_flat = false;
instance uniform float depth_rank = 0.0;
instance uniform bool depth_snap = false;
instance uniform float sway = 0.0;
instance uniform bool face_back = false;

void vertex() {
	if (card) {
		VERTEX.xy = mat2(vec2(cos(sway), sin(sway)), vec2(-sin(sway), cos(sway))) * VERTEX.xy;
		vec3 right = normalize(vec3(MAIN_CAM_INV_VIEW_MATRIX[0].x, 0.0, MAIN_CAM_INV_VIEW_MATRIX[0].z));
		vec3 up = face_eye ? cross(MAIN_CAM_INV_VIEW_MATRIX[2].xyz, right) : vec3(0.0, 1.0, 0.0);
		up = normalize(vec3(up.x, max(up.y, 0.0), up.z));
		if (face_back) {
			right = -right;
		}
		vec3 back = cross(right, up);
		if (lie_flat) {
			right = vec3(1.0, 0.0, 0.0);
			up = vec3(0.0, 0.0, -1.0);
			back = vec3(0.0, 1.0, 0.0);
		}
		MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(right, 0.0), vec4(up, 0.0), vec4(back, 0.0), MODEL_MATRIX[3]);
		MODELVIEW_MATRIX = depth_ordered(MODELVIEW_MATRIX, VIEW_MATRIX, PROJECTION_MATRIX, MODEL_MATRIX[3].xyz, depth_snap, depth_rank);
	} else if (billboard) {
		vec3 right = normalize(vec3(MAIN_CAM_INV_VIEW_MATRIX[0].x, 0.0, MAIN_CAM_INV_VIEW_MATRIX[0].z));
		vec3 up = vec3(0.0, 1.0, 0.0);
		vec3 back = cross(right, up);
		MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(right * length(MODEL_MATRIX[0].xyz), 0.0), vec4(up * length(MODEL_MATRIX[1].xyz), 0.0), vec4(back, 0.0), MODEL_MATRIX[3]);
	}
}

void fragment() {
	vec2 px = region.xy + UV * region.zw;
	px.x -= shift;
	if (px.x < 0.0 || px.y < 0.0 || px.x >= box.x || px.y >= box.y) {
		discard;
	}
	vec4 c = texture(text, px / box);
	if (c.a < 0.5) {
		discard;
	}
	ALBEDO = c.rgb;
}
