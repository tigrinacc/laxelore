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

vec3 to_srgb(vec3 c) { return pow(max(c, vec3(0.0)), vec3(1.0 / 2.2)); }
vec3 to_lin(vec3 c) { return pow(max(c, vec3(0.0)), vec3(2.2)); }

void fragment() {
	vec4 tx = texture(albedo_tex, UV);
	// as contas de cor são feitas como a gente enxerga (sRGB); a textura e as cores chegam lineares
	vec3 src = to_srgb(tx.rgb);
	vec3 pm = to_srgb(c_main), pd = to_srgb(c_dark), pt = to_srgb(c_trim), pa = to_srgb(c_accent);
	vec3 hsv = rgb2hsv(src);
	float h = hsv.x * 360.0, s = hsv.y, v = hsv.z;
	vec3 col = src;
	bool skin = h > 6.0 && h < 42.0 && s > 0.15 && s < 0.58 && v > 0.42;
	bool gold = h >= 36.0 && h <= 56.0 && s > 0.5 && v > 0.4;
	if (skin) {
		col = src;
	} else if (gold) {
		col = shade(pt, v, max(pt.r, max(pt.g, pt.b)));
	} else if (s >= 0.14) {
		vec3 t = v < 0.32 ? pd : (s > 0.8 && v > 0.82 ? pa : pm);
		// mantém a claridade do pixel original (nunca escurece mais que a textura)
		float tv = max(t.r, max(t.g, t.b));
		col = shade(t, v, tv);
		if (v < 0.32) col = mix(col, t, 0.35);
	} else {
		// metal e tecido claro: quase como era, puxado de leve para a cor principal
		col = mix(src, src * normalize(pm + 0.25) * 1.73, metal_tint);
	}
	ALBEDO = to_lin(col) * level_tint;
	ALPHA = tx.a;
	ALPHA_SCISSOR_THRESHOLD = alpha_cut;
	ROUGHNESS = 1.0;
	SPECULAR = 0.15;
}
