// PROJETO: brilho do refino (halo). Segunda passada por cima da peça, no formato dela: a malha cresce um pouco
// pela normal e soma a cor do refino só nas bordas (contorno), sem cobrir a peça. Respira devagar (seno suave).
shader_type spatial;
render_mode unshaded, blend_add, cull_back, depth_draw_never, shadows_disabled;

uniform vec3 glow_color : source_color = vec3(0.6, 0.2, 1.0);
uniform float strength = 1.0;          // cresce com o nível do refino
uniform float grow = 0.012;            // metros (em espaço do mundo)
uniform float period = 3.2;            // segundos por ciclo
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform bool use_alpha = false;        // armas com partes recortadas (alfa da textura)

void vertex() {
	float s = length(MODEL_MATRIX[0].xyz);
	VERTEX += NORMAL * grow / max(s, 0.0001);
}

void fragment() {
	if (use_alpha && texture(albedo_tex, UV).a < 0.4) discard;
	// respiração: sobe e desce em seno, com um patamar mínimo (nunca apaga de vez nem pisca)
	float w = 0.5 - 0.5 * cos(6.28318 * TIME / period + strength);
	float pulse = 0.35 + 0.65 * w * w * (3.0 - 2.0 * w);
	float rim = 1.0 - abs(dot(normalize(NORMAL), normalize(VIEW)));
	rim = smoothstep(0.15, 1.0, rim);
	ALBEDO = glow_color * (1.0 * strength * pulse * rim * rim);
}
