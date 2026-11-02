// PROJETO: pano das peças de classe (capa do Knight). Frente com a textura pintada; o avesso com o forro
// (cor própria, com as mesmas dobras); a borda dourada aparece dos dois lados; a barra recortada usa o alfa (recorte).
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D tex : source_color, filter_linear_mipmap, repeat_disable;
uniform vec4 lining : source_color = vec4(0.12, 0.1, 0.2, 1.0);
uniform bool flip = false;
uniform float sheen = 0.0;

// "física" leve sem simulação: a barra ondula (mais correndo) e recebe o deslocamento da mola do CapeMotion
// (para trás ao andar, balança ao parar/virar) — só embaixo; em cima fica presa, não tem como enroscar
uniform float sway = 0.022;
uniform vec3 swing = vec3(0.0);
uniform vec3 lift = vec3(0.0);
uniform float move = 0.0;
void vertex() {
	float k = UV.y * UV.y;
	float k2 = pow(UV.y, 1.4);
	float wave = sin(TIME * (1.6 + move * 3.0) + UV.y * 3.5 + UV.x * 1.5) * 0.7 + sin(TIME * (2.7 + move * 4.0) + UV.x * 4.0) * 0.3;
	VERTEX += NORMAL * wave * sway * (1.0 + move * 1.8) * k;
	VERTEX += (swing + lift) * k2;
}

void fragment() {
	vec4 t = texture(tex, UV);
	bool outer = FRONT_FACING != flip;
	// a borda (canal alfa ~0.6..0.95 marca o dourado) vale para os dois lados
	bool trim = t.a > 0.55 && t.a < 0.97;
	float lum = dot(t.rgb, vec3(0.333));
	vec3 c = outer || trim ? t.rgb : lining.rgb * (0.65 + 0.9 * lum);
	ALBEDO = c;
	ROUGHNESS = 1.0;
	SPECULAR = 0.15;
	RIM = sheen;
	RIM_TINT = 0.6;
	ALPHA = t.a > 0.05 ? 1.0 : 0.0;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
}
