// PROJETO: primeira camada do brilho do refino: pinta a arma com a cor do nível (mistura), pulsando junto com o brilho.
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled;

uniform vec3 glow_color : source_color = vec3(0.6, 0.2, 1.0);
uniform float strength = 1.0;
uniform float period = 2.4;
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform bool use_alpha = false;

void vertex() {
	float s = length(MODEL_MATRIX[0].xyz);
	VERTEX += NORMAL * 0.0015 / max(s, 0.0001);
}

void fragment() {
	if (use_alpha && texture(albedo_tex, UV).a < 0.4) discard;
	float ph = fract(TIME / period + 0.17 * strength);
	float pulse = ph < 0.12 ? smoothstep(0.0, 1.0, ph / 0.12) : exp(-(ph - 0.12) * 3.2);
	ALBEDO = glow_color;
	ALPHA = clamp((0.22 + 0.5 * pulse) * (0.55 + 0.25 * strength), 0.0, 0.92);
}
