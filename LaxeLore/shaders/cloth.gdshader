// PROJETO: pano das peças de classe (capa do Knight). Frente com a textura pintada; o avesso com o forro
// (cor própria, com as mesmas dobras); a borda dourada aparece dos dois lados; a barra recortada usa o alfa (recorte).
shader_type spatial;
render_mode cull_disabled;

uniform sampler2D tex : source_color, filter_linear_mipmap, repeat_disable;
uniform vec4 lining : source_color = vec4(0.12, 0.1, 0.2, 1.0);
uniform bool flip = false;
uniform float sheen = 0.0;

// balanço leve sem física: a barra ondula devagar (mais embaixo, nada em cima), não tem como enroscar
uniform float sway = 0.018;
void vertex() {
	float k = UV.y * UV.y;
	float wind = 1.0;
	float wave = sin(TIME * 1.6 + UV.y * 3.0 + UV.x * 1.5) * 0.7 + sin(TIME * 2.7 + UV.x * 4.0) * 0.3;
	VERTEX += NORMAL * wave * sway * wind * k;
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
