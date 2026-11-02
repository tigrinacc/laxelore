// PROJETO: cor da armadura pela classe de quem equipa. Recolore a textura original por faixas, mantendo o
// desenho (a claridade de cada pixel): pele fica como está; dourado vira a cor de acabamento; cores fortes
// escuras viram a cor escura, as médias a principal e as muito vivas o destaque; cinzas e brancos (metal,
// tecido claro) ganham só um toque da cor principal.
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 c_main : source_color = vec3(0.8, 0.1, 0.1);
uniform vec3 c_dark : source_color = vec3(0.1, 0.08, 0.08);
uniform vec3 c_trim : source_color = vec3(0.95, 0.72, 0.2);
uniform vec3 c_accent : source_color = vec3(1.0, 0.35, 0.15);
uniform vec3 level_tint : source_color = vec3(1.0);
uniform float metal_tint = 0.18;
uniform float alpha_cut = 0.5;

vec3 rgb2hsv(vec3 c) {
	vec4 K = vec4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
	vec4 p = mix(vec4(c.bg, K.wz), vec4(c.gb, K.xy), step(c.b, c.g));
	vec4 q = mix(vec4(p.xyw, c.r), vec4(c.r, p.yzx), step(p.x, c.r));
	float d = q.x - min(q.w, q.y);
	return vec3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-10)), d / (q.x + 1e-10), q.x);
}

// cor da paleta com a claridade do pixel original (o desenho continua)
vec3 shade(vec3 target, float v, float ref) {
	return clamp(target * (v / max(ref, 0.05)), 0.0, 1.0);
}

void fragment() {
	vec4 tx = texture(albedo_tex, UV);
	vec3 hsv = rgb2hsv(tx.rgb);
	float h = hsv.x * 360.0, s = hsv.y, v = hsv.z;
	vec3 col = tx.rgb;
	bool skin = h > 6.0 && h < 42.0 && s > 0.15 && s < 0.58 && v > 0.42;
	bool gold = h >= 36.0 && h <= 62.0 && s > 0.45 && v > 0.35;
	if (skin) {
		col = tx.rgb;
	} else if (gold) {
		col = shade(c_trim, v, 0.85);
	} else if (s >= 0.22) {
		vec3 t = v < 0.38 ? c_dark : (s > 0.8 && v > 0.82 ? c_accent : c_main);
		float ref = v < 0.38 ? 0.3 : 0.7;
		col = mix(shade(t, v, ref), t * v, 0.25);
	} else {
		// metal e tecido claro: quase como era, puxado de leve para a cor principal
		col = mix(tx.rgb, tx.rgb * mix(vec3(1.0), c_main * 1.6, metal_tint), 1.0);
	}
	ALBEDO = col * level_tint;
	ALPHA = tx.a;
	ALPHA_SCISSOR_THRESHOLD = alpha_cut;
	ROUGHNESS = 1.0;
	SPECULAR = 0.15;
}
