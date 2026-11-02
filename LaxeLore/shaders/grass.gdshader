// PROJETO: grama viva. Os tufos do mapa (texturas grass*, FieldGrass*, *pul*, *pool*) balançam com o vento
// (ondas + rajadas que variam pelo mapa) e se abrem em volta do jogador quando ele passa. A ponta mexe mais
// que a base (pela coordenada V da textura). Desenho igual ao do mapa: sem luz, cor da textura x cor de vértice
// (a luz gravada do mapa) x tom do dia.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_opaque;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 tint : source_color = vec4(1.0);
uniform bool use_vcolor = true;
uniform float alpha_cut = 0.5;

global uniform vec3 lx_player;     // pés do jogador (mundo)
global uniform vec4 lx_wind;       // xy direção, z força (m), w livre

varying float shade;

float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float h = clamp(1.0 - UV.y, 0.0, 1.0);
	h = h * h;
	float t = TIME;
	// rajadas: manchas grandes de vento que passam devagar pelo mapa
	float gust = 0.5 + 0.5 * sin(t * 0.37 + wp.x * 0.031 + wp.z * 0.027) * sin(t * 0.23 - wp.x * 0.019 + wp.z * 0.011);
	float wave = sin(t * 1.9 + dot(wp.xz, vec2(0.42, 0.31))) + 0.5 * sin(t * 3.3 + dot(wp.xz, vec2(-0.23, 0.51)));
	vec2 dir = length(lx_wind.xy) > 0.001 ? normalize(lx_wind.xy) : vec2(1.0, 0.0);
	vec2 off = dir * (wave * 0.3 + gust * 0.9) * lx_wind.z * h;
	// o jogador abre a grama em volta (até 1,3 m), só no mesmo andar
	vec2 d = wp.xz - lx_player.xz;
	float dist = length(d);
	float push = (1.0 - smoothstep(0.25, 1.3, dist)) * (1.0 - smoothstep(1.5, 2.5, abs(wp.y - lx_player.y)));
	off += (dist > 0.001 ? d / dist : vec2(0.0)) * push * 0.5 * h;
	vec3 woff = vec3(off.x, -(push * 0.3 + length(off) * 0.25) * h, off.y);
	VERTEX += inverse(mat3(MODEL_MATRIX)) * woff;
	// cada tufo um pouco mais claro ou escuro: quebra a repetição
	shade = 0.9 + 0.2 * hash(floor((MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xz * 0.7));
}

void fragment() {
	vec4 tx = texture(albedo_tex, UV);
	vec3 vc = vec3(1.0);
	if (use_vcolor) {
		vec3 c = COLOR.rgb;
		vc = mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, lessThan(c, vec3(0.04045)));
	}
	ALBEDO = tx.rgb * tint.rgb * vc * shade;
	ALPHA = tx.a * tint.a;
	ALPHA_SCISSOR_THRESHOLD = alpha_cut;
}
