// PROJETO: véus transparentes da Priest. Degradê de transparência (mais denso em cima), dobras, bordado dourado
// opaco na barra e um brilho furta-cor nas bordas de luz (de lado).
shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

uniform sampler2D tex : source_color, filter_linear_mipmap, repeat_disable;
uniform vec4 inner : source_color = vec4(0.9, 0.8, 1.0, 1.0);
uniform vec4 shimmer_a : source_color = vec4(1.0, 0.75, 0.95, 1.0);
uniform vec4 shimmer_b : source_color = vec4(0.65, 0.85, 1.0, 1.0);
uniform float alpha_mult = 1.0;
uniform float glow = 0.0;

// balanço leve sem física: a barra ondula devagar (mais embaixo, nada em cima), não tem como enroscar
uniform float sway = 0.03;
void vertex() {
	float k = UV.y * UV.y;
	float wind = 1.0;
	float wave = sin(TIME * 1.6 + UV.y * 3.0 + UV.x * 1.5) * 0.7 + sin(TIME * 2.7 + UV.x * 4.0) * 0.3;
	VERTEX += NORMAL * wave * sway * wind * k;
}

void fragment() {
	vec4 t = texture(tex, UV);
	bool trim = t.a > 0.9;
	vec3 c = FRONT_FACING ? t.rgb : mix(t.rgb, inner.rgb, trim ? 0.0 : 0.35);
	float fres = pow(1.0 - clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0), 2.5);
	vec3 irid = mix(shimmer_a.rgb, shimmer_b.rgb, 0.5 + 0.5 * sin(UV.y * 9.0 + UV.x * 5.0 + TIME * 0.8));
	ALBEDO = c;
	ROUGHNESS = 1.0;
	SPECULAR = 0.15;
	EMISSION = c * glow + irid * fres * 0.0;
	ALPHA = clamp((trim ? 1.0 : t.a * alpha_mult) + fres * 0.1, 0.0, 1.0);
}
