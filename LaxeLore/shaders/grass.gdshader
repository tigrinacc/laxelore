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
varying float tip;

float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float h = clamp(1.0 - UV.y, 0.0, 1.0);
	tip = h;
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
	// PROJETO: perto da câmera o tufo some em pontilhado (não vira uma placa grande na frente do personagem)
	float camd = length(VERTEX);
	float near_fade = smoothstep(0.5, 1.6, camd);
	if (near_fade < 0.999 && hash(FRAGCOORD.xy) > near_fade) discard;
	vec3 vc = vec3(1.0);
	if (use_vcolor) {
		vec3 c = COLOR.rgb;
		vc = mix(pow((c + 0.055) / 1.055, vec3(2.4)), c / 12.92, lessThan(c, vec3(0.04045)));
	}
	// volume: base mais escura (sombra entre as folhas), ponta um pouco mais clara; o lado de trás da folha mais escuro
	float vol = mix(0.86, 1.08, smoothstep(0.0, 0.85, tip)) * (FRONT_FACING ? 1.0 : 0.92);
	// a parte transparente da textura é preta: na borda da folha a cor vem misturada com preto (contorno escuro de
	// recorte). Desfaz a mistura pela opacidade.
	tx.rgb = tx.a < 0.98 ? min(tx.rgb / sqrt(max(tx.a, 0.45)), vec3(1.0)) : tx.rgb;
	ALBEDO = tx.rgb * tint.rgb * vc * shade * vol;
	ALPHA = tx.a * tint.a;
	ALPHA_SCISSOR_THRESHOLD = alpha_cut;
	// borda da folha suavizada (com MSAA vira alpha-to-coverage)
	ALPHA_ANTIALIASING_EDGE = 0.25;
	ALPHA_TEXTURE_COORDINATE = UV * vec2(textureSize(albedo_tex, 0));
}
