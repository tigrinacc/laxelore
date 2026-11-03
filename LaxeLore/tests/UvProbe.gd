extends SceneTree
# Diagnóstico: UVs da frente do peito de uma peça de armadura (vértices ordenados por altura e normal)
func _init():
	var path = OS.get_cmdline_user_args()[0]
	var sc = load(path).instantiate()
	root.add_child(sc)
	for mi in sc.find_children("*", "MeshInstance3D", true, false):
		var m = mi.mesh
		for s in m.get_surface_count():
			var a = m.surface_get_arrays(s)
			var v = a[Mesh.ARRAY_VERTEX]; var n = a[Mesh.ARRAY_NORMAL]; var uv = a[Mesh.ARRAY_TEX_UV]
			var miny = 1e9; var maxy = -1e9
			for p in v: miny = min(miny, p.y); maxy = max(maxy, p.y)
			print("surf ", mi.name, " ", s, " n=", v.size(), " y ", miny, "..", maxy)
			var out = []
			for i in v.size():
				out.append("%.3f %.3f %.3f %.3f %.3f %.3f %.4f %.4f" % [v[i].x, v[i].y, v[i].z, n[i].x, n[i].y, n[i].z, uv[i].x, uv[i].y])
			var f = FileAccess.open("user://uv_%s_%d.txt" % [mi.name, s], FileAccess.WRITE)
			f.store_string("\n".join(out)); f.close()
	quit()
