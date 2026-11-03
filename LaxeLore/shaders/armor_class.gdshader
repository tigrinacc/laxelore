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
uniform bool gold_is_main = false;
// detalhes próprios de cada classe (data/class_colors.json, "style")
uniform vec3 rim_color : source_color = vec3(1.0);
uniform float rim_strength = 0.0;   // contorno de luz (Knight: ciano gelo; Priest: luz suave)
uniform float metal_amount = 0.0;   // metal e dourado viram metal de verdade (brilho que muda com a luz)
uniform float sheen = 0.0;          // a cor principal puxa para o destaque de lado (Blade Runner: roxo → magenta)
uniform float gem_glow = 0.0;       // pontos muito vivos acendem e respiram (pedras)
uniform float dark_metal = 0.0;     // metal claro vira aço escuro (Fighter)
uniform float pastel = 0.0;         // clareia a cor principal (Priest)   // peça quase toda amarela (as iniciais): o amarelo vira a cor principal
uniform float shade_mult = 1.0;
// detalhamento (Blade Runner): mais contraste do desenho original (sombreado), relevos claros viram metal polido
// (prateado, com reflexo de lado), cavidades mais escuras e os detalhes saturados puxam para a cor de destaque
uniform float detail = 0.0;
// partes claras/neutras (tecido branco, cinza) viram um tom escuro da cor da classe (Fighter: carmesim escuro)
uniform float neutral_amt = 0.0;
uniform float neutral_dark = 0.6;     // escurece a armadura toda (Blade Runner: mais fechado, gótico)
uniform float skin_mail = 0.0;      // a pele pintada na armadura vira cota de malha cinza escura (Blade Runner)
// desgaste (PROJETO): granulado fino do metal, arranhões finos e bordas mais gastas/escuras nas cavidades
uniform float wear = 0.0;
// tecnológico (Mechanician): trilhas de circuito gravadas na textura, com um brilho fraco que pulsa
uniform float tech = 0.0;
uniform vec3 tech_color : source_color = vec3(0.35, 1.0, 0.7);
uniform float alpha_cut = 0.5;
// classes sem cor própria (Ranger, Atalanta, Magician): só o tom do nível, multiplicado na armadura; a pele fica como
// no original (antes o tom pintava o corpo todo e a pele ficava amarela, verde, vermelha...)
uniform bool tint_only = false;
// partes claras/cinzas (tecido, metal liso) ganham uma segunda cor (Atalanta: painéis roxos entre o oliva e o dourado)
uniform vec3 c_second : source_color = vec3(0.5, 0.2, 0.5);
uniform float second_amt = 0.0;
// escamas de dragão em relevo no tecido (Magician): escamas sobrepostas com sombra na borda e brilho no centro,
// veios de brasa entre elas nas partes escuras; de longe vira um cinza liso
uniform float scales = 0.0;
uniform bool strict_skin = false;
uniform float skin_smin = 0.1;    // strict_skin: pele tem pelo menos essa saturação
uniform float skin_hmax = 35.0;   // strict_skin: e matiz até esse valor
// emblema pintado à mão por cima da cor da classe (cor final, sRGB, com alfa) e o brilho dele (canal vermelho)
uniform sampler2D emblem_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D emblem_glow : filter_linear_mipmap, repeat_enable;
uniform bool has_emblem = false;
// onde a textura tem pele de verdade (retângulos de UV x0,y0,x1,y1); fora deles nada é pele (tecido cor de pele vira roupa)
uniform vec4 skin_rects[3];
uniform int skin_rect_n = 0;
// a decisão "tecido colorido x neutro" olha a textura borrada (mip mais alto): sem manchas onde a textura tem ruído
uniform float weight_blur = 0.0;
uniform bool no_gold = false;
uniform float colored_mult = 1.0;   // escurece o tecido colorido (roupa clara que deve ficar escura)   // o dourado/amarelo da textura vira a mesma cor do tecido (sem manchas entre laranja e amarelo)
uniform vec2 sat_range = vec2(0.1, 0.26);   // a partir de quanta cor o tecido pega a cor da classe
uniform vec3 emblem_glow_color : source_color = vec3(0.55, 0.85, 1.0);   // tecido bege/creme não conta como pele (robes do Magician)
uniform vec3 ember_color : source_color = vec3(1.0, 0.35, 0.1);
uniform vec3 tint_col : source_color = vec3(1.0);
uniform float tint_glow = 0.15;
// máscara de pele calculada da textura (CharacterView.SkinMask): só áreas grandes de pele; listras e filetes finos da
// mesma cor (tecido laranja/pêssego) ficam de fora e recebem a cor da classe
uniform sampler2D skin_mask : filter_linear, repeat_enable;
uniform bool has_skin_mask = false;
uniform vec4 uv_rect = vec4(0.0, 0.0, 1.0, 1.0);   // peças extras de classe: pedaço da textura da armadura que elas usam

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

float band(float x, float a, float b, float c, float d) { return smoothstep(a, b, x) * (1.0 - smoothstep(c, d, x)); }

void fragment() {
	vec4 tx = texture(albedo_tex, uv_rect.xy + UV * uv_rect.zw);
	// as contas de cor são feitas como a gente enxerga (sRGB); a textura e as cores chegam lineares
	vec3 src = to_srgb(tx.rgb);
	vec3 pm = to_srgb(c_main), pd = to_srgb(c_dark), pt = to_srgb(c_trim), pa = to_srgb(c_accent);
	pm = mix(pm, vec3(1.0), pastel);
	vec3 hsv = rgb2hsv(src);
	float h = hsv.x * 360.0, s = hsv.y, v = hsv.z;
	// pesos suaves (nada de cortes secos: a textura tem ruído e os cortes deixavam manchas soltas)
	// pele (inclusive os brilhos claros e as sombras dela) fica sempre como no original
	// pele: tom pêssego (o creme das roupas claras tem matiz mais amarelo e fica de fora)
	// pele: pela proporção das cores (não pelo matiz): pele tem vermelho um pouco acima do verde e azul razoável;
	// couro/laranja têm pouco azul, creme tem verde quase igual ao vermelho, rosa/vermelho passam do limite
	vec3 chs = src / (src.r + src.g + src.b + 1e-4);
	float rgd = chs.r - chs.g;
	// pele: matiz 10–30 (o amarelo das saias/botas fica em 33–40 e vira acabamento), cor média, claro
	float skin = band(h, 8.0, 13.0, 29.0, 32.0) * band(s, 0.14, 0.22, 0.56, 0.62) * smoothstep(0.3, 0.45, v) * band(rgd, 0.0, 0.03, 0.17, 0.2);
	// com a máscara da textura, ela decide (áreas grandes de pele, sem buracos); só a cor bem fora do tom de pele escapa
	if (has_skin_mask) skin = smoothstep(0.25, 0.6, texture(skin_mask, uv_rect.xy + UV * uv_rect.zw).r) * (1.0 - smoothstep(0.7, 0.8, s)) * step(h, 50.0);
	if (skin_rect_n > 0) {
		float inr = 0.0;
		for (int i = 0; i < 3; i++) {
			if (i >= skin_rect_n) break;
			vec4 r = skin_rects[i];
			inr = max(inr, step(r.x, UV.x) * step(UV.x, r.z) * step(r.y, UV.y) * step(UV.y, r.w));
		}
		skin *= inr;
	}
	if (strict_skin) skin *= smoothstep(skin_smin - 0.03, skin_smin + 0.03, s) * (1.0 - smoothstep(skin_hmax - 2.0, skin_hmax + 2.0, h));
	// dourado/amarelo (inclusive o amarelo apagado das saias) vira acabamento; laranja acima do tom de pele também
	float goldw = band(h, 30.0, 33.0, 60.0, 68.0) * smoothstep(0.2, 0.36, s) * (1.0 - skin);
	if (no_gold) goldw = 0.0;
	// cor só no que é colorido de verdade: tecido creme/branco (pouca cor e claro) fica neutro, sem manchas
	float sw = s;
	if (weight_blur > 0.0) sw = rgb2hsv(to_srgb(texture(albedo_tex, uv_rect.xy + UV * uv_rect.zw, weight_blur).rgb)).y;
	float satw = smoothstep(sat_range.x, sat_range.y, sw) * (1.0 - smoothstep(0.62, 0.85, v) * (1.0 - smoothstep(0.2, 0.34, s)));
	// cor: escura nas partes escuras, principal no resto, com a claridade do pixel original
	vec3 t = mix(pd, pm, smoothstep(0.22, 0.42, v));
	// claridade um pouco comprimida: as partes claras não viram cor neon chapada
	float cv = pow(v, 1.1) * 0.88;
	vec3 colored = clamp(t * (cv / max(max(t.r, max(t.g, t.b)), 0.05)), 0.0, 1.0);
	colored = mix(colored, t, (1.0 - smoothstep(0.22, 0.42, v)) * 0.35);
	// dourado: acabamento (ou a cor principal, quando a peça é quase toda amarela, como as iniciais)
	vec3 gt = gold_is_main ? pm : pt;
	// acabamento metálico: contraste maior (fundo escuro, brilho claro quase branco) em vez do amarelo chapado
	float mv = pow(v, 1.3) * 1.05;
	vec3 goldc = clamp(gt * (mv / max(max(gt.r, max(gt.g, gt.b)), 0.05)), 0.0, 1.0);
	goldc = mix(goldc, vec3(1.0), smoothstep(0.85, 1.0, v) * 0.18 * (gold_is_main ? 0.0 : 1.0));
	// metal e tecido claro: quase como era, puxado de leve para a cor principal
	// sem a cor original (era ela que sobrava em manchas): cinza com a claridade do pixel, puxado para a cor principal
	float lum = dot(src, vec3(0.3, 0.59, 0.11));
	vec3 nsrc = vec3(lum);
	vec3 neutral = mix(nsrc, nsrc * normalize(pm + 0.25) * 1.73, metal_tint);
	neutral = mix(neutral, mix(pd, vec3(0.32), 0.5) * (0.35 + 0.9 * v), dark_metal * (1.0 - skin));
	float facing = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	colored = mix(colored, clamp(pa * (v / max(max(pa.r, max(pa.g, pa.b)), 0.05)), 0.0, 1.0), sheen * pow(1.0 - facing, 1.5));
	if (neutral_amt > 0.0) {
		vec3 crim = mix(pm, pd, 0.35);
		vec3 tone = clamp(crim * (0.22 + 0.95 * lum) * neutral_dark * 1.6, 0.0, 1.0);
		neutral = mix(neutral, tone, neutral_amt * (1.0 - skin));
		// a cor viva (o que já era vermelho) fica no mesmo tom: fim das manchas no meio do tecido claro
		colored = mix(colored, mix(colored, tone, 0.45), neutral_amt * (1.0 - smoothstep(0.35, 0.6, s)));
	}
	if (second_amt > 0.0) {
		vec3 ps = to_srgb(c_second);
		vec3 sc = clamp(ps * (0.1 + 0.62 * pow(lum, 1.3)) / max(max(ps.r, max(ps.g, ps.b)), 0.05), 0.0, 1.0);
		neutral = mix(neutral, sc, second_amt * (1.0 - skin));
	}
	colored *= colored_mult;
	vec3 col = mix(neutral, colored, satw);
	// com neutral (Fighter): o acabamento claro também puxa para o carmesim escuro, só os brilhos ficam metálicos
	if (neutral_amt > 0.0) {
		vec3 crim2 = mix(pm, pd, 0.25);
		vec3 gtone = clamp(crim2 * (0.25 + 1.0 * mv) * neutral_dark * 1.7, 0.0, 1.0);
		goldc = mix(goldc, gtone, neutral_amt * 0.7 * (1.0 - smoothstep(0.9, 1.0, v) * 0.5));
	}
	col = mix(col, goldc, goldw);
	// cota de malha: anéis encaixados (fileiras desencontradas), cinza escuro, com a sombra da pele original;
	// de longe (anéis menores que o pixel) vira um cinza liso para não chuviscar
	vec2 mg = UV * vec2(70.0, 90.0);
	mg.x += step(1.0, mod(floor(mg.y), 2.0)) * 0.5;
	float md = length(fract(mg) - 0.5);
	float aa = max(fwidth(md) * 1.5, 0.02);
	float ringm = smoothstep(0.16 - aa, 0.24 + aa, md) * (1.0 - smoothstep(0.38 - aa, 0.48 + aa, md));
	float far = smoothstep(0.12, 0.3, fwidth(mg.y));
	ringm = mix(ringm, 0.5, far);
	float lit = clamp(0.75 - (fract(mg.y) - 0.5) * 0.6, 0.45, 1.0);
	vec3 mail = mix(vec3(0.27, 0.265, 0.29), vec3(0.62, 0.61, 0.66) * lit, ringm) * (0.65 + 0.5 * v);
	vec3 skinc = mix(src, mail, skin_mail);
	col = mix(col, skinc, skin);
	col = mix(col, col * shade_mult, 1.0 - skin);
	if (detail > 0.0) {
		float nskin = 1.0 - skin;
		// sombreado: a claridade do desenho original pesa mais (dobras e placas ganham volume)
		float occl = smoothstep(0.05, 0.45, v);
		col = mix(col, col * (0.55 + 0.75 * occl), detail * nskin);
		// cavidades bem escuras quase pretas, com um toque da cor escura
		col = mix(col, pd * 0.35, (1.0 - smoothstep(0.08, 0.22, v)) * 0.6 * detail * nskin);
		// relevos claros: metal polido (prata da classe), mais forte de lado
		float ridge = smoothstep(0.55, 0.9, v) * (1.0 - satw * 0.5);
		float sideLit = 0.55 + 0.45 * pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 1.5);
		col = mix(col, mix(pt, vec3(1.0), 0.3) * (0.6 + 0.6 * v), ridge * 0.55 * sideLit * detail * nskin);
		// detalhes bem saturados: brilho da cor de destaque
		col = mix(col, pa * (0.45 + 0.7 * v), smoothstep(0.55, 0.85, s) * smoothstep(0.35, 0.6, v) * (1.0 - goldw) * 0.4 * detail * nskin);
		// leve variação de tom pela altura da textura (degradê suave entre a cor principal e a escura)
		col = mix(col, col * mix(vec3(1.0), pm * 1.4, 0.25), (0.5 + 0.5 * sin(UV.y * 18.0 + UV.x * 6.0)) * 0.15 * detail * nskin);
	}
	if (wear > 0.0) {
		float nskin = 1.0 - skin;
		vec2 uv = UV * 512.0;
		// granulado do metal (ruído de 2 escalas)
		float g1 = fract(sin(dot(floor(uv), vec2(12.9898, 78.233))) * 43758.5453);
		float g2 = fract(sin(dot(floor(uv * 0.25), vec2(39.346, 11.135))) * 24634.6345);
		// de longe (um pixel da tela cobre vários da textura) o granulado some, para não cintilar
		float nearw = 1.0 - smoothstep(0.6, 2.0, max(fwidth(uv.x), fwidth(uv.y)));
		col *= 1.0 + ((g1 - 0.5) * 0.10 * nearw + (g2 - 0.5) * 0.07) * wear * nskin;
		// arranhões finos na diagonal, só nas partes claras (metal)
		float sc = smoothstep(0.985, 1.0, sin((UV.x * 0.8 + UV.y) * 900.0 + g2 * 6.0)) * step(0.55, g2);
		col = mix(col, col * 1.6 + vec3(0.04), sc * nearw * smoothstep(0.3, 0.6, v) * 0.5 * wear * nskin);
		// sombra de contorno: onde o desenho muda rápido (bordas de placa, costuras) escurece
		float edge = clamp(fwidth(v) * 12.0, 0.0, 1.0);
		col = mix(col, col * 0.45, edge * 0.6 * wear * nskin);
	}
	float techGlow = 0.0;
	float emberGlow = 0.0;
	if (scales > 0.0) {
		float nskin = 1.0 - skin;
		vec2 sg = UV * vec2(22.0, 26.0);
		float row = floor(sg.y);
		sg.x += mod(row, 2.0) * 0.5;
		vec2 sf = fract(sg) - vec2(0.5, 0.0);
		// escama de dragão: larga em cima, ponta embaixo (como um escudo), quilha no meio
		float w = 0.5 * (1.0 - pow(sf.y, 1.6) * 0.85);
		float e = abs(sf.x) / max(w, 0.02);
		float saa = max(fwidth(e) * 1.5, 0.03);
		float body = 1.0 - smoothstep(0.86 - saa, 0.98 + saa, e);
		float sd = clamp(max(e, sf.y), 0.0, 1.0);
		float edge = smoothstep(0.55, 0.95, e) * body;
		float ridge = (1.0 - smoothstep(0.0, 0.12, e)) * smoothstep(0.08, 0.6, sf.y);
		float lip = smoothstep(0.75, 0.98, sf.y) * body;          // a ponta faz sombra na escama de baixo
		float sfar = smoothstep(0.1, 0.28, fwidth(sg.y));
		// fora da escama (fenda entre elas) fica escuro
		float relief = mix(0.45, 0.62 + 0.5 * (1.0 - sd) + ridge * 0.35 - edge * 0.5 - lip * 0.25, body);
		relief = mix(relief, 0.85, sfar);
		float onCloth = nskin * (1.0 - goldw * 0.6);
		col = mix(col, col * relief, scales * onCloth);
		// brilho frio na quina de cima de cada escama (luz de lado)
		col += vec3(0.08, 0.085, 0.095) * (ridge * 0.8 + smoothstep(0.35, 0.0, sd) * 0.5) * (1.0 - sfar) * scales * onCloth;
		// veios de brasa nas fendas, só nas partes mais escuras
		float gap = (1.0 - body) * (1.0 - sfar);
		emberGlow = gap * (1.0 - smoothstep(0.12, 0.3, v)) * scales * onCloth * (0.6 + 0.4 * sin(TIME * 1.7 + UV.y * 30.0));
		col = mix(col, to_srgb(ember_color) * 0.55, emberGlow * 0.5);
	}
	if (tech > 0.0) {
		float nskin = 1.0 - skin;
		vec2 g = UV * 14.0;
		vec2 cell = floor(g), f = fract(g);
		float r1 = fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);
		float r2 = fract(sin(dot(cell, vec2(269.5, 183.3))) * 43758.5453);
		float aa = max(fwidth(g.x), fwidth(g.y));
		float w = 0.03 + aa;
		// cada célula ativa tem uma trilha reta (horizontal ou vertical) ou um canto em L, e às vezes um nó redondo
		float lineH = 1.0 - smoothstep(w * 0.5, w, abs(f.y - 0.5));
		float lineV = 1.0 - smoothstep(w * 0.5, w, abs(f.x - 0.5));
		float tr = r1 < 0.12 ? lineH : r1 < 0.22 ? lineV : r1 < 0.28 ? max(lineH * step(0.5, f.x), lineV * step(f.y, 0.5)) : 0.0;
		float node = (r2 < 0.3 && r1 < 0.28) ? 1.0 - smoothstep(0.09, 0.14 + aa, length(f - 0.5)) : 0.0;
		float pad = max(tr, node);
		// só nas partes de metal/escuras (não no tecido muito claro nem na pele) e some de longe
		float where = nskin * (1.0 - smoothstep(0.75, 0.95, v)) * (1.0 - smoothstep(0.35, 0.9, aa));
		pad *= where;
		col = mix(col, col * 0.35, pad * 0.7 * tech);                        // sulco gravado
		col = mix(col, tech_color * 0.7, (tr * 0.35 + node * 0.6) * where * tech);   // trilha e nó acesos
		float pulse = 0.55 + 0.45 * sin(TIME * 2.0 - (UV.x + UV.y) * 20.0);
		techGlow = pad * pulse * tech;
	}
	float emA = 0.0, emG = 0.0;
	if (has_emblem) {
		vec4 em = texture(emblem_tex, UV);
		emA = em.a;
		col = mix(col, to_srgb(em.rgb), emA);
		emG = texture(emblem_glow, UV).r * (0.75 + 0.25 * sin(TIME * 2.3));
	}
	if (tint_only) {
		vec3 tl = to_srgb(tint_col);
		// pele de verdade tem cor (o creme/bege das roupas tem pouca cor ou puxa para o amarelo e é tingido)
		float tskin = skin * smoothstep(0.07, 0.13, s) * (1.0 - smoothstep(33.0, 37.0, h));
		col = mix(src * tl, src, tskin);
		skin = tskin;
	}
	ALBEDO = to_lin(col) * level_tint;
	ALPHA = tx.a;
	ALPHA_SCISSOR_THRESHOLD = alpha_cut;
	float metalw = max(metal_amount, detail * 0.55 * smoothstep(0.35, 0.8, v)) * max(goldw, (1.0 - satw)) * (1.0 - skin);
	metalw = max(metalw * (1.0 - emA), emA * 0.75);
	METALLIC = metalw * 0.7;
	ROUGHNESS = mix(1.0, 0.35, metalw);
	SPECULAR = mix(0.15, 0.6, metalw);
	float rim = pow(1.0 - facing, 3.0) * (1.0 - skin);
	float gem = gem_glow * smoothstep(0.7, 0.9, s) * smoothstep(0.75, 0.95, v) * (1.0 - goldw) * (1.0 - skin);
	float breath = 0.6 + 0.4 * sin(TIME * 2.1);
	if (tint_only) { EMISSION = to_lin(col) * min(tint_col * 0.7, vec3(1.0)) * tint_glow * (1.0 - skin); }
	else EMISSION = rim_color * rim * rim_strength + to_lin(col) * gem * breath + to_lin(tech_color) * techGlow * 0.6 + to_lin(ember_color) * emberGlow * 0.35 + emblem_glow_color * emG * 1.6;
}
