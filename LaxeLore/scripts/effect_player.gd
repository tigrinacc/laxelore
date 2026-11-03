class_name EffectPlayer
extends Node3D
## Toca um efeito ORIGINAL do Priston Tale 2 (resource/Object/effect/4xxxxxxx.nif),
## convertido por tools/effect2json.py em assets/effects/<id>.glb + <id>.json.
##
## Reproduz o que o Gamebryo fazia em tempo real:
##  - controladores de transformação, alfa, cor do material, UV e flipbook
##  - nós "billboard" (sempre virados para a câmera)
##  - sistemas de partículas (emissores caixa/esfera/malha, taxa de nascimento
##    ao longo do tempo, rampa de cor, crescer/sumir, gravidade, rotação,
##    partículas de malha) — simulados aqui mesmo, sem CPUParticles3D, para
##    seguir as regras do Gamebryo
##
## Uso:  EffectPlayer.spawn(pai, "42108210", posição_global, alvo_para_seguir, escala)

const DIR := "res://assets/effects/"
const FPS := 30.0
const UNIT := 0.04            # 1 unidade do jogo = 4 cm

static var _json_cache := {}
static var _scene_cache := {}
static var _tex_cache := {}
static var _shaders := {}

var effect_id := ""
var follow: Node3D            # opcional: o efeito acompanha este nó
var follow_offset := Vector3.ZERO
var follow_turn := false      # gira junto com quem segue (efeitos de skill no espaço do personagem)
var effect_scale := 1.0
var loop := false
var time_scale := 1.0     # PROJETO: velocidade do efeito (golpes tocam 2x mais rápido)
var max_time := 0.0       # PROJETO: corta o efeito neste tempo (s), sumindo nos últimos 0,35 s; 0 = inteiro
var _fade_from := 1.0
var punch := false        # PROJETO: golpes — estoura (cresce rápido), abre e gira um pouco enquanto some
var tint := Color(1, 1, 1) # PROJETO: cor multiplicada no efeito inteiro (golpe recebido fica avermelhado)
var _tinted := false
var hold := false          # toca uma vez e fica parado (item no chão)
var hold_at := 0.999       # fração da animação onde para
var time := 0.0
var end_time := 1.0
var data := {}

var _root: Node3D
var _nodes := {}              # nome único -> Node3D
var _rest := {}               # nome -> Transform3D original
var _mats := {}               # nome do nó de malha -> ShaderMaterial
var _systems: Array = []      # sistemas de partículas


static func available(id: String) -> bool:
	return ResourceLoader.exists(DIR + id + ".glb") and FileAccess.file_exists(DIR + id + ".json")


static func spawn(parent: Node, id: String, pos: Vector3, follow_node: Node3D = null,
		scale_mul := 1.0, looping := false) -> EffectPlayer:
	if not available(id):
		return null
	var e := EffectPlayer.new()
	e.effect_id = id
	e.follow = follow_node
	e.effect_scale = scale_mul
	e.loop = looping
	parent.add_child(e)
	e.global_position = pos
	if follow_node:
		e.follow_offset = pos - follow_node.global_position
	return e


func _ready() -> void:
	if not _json_cache.has(effect_id):
		_json_cache[effect_id] = JSON.parse_string(FileAccess.get_file_as_string(DIR + effect_id + ".json"))
		_scene_cache[effect_id] = load(DIR + effect_id + ".glb")
	data = _json_cache[effect_id]
	_root = (_scene_cache[effect_id] as PackedScene).instantiate()
	add_child(_root)
	scale = Vector3.ONE * effect_scale
	for n in _root.find_children("*", "Node3D", true, false):
		_nodes[n.name] = n
		_rest[n.name] = n.transform
		if n is GeometryInstance3D:
			(n as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var tpl: Node = _root.find_child("_templates", true, false)
	if tpl:
		tpl.visible = false
	_hide_helpers()
	_setup_materials()
	for p in data.get("particles", []):
		_systems.append(_make_system(p))
	end_time = _compute_end()
	if max_time > 0.0 and not loop and not hold:
		end_time = minf(end_time, max_time)
	_apply(0.0)


## Nós auxiliares do 3ds Max que o cliente original não desenha: o EFGR_shake marca o tremor de câmera
## e leva uma caixa "Box" (laranja-avermelhada, opaca, sem textura) que aparecia como um quadrado vermelho
## no Magic Bolt, Stun Mace, Nightmare, Bloody Blade etc.
func _hide_helpers() -> void:
	var names: Dictionary = data.get("node_names", {})
	for key in names:
		if not str(names[key]).begins_with("EFGR_shake"):
			continue
		var helper := _nodes.get(key) as Node3D
		if helper == null:
			continue
		for g in helper.find_children("*", "GeometryInstance3D", true, false):
			(g as GeometryInstance3D).visible = false


# ------------------------------------------------------------------ tempo
func _ctrl_time(t: float, trk: Dictionary) -> float:
	var tc: float = t * float(trk.get("freq", 1.0)) + float(trk.get("phase", 0.0))
	var s: float = trk.get("start", 0.0)
	var e: float = trk.get("stop", 0.0)
	if e <= s:
		return s
	match int(trk.get("cycle", 2)):
		0:
			return s + fposmod(tc - s, e - s)
		1:
			var span := e - s
			var k := fposmod(tc - s, 2.0 * span)
			return s + (k if k <= span else 2.0 * span - k)
		_:
			return clampf(tc, s, e)


func _compute_end() -> float:
	var t := 0.0
	for trk in data.get("tracks", []):
		t = maxf(t, float(trk.get("stop", 0.0)) / maxf(float(trk.get("freq", 1.0)), 0.001))
	for s in _systems:
		t = maxf(t, s.emit_end + s.max_life)
	return clampf(t, 0.3, 8.0)


func _sample(times: Array, values: Array, local_t: float) -> Variant:
	if values.is_empty():
		return null
	var f := local_t * FPS
	var i := clampi(int(floor(f)), 0, values.size() - 1)
	var j := mini(i + 1, values.size() - 1)
	var u := clampf(f - i, 0.0, 1.0)
	var a = values[i]
	var b = values[j]
	if a is Array:
		var out := []
		for k in a.size():
			out.append(lerpf(a[k], b[k], u))
		return out
	return lerpf(a, b, u)


# ------------------------------------------------------------------ materiais
static func _shader(blend: String) -> Shader:
	if _shaders.has(blend):
		return _shaders[blend]
	var mode := "blend_add" if blend == "add" else "blend_mix"
	var depth := "depth_draw_never" if blend in ["add", "mix"] else "depth_draw_opaque"
	var s := Shader.new()
	s.code = """
shader_type spatial;
render_mode unshaded, cull_disabled, %s, %s, fog_disabled;
uniform sampler2D tex : source_color, filter_linear_mipmap, repeat_enable;
uniform bool has_tex = true;
uniform vec4 color : source_color = vec4(1.0);
uniform vec2 uv_offset = vec2(0.0);
uniform vec2 uv_scale = vec2(1.0);
uniform float uv_rot = 0.0;
uniform bool use_vcolor = false;
uniform float alpha_clip = 0.0;
uniform vec3 tint = vec3(1.0);
void fragment() {
	vec2 uv = UV - vec2(0.5);
	float c = cos(uv_rot), s = sin(uv_rot);
	uv = vec2(c * uv.x - s * uv.y, s * uv.x + c * uv.y) * uv_scale + vec2(0.5) + uv_offset;
	vec4 t = has_tex ? texture(tex, uv) : vec4(1.0);
	vec4 col = t * color;
	if (use_vcolor) { col *= COLOR; }
	col.rgb *= tint;
	if (col.a < alpha_clip) { discard; }
	ALBEDO = col.rgb;
	ALPHA = clamp(col.a, 0.0, 1.0);
}
""" % [mode, depth]
	_shaders[blend] = s
	return s


static func load_tex(name: String) -> Texture2D:
	if name == "" or name == null:
		return null
	if not _tex_cache.has(name):
		var p := DIR + "tex/" + name
		_tex_cache[name] = load(p) if ResourceLoader.exists(p) else null
	return _tex_cache[name]


func _base_color(m: Dictionary) -> Color:
	var e: Array = m.get("emissive", [1, 1, 1])
	var d: Array = m.get("diffuse", [1, 1, 1])
	var c := Color(e[0], e[1], e[2])
	if int(m.get("lighting", 0)) != 0:
		c = Color(minf(1.0, e[0] + d[0] * 0.5), minf(1.0, e[1] + d[1] * 0.5), minf(1.0, e[2] + d[2] * 0.5))
	c.a = clampf(float(m.get("alpha", 1.0)), 0.0, 1.0)
	return c


func _setup_materials() -> void:
	var mats: Dictionary = data.get("materials", {})
	for name in mats:
		var mi := _nodes.get(name) as MeshInstance3D
		if mi == null or mi.mesh == null:
			continue
		var m: Dictionary = mats[name]
		var sm := ShaderMaterial.new()
		sm.shader = _shader(m.get("blend", "mix"))
		var orig := mi.mesh.surface_get_material(0) as BaseMaterial3D
		var tex: Texture2D = orig.albedo_texture if orig else null
		sm.set_shader_parameter("tex", tex)
		sm.set_shader_parameter("has_tex", tex != null)
		sm.set_shader_parameter("color", _base_color(m))
		sm.set_shader_parameter("uv_offset", Vector2.ZERO)
		sm.set_shader_parameter("uv_scale", Vector2.ONE)
		sm.set_shader_parameter("uv_rot", 0.0)
		sm.set_shader_parameter("use_vcolor", int(m.get("vertex_mode", 0)) != 0 and (mi.mesh.surface_get_format(0) & Mesh.ARRAY_FORMAT_COLOR) != 0)
		if m.get("blend", "") == "clip" or m.get("blend", "") == "opaque":
			sm.set_shader_parameter("alpha_clip", 0.5)
		mi.material_override = sm
		_mats[name] = {"mat": sm, "base": _base_color(m), "lighting": int(m.get("lighting", 0)),
			"emissive": m.get("emissive", [1, 1, 1]), "diffuse": m.get("diffuse", [1, 1, 1])}


# ------------------------------------------------------------------ loop
func _process(delta: float) -> void:
	if not _tinted:
		_tinted = true
		if tint != Color(1, 1, 1):
			for n in find_children("*", "GeometryInstance3D", true, false):
				var gm := (n as GeometryInstance3D).material_override as ShaderMaterial
				if gm:
					gm.set_shader_parameter("tint", Vector3(tint.r, tint.g, tint.b))
	time += delta * time_scale
	if follow and is_instance_valid(follow):
		global_position = follow.global_position + follow_offset
		if follow_turn:
			rotation.y = follow.global_rotation.y
	if hold and time >= end_time * hold_at:
		time = end_time * hold_at
		_apply(time)
		set_process(false)
		return
	if time >= end_time:
		if hold:
			time = end_time * hold_at
			_apply(time)
			set_process(false)
			return
		if loop:
			time = 0.0
			for s in _systems:
				s.emitted = 0.0
		else:
			queue_free()
			return
	_apply(time)
	# PROJETO: golpe com impacto: estoura grande no começo, abre girando e vai sumindo durante toda a vida
	if punch and _root:
		var life := clampf(time / maxf(end_time, 0.001), 0.0, 1.0)
		var pop := lerpf(0.55, 1.25, clampf(life / 0.12, 0.0, 1.0)) if life < 0.12 else lerpf(1.25, 1.55, (life - 0.12) / 0.88)
		_root.scale = Vector3.ONE * pop
		_root.rotation.y += delta * 2.5
		var a := 1.0 - smoothstep(0.25, 1.0, life)
		_set_alpha(a)
		return
	# PROJETO: some encolhendo no fim quando foi cortado (sem sumir de estalo)
	if max_time > 0.0 and not loop and not hold and _root:
		var left := end_time - time
		var fl := minf(0.35, max_time * 0.5)
		if left < fl:
			var k := clampf(left / fl, 0.0, 1.0)
			_root.scale = Vector3.ONE * (0.25 + 0.75 * k)
			_set_alpha(k)


var _alpha_mats := []

func _set_alpha(k: float) -> void:
	if _alpha_mats.is_empty():
		for g in _root.find_children("*", "GeometryInstance3D", true, false):
			_alpha_mats.append(g)
	for g in _alpha_mats:
		if is_instance_valid(g):
			(g as GeometryInstance3D).transparency = 1.0 - k


func _apply(t: float) -> void:
	var colors := {}      # nome -> {target: Color}
	for trk in data.get("tracks", []):
		var node: Node3D = _nodes.get(trk["node"])
		if node == null:
			continue
		var lt := _ctrl_time(t, trk) - float(trk.get("start", 0.0))
		match trk["type"]:
			"transform":
				var rest: Transform3D = _rest[trk["node"]]
				var pos := rest.origin
				var rot := rest.basis.get_rotation_quaternion()
				var sc := rest.basis.get_scale().x
				if trk.has("T"):
					var v = _sample(trk["times"], trk["T"], lt)
					pos = Vector3(v[0], v[1], v[2])
				if trk.has("R"):
					var q = _sample(trk["times"], trk["R"], lt)
					rot = Quaternion(q[0], q[1], q[2], q[3]).normalized()
				if trk.has("S"):
					sc = _sample(trk["times"], trk["S"], lt)
				node.transform = Transform3D(Basis(rot).scaled(Vector3.ONE * maxf(sc, 0.0001)), pos)
			"alpha":
				if _mats.has(trk["node"]):
					var a: float = _sample(trk["times"], trk["values"], lt)
					var mt: Dictionary = _mats[trk["node"]]
					var c: Color = mt.get("cur", mt["base"])
					c.a = clampf(a, 0.0, 1.0)
					mt["cur"] = c
			"color":
				if _mats.has(trk["node"]):
					var v = _sample(trk["times"], trk["values"], lt)
					colors.get_or_add(trk["node"], {})[trk["target"]] = v
			"uv":
				if _mats.has(trk["node"]):
					var sm: ShaderMaterial = _mats[trk["node"]]["mat"]
					var v: float = _sample(trk["times"], trk["values"], lt)
					match trk["op"]:
						"u":
							var o: Vector2 = sm.get_shader_parameter("uv_offset")
							sm.set_shader_parameter("uv_offset", Vector2(v, o.y))
						"v":
							var o2: Vector2 = sm.get_shader_parameter("uv_offset")
							sm.set_shader_parameter("uv_offset", Vector2(o2.x, v))
						"rotate":
							sm.set_shader_parameter("uv_rot", v)
						"scale_u":
							var s1: Vector2 = sm.get_shader_parameter("uv_scale")
							sm.set_shader_parameter("uv_scale", Vector2(v, s1.y))
						"scale_v":
							var s2: Vector2 = sm.get_shader_parameter("uv_scale")
							sm.set_shader_parameter("uv_scale", Vector2(s2.x, v))
			"flip":
				if _mats.has(trk["node"]):
					var texs: Array = trk["textures"]
					var idx := 0
					if trk.has("values"):
						idx = int(_sample(trk["times"], trk["values"], lt))
					elif float(trk.get("delta", 0.0)) > 0.0:
						idx = int(lt / float(trk["delta"]))
					if not texs.is_empty():
						var tx := load_tex(str(texs[clampi(idx, 0, texs.size() - 1)]))
						if tx:
							_mats[trk["node"]]["mat"].set_shader_parameter("tex", tx)
	for name in _mats:
		var mt: Dictionary = _mats[name]
		var c: Color = mt.get("cur", mt["base"])
		if colors.has(name):
			var cc: Dictionary = colors[name]
			var src = cc.get("emissive", cc.get("diffuse", null))
			if mt["lighting"] != 0 and cc.has("diffuse") and cc.has("emissive"):
				src = [minf(1.0, cc["emissive"][0] + cc["diffuse"][0] * 0.5), minf(1.0, cc["emissive"][1] + cc["diffuse"][1] * 0.5), minf(1.0, cc["emissive"][2] + cc["diffuse"][2] * 0.5)]
			if src != null:
				c = Color(src[0], src[1], src[2], c.a)
		mt["mat"].set_shader_parameter("color", c)
	_billboards()
	for s in _systems:
		_update_system(s, t)


func _billboards() -> void:
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return
	var cb := cam.global_basis.orthonormalized()
	var bbs: Dictionary = data.get("billboards", {})
	for name in bbs:
		var n: Node3D = _nodes.get(name)
		if n == null:
			continue
		var gs := n.global_basis.get_scale()
		if int(bbs[name]) == 1:      # gira só em torno do "para cima"
			var up := n.global_basis.y.normalized()
			var f := cam.global_position - n.global_position
			f = (f - up * f.dot(up)).normalized()
			if f.length() < 0.001:
				continue
			var x := up.cross(f).normalized()
			n.global_basis = Basis(x * gs.x, up * gs.y, f * gs.z)
		else:
			n.global_basis = Basis(cb.x * gs.x, cb.y * gs.y, cb.z * gs.z)


# ------------------------------------------------------------------ partículas
class PSys:
	var cfg: Dictionary
	var mmi: MultiMeshInstance3D
	var mesh_scale := 1.0           # tamanho do quad (sprite) ou escala da malha
	var sprite := true
	var tpl_basis := Basis()
	var parts: Array = []           # [pos, vel, age, life, size, rot, rotspeed, axis]
	var emitted := 0.0
	var emit_end := 1.0
	var max_life := 1.0
	var max_rate := 0.0
	var points := PackedVector3Array()
	var normals := PackedVector3Array()
	var gradient: Gradient


func _key_eval(keys: Array, x: float) -> float:
	if keys.is_empty():
		return 0.0
	if x <= keys[0][0]:
		return float(keys[0][1])
	for i in range(keys.size() - 1):
		var a: Array = keys[i]
		var b: Array = keys[i + 1]
		if x <= b[0]:
			var u: float = (float(x) - float(a[0])) / maxf(float(b[0]) - float(a[0]), 0.0001)
			return lerpf(float(a[1]), float(b[1]), u)
	return float(keys[-1][1])


func _curve_at(curve: Dictionary, t: float) -> float:
	return _key_eval(curve["keys"], _ctrl_time(t, curve))


func _make_system(cfg: Dictionary) -> PSys:
	var s := PSys.new()
	s.cfg = cfg
	var e: Dictionary = cfg.get("emitter", {})
	s.max_life = float(e.get("life", 1.0)) + float(e.get("life_var", 0.0)) * 0.5
	# taxa de nascimento e janela ativa
	s.emit_end = 0.0
	if cfg.has("birth"):
		for k in cfg["birth"]["keys"]:
			s.max_rate = maxf(s.max_rate, float(k[1]))
		s.emit_end = float(cfg["birth"]["stop"])
	if cfg.has("active"):
		var last_on := 0.0
		for k in cfg["active"]["keys"]:
			if int(k[1]) != 0:
				last_on = maxf(last_on, float(k[0]))
			else:
				last_on = maxf(last_on, float(k[0]))
		s.emit_end = minf(maxf(s.emit_end, 0.0), maxf(last_on, 0.0)) if s.emit_end > 0.0 else last_on
	s.emit_end = clampf(s.emit_end, 0.0, 6.0)
	# malha usada por partícula
	var mesh: Mesh
	var mat: Material
	if cfg.get("mesh_particles", false) and cfg.has("template"):
		var tpl: Node = _nodes.get(cfg["template"])
		var mi: MeshInstance3D = null
		if tpl:
			for c in tpl.find_children("*", "MeshInstance3D", true, false):
				if (c as MeshInstance3D).mesh:
					mi = c
					break
			if tpl is MeshInstance3D and (tpl as MeshInstance3D).mesh:
				mi = tpl
		if mi:
			mesh = mi.mesh
			mat = mi.material_override
			s.sprite = false
			# orientação/escala do molde no mundo (inclui Z-up -> Y-up e 0.04)
			s.tpl_basis = mi.global_basis
			s.mesh_scale = 1.0
	if mesh == null:
		var q := QuadMesh.new()
		q.size = Vector2(2.0, 2.0)
		mesh = q
		var sm := ShaderMaterial.new()
		sm.shader = _shader(cfg.get("blend", "add") if cfg.get("blend", "add") != "opaque" else "mix")
		var tx := load_tex(str(cfg.get("texture", ""))) if cfg.get("texture") != null else null
		sm.set_shader_parameter("tex", tx)
		sm.set_shader_parameter("has_tex", tx != null)
		sm.set_shader_parameter("use_vcolor", true)
		var em: Array = cfg.get("emissive", [1, 1, 1])
		var base := Color(1, 1, 1) if int(cfg.get("lighting", 0)) != 0 else Color(maxf(em[0], 0.2), maxf(em[1], 0.2), maxf(em[2], 0.2))
		sm.set_shader_parameter("color", base)
		mat = sm
		s.mesh_scale = UNIT
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.mesh = mesh
	mm.instance_count = 0
	s.mmi = MultiMeshInstance3D.new()
	s.mmi.multimesh = mm
	s.mmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	if mat:
		s.mmi.material_override = mat
		if mat is ShaderMaterial:
			(mat as ShaderMaterial).set_shader_parameter("use_vcolor", true)
	s.mmi.top_level = true
	add_child(s.mmi)
	s.mmi.global_transform = Transform3D.IDENTITY
	# pontos do emissor de malha
	if e.get("type", "") == "mesh":
		for p in e.get("points", []):
			s.points.append(Vector3(p[0], p[1], p[2]))
		for n in e.get("normals", []):
			s.normals.append(Vector3(n[0], n[1], n[2]))
	# rampa de cor
	if cfg.has("colors") and not cfg["colors"].is_empty():
		var g := Gradient.new()
		g.offsets = PackedFloat32Array()
		g.colors = PackedColorArray()
		for k in cfg["colors"]:
			var c: Array = k[1]
			g.add_point(clampf(float(k[0]), 0.0, 1.0), Color(c[0], c[1], c[2], c[3]))
		s.gradient = g
	return s


func _frame(name) -> Node3D:
	if name == null:
		return self
	var n: Node3D = _nodes.get(name)
	return n if n else self


func _sym() -> float:
	return randf() * 2.0 - 1.0


func _spawn_particle(s: PSys, t: float) -> void:
	var cfg := s.cfg
	var e: Dictionary = cfg.get("emitter", {})
	var u := UNIT * effect_scale
	var pos := Vector3.ZERO
	var dir := Vector3.UP
	var frame: Node3D
	var speed := float(e.get("speed", 0.0)) + float(e.get("speed_var", 0.0)) * _sym() * 0.5
	if cfg.has("emitterspeed"):
		speed = _curve_at(cfg["emitterspeed"], t)
	var decl := float(e.get("decl", 0.0)) + float(e.get("decl_var", 0.0)) * _sym()
	var plan := float(e.get("planar", 0.0)) + float(e.get("planar_var", 0.0)) * _sym()
	var local_dir := Vector3(sin(decl) * cos(plan), sin(decl) * sin(plan), cos(decl))
	if e.get("type", "") == "mesh" and not s.points.is_empty():
		frame = _frame(e.get("mesh_node"))
		var i := randi() % s.points.size()
		var lp: Vector3 = s.points[i]
		pos = frame.global_transform * lp
		var gb := frame.global_basis.orthonormalized()
		var vt := int(e.get("velocity_type", 0))
		if vt == 0 and i < s.normals.size():
			var nrm: Vector3 = (gb * s.normals[i]).normalized()
			dir = (nrm + gb * (local_dir - Vector3(0, 0, 1)) ).normalized()
		elif vt == 2:
			var ax: Array = e.get("emission_axis", [0, 0, 1])
			dir = (gb * Vector3(ax[0], ax[1], ax[2])).normalized()
		else:
			dir = Vector3(_sym(), _sym(), _sym()).normalized()
	else:
		frame = _frame(e.get("frame"))
		var gb := frame.global_basis.orthonormalized()
		var w := float(e.get("width", 0.0))
		var h := float(e.get("height", 0.0))
		var d := float(e.get("depth", 0.0))
		var lp := Vector3.ZERO
		match e.get("type", "box"):
			"box":
				lp = Vector3(w * _sym() * 0.5, h * _sym() * 0.5, d * _sym() * 0.5)
			"sphere":
				var r := float(e.get("sphere_radius", 0.0)) * pow(randf(), 1.0 / 3.0)
				lp = Vector3(_sym(), _sym(), _sym()).normalized() * r
			"cylinder":
				var a := randf() * TAU
				var r2 := float(e.get("sphere_radius", 0.0)) * sqrt(randf())
				lp = Vector3(cos(a) * r2, sin(a) * r2, h * _sym() * 0.5)
		pos = frame.global_position + gb * (lp * u)
		dir = (gb * local_dir).normalized()
	var life := float(e.get("life", 1.0)) + float(e.get("life_var", 0.0)) * _sym() * 0.5
	if cfg.has("emitterlifespan"):
		life = _curve_at(cfg["emitterlifespan"], t)
	life = maxf(life, 0.05)
	var radius := float(e.get("radius", 1.0)) + float(e.get("radius_var", 0.0)) * _sym() * 0.5
	if cfg.has("emitterinitialradius"):
		radius = _curve_at(cfg["emitterinitialradius"], t)
	var rot := 0.0
	var rspeed := 0.0
	if cfg.has("rotation"):
		var r: Dictionary = cfg["rotation"]
		rot = float(r.get("angle", 0.0)) + float(r.get("angle_var", 0.0)) * _sym()
		rspeed = float(r.get("speed", 0.0)) + float(r.get("speed_var", 0.0)) * _sym()
		if r.get("random_sign", false) and randf() < 0.5:
			rspeed = -rspeed
	var axis := Vector3(_sym(), _sym(), _sym()).normalized()
	s.parts.append([pos, dir * speed * u, 0.0, life, radius, rot, rspeed, axis])


func _update_system(s: PSys, t: float) -> void:
	var dt := get_process_delta_time() * time_scale
	var cfg := s.cfg
	# nascimento
	var active := true
	if cfg.has("active"):
		active = _key_eval(cfg["active"]["keys"], _ctrl_time(t, cfg["active"])) > 0.5
	var rate := 0.0
	if cfg.has("birth"):
		rate = _curve_at(cfg["birth"], t)
	if active and rate > 0.0 and t <= s.emit_end + 0.01:
		s.emitted += rate * dt
		var n := int(s.emitted)
		s.emitted -= n
		for i in mini(n, 64):
			_spawn_particle(s, t)
	# gravidade
	var g := Vector3.ZERO
	if cfg.has("gravity"):
		var gr: Dictionary = cfg["gravity"]
		var fr := _frame(gr.get("frame"))
		var ax: Array = gr["axis"]
		g = (fr.global_basis.orthonormalized() * Vector3(ax[0], ax[1], ax[2])).normalized() * float(gr["strength"]) * UNIT * effect_scale
	# simulação
	var alive := []
	for p in s.parts:
		p[2] += dt
		if p[2] >= p[3]:
			continue
		p[1] += g * dt
		p[0] += p[1] * dt
		p[5] += p[6] * dt
		alive.append(p)
	s.parts = alive
	# desenho
	var mm := s.mmi.multimesh
	if mm.instance_count != s.parts.size():
		mm.instance_count = s.parts.size()
	var cam := get_viewport().get_camera_3d()
	var cb := cam.global_basis.orthonormalized() if cam else Basis()
	var e: Dictionary = cfg.get("emitter", {})
	var c0: Array = e.get("color", [1, 1, 1, 1])
	var grow := float(cfg.get("grow", 0.0))
	var fade := float(cfg.get("fade", 0.0))
	for i in s.parts.size():
		var p: Array = s.parts[i]
		var age: float = p[2]
		var life: float = p[3]
		var k := 1.0
		if grow > 0.0 and age < grow:
			k = age / grow
		if fade > 0.0 and age > life - fade:
			k = minf(k, (life - age) / fade)
		var size: float = p[4] * k * (s.mesh_scale * effect_scale if s.sprite else 1.0)
		var b: Basis
		if s.sprite:
			b = cb * Basis(Vector3(0, 0, 1), p[5])
		else:
			b = Basis(p[7], p[5]) * s.tpl_basis
		mm.set_instance_transform(i, Transform3D(b * Basis.from_scale(Vector3.ONE * maxf(size, 0.00001)), p[0]))
		var col := Color(c0[0], c0[1], c0[2], c0[3])
		if s.gradient:
			col = s.gradient.sample(clampf(age / life, 0.0, 1.0))
		mm.set_instance_color(i, col)
