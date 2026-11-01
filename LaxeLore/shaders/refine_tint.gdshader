// PROJETO: primeira camada do refino: tinge de leve as partes claras da peça com a cor do nível (soma, guiada
// pelo brilho da própria textura), para os detalhes continuarem visíveis. Respira junto com o halo.
shader_type spatial;
render_mode unshaded, blend_add, cull_back, depth_draw_never, shadows_disabled;

uniform vec3 glow_color : source_color = vec3(0.6, 0.2, 1.0);
uniform float strength = 1.0;
uniform float period = 3.2;
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform bool use_alpha = false;
uniform bool has_tex = false;

void vertex() {
	float s = length(MODEL_MATRIX[0].xyz);
	VERTEX += NORMAL * 0.0015 / max(s, 0.0001);
}

void fragment() {
	vec4 t = has_tex ? texture(albedo_tex, UV) : vec4(0.6);
	if (use_alpha && t.a < 0.4) discard;
	float w = 0.5 - 0.5 * cos(6.28318 * TIME / period + strength);
	float pulse = 0.4 + 0.6 * w * w * (3.0 - 2.0 * w);
	float lum = dot(t.rgb, vec3(0.3, 0.59, 0.11));
	// as partes claras (metal, lâmina) pegam mais cor; as escuras quase nada
	float k = smoothstep(0.15, 0.85, lum) * 0.34 * strength * pulse;
	ALBEDO = glow_color * k;
}
