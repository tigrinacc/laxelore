// PROJETO: brilho do refino. Uma segunda passada por cima da arma inteira, no formato dela: a malha cresce um
// pouco pela normal, soma a cor do refino (mais forte nas bordas) e pulsa: acende rápido e apaga devagar, em ciclo.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec3 glow_color : source_color = vec3(0.6, 0.2, 1.0);
uniform float strength = 1.0;          // cresce com o nível do refino
uniform float grow = 0.012;            // metros (em espaço do mundo)
uniform float period = 2.4;            // segundos por ciclo
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform bool use_alpha = false;        // armas com partes recortadas (alfa da textura)

varying float rim_w;

void vertex() {
	float s = length(MODEL_MATRIX[0].xyz);
	VERTEX += NORMAL * grow / max(s, 0.0001);
}

void fragment() {
	if (use_alpha && texture(albedo_tex, UV).a < 0.4) discard;
	float ph = fract(TIME / period + 0.17 * strength);
	// acende em 12% do ciclo e apaga devagar no resto
	float pulse = ph < 0.12 ? smoothstep(0.0, 1.0, ph / 0.12) : exp(-(ph - 0.12) * 3.2);
	float rim = 1.0 - abs(dot(normalize(NORMAL), normalize(VIEW)));
	rim = pow(rim, 1.6);
	float k = strength * (0.18 + 0.82 * pulse) * (0.35 + 1.25 * rim);
	ALBEDO = glow_color * k;
}
