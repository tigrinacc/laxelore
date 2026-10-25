#!/usr/bin/env python3
"""
build_ui.py — exporta a interface original (GameUI.UID) para o projeto Godot.

  python build_ui.py GAME_ROOT PROJETO
  python build_ui.py LAXELORE_BIG PROJETO --2008     (só as janelas novas do cliente de 2008 -> data/ui2008.json)

Gera:
  data/ui.json            todos os controles (posição, tamanho, pai/filhos, imagens com recorte,
                          estados de botão, fonte/cor/alinhamento/ID do texto, visibilidade inicial)
  assets/ui/orig/*.png    todas as texturas usadas (DDS/TGA/BMP -> PNG, nomes em minúsculas)

Formato do .UID: ver uid2json.py. Campos decodificados aqui:
  base.props[17]          1 = visível ao abrir
  imagem   (0x120)        u32 id textura, char arquivo[256], i32 sx, sy, sw, sh, ?, ?, ?
  botão    (0x834)        7 × imagem (normal, sobre, pressionado, desabilitado, marcado...) + 84 bytes
  texto    (0x7c)         u8 fonte, char nome[64]..., u32 cor (BGRA) @76, u32 alinhamento @80,
                          u32 cor do contorno @88, i32 id do texto (StringRes) @116
  edição   (0x8d)         u8 fonte ...
  medidor  (0x3a)         u8 direção, ..., float valor @18; filhos: grupo cheio + grupo vazio
"""
import json
import os
import struct
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import uid2json as U  # noqa: E402


def find_file(root, name):
    """Procura a textura em resource/UI (e subpastas), sem diferenciar maiúsculas."""
    low = name.lower()
    for base, _, files in os.walk(root):
        for f in files:
            if f.lower() == low:
                return os.path.join(base, f)
    return None


def bgra(v):
    b, g, r, a = v[0], v[1], v[2], v[3]
    return [r, g, b, a]


def image_spec(raw):
    tid = struct.unpack_from("<I", raw, 0)[0]
    f = U.cstr(raw[4:260], "latin1")
    sx, sy, sw, sh = struct.unpack_from("<4i", raw, 260)
    return {"tex": tid, "file": f.lower(), "src": [sx, sy, sw, sh]} if f else None


def export_hair_colors(res, proj):
    """Cores de cabelo: textura 121{g}1{t}0{c}.nif (g gênero, t tipo 1..9, c cor 1..9).
    O modelo do cabelo (111{g}1{t}01) usa a cor 1; as outras viram assets/parts/hair/*.png."""
    from nifload import NifFormat, load_nif
    from textures import decode_pixel_data
    pc = os.path.join(res, "Object", "PC")
    names = {f.lower(): f for f in os.listdir(pc)}
    dst = os.path.join(proj, "assets", "parts", "hair")
    os.makedirs(dst, exist_ok=True)
    n = 0
    for g in (1, 2):
        for t in range(1, 10):
            for c in range(1, 10):
                code = f"121{g}1{t}0{c}"
                f = names.get(code + ".nif")
                out = os.path.join(dst, code + ".png")
                if not f or os.path.exists(out):
                    continue
                d = load_nif(os.path.join(pc, f))
                px = [b for b in d.blocks if isinstance(b, NifFormat.NiPixelData)]
                if px:
                    decode_pixel_data(px[0]).save(out)
                    n += 1
    print("cores de cabelo:", n)


def main():
    game, proj = sys.argv[1], sys.argv[2]
    res = os.path.join(game, "resource")
    ui_dir = os.path.join(res, "UI")
    data = open(os.path.join(ui_dir, "GameUI.UID"), "rb").read()
    out, used = convert(data)
    save_textures(ui_dir, os.path.join(proj, "assets", "ui", "orig"), used | {"window_facemask.tga"},
                  os.path.join(proj, "data", "ui.json"), out)
    export_hair_colors(res, proj)


def convert(data, id_offset=0, tex_prefix=""):
    """Controles do .UID -> lista de dicionários do ui.json (e o conjunto de texturas usadas)."""
    hdr, fonts, controls, textures, _ = U.parse(data)
    font_table = {}
    for f in fonts:
        idx = struct.unpack_from("<I", f["raw"], 0)[0]
        h, w = struct.unpack_from("<2I", f["raw"], 68)
        font_table[idx] = {"height": h, "weight": w}

    out = []
    used = set()
    for c in controls:
        o = {"id": c["id"], "kind": c["kind"], "name": c["name"], "note": c["comment"],
             "x": c["x"], "y": c["y"], "w": c["w"], "h": c["h"],
             "visible": c["props"][17] == 1}
        o["parent"], _, o["next"], o["child"] = c["links"]
        raw = c["spec"].get("raw", b"")
        k = c["kind"]
        if k == "image":
            o["img"] = image_spec(raw)
        elif k in ("button", "t20"):
            states = []
            for i in range(min(7, len(raw) // 288)):
                s = image_spec(raw[i * 288:(i + 1) * 288])
                states.append(s)
            o["states"] = states
            if k == "button" and len(raw) >= 2100:
                t = struct.unpack_from("<21i", raw, 2016)
                o["toggle"] = t[1] == 1
                o["draw"] = list(t[12:16])          # retângulo da imagem em relação ao botão
                o["textColors"] = [bgra(struct.pack("<i", v)) for v in t[5:12]]
        elif k == "text":
            fi = raw[0]
            o["font"] = font_table.get(fi, {"height": 9, "weight": 400})
            o["color"] = bgra(raw[76:80])
            o["align"] = struct.unpack_from("<I", raw, 80)[0]
            o["outline"] = bgra(raw[88:92])
            o["sid"] = struct.unpack_from("<i", raw, 116)[0]
        elif k == "edit":
            o["font"] = font_table.get(raw[0], {"height": 9, "weight": 400})
        elif k == "t14":
            o["kind"] = "gauge"
            o["value"] = struct.unpack_from("<f", raw, 18)[0]
            o["gw"], o["gh"] = struct.unpack_from("<2I", raw, 10)   # tamanho real da barra
        elif k == "t100":
            # caixa de mensagem: 9 pedaços da mesma textura (x0, y0, x1, y1)
            o["kind"] = "msgbox"
            f = U.cstr(raw[4:260], "latin1").lower()
            x0, y0, _, _ = struct.unpack_from("<4i", raw, 260)
            _, _, x1, y1 = struct.unpack_from("<4i", raw, 8 * 288 + 260)
            ix0, iy0, ix1, iy1 = struct.unpack_from("<4i", raw, 4 * 288 + 260)
            o["nine"] = {"file": f, "src": [x0, y0, x1 - x0, y1 - y0], "margin": [ix0 - x0, iy0 - y0, x1 - ix1, y1 - iy1]}
            used.add(f)
        elif k == "t800":
            o["kind"] = "slot"
        elif k == "t2000":
            o["kind"] = "mask"
        for key in ("img",):
            if o.get(key):
                used.add(o[key]["file"])
        for s in o.get("states", []):
            if s:
                used.add(s["file"])
        out.append(o)

    if id_offset or tex_prefix:
        for o in out:
            o["id"] += id_offset
            for k in ("parent", "next", "child"):
                if o[k] != -1:
                    o[k] += id_offset
            for im in [o.get("img"), o.get("nine")] + o.get("states", []):
                if im and im.get("file"):
                    im["file"] = tex_prefix + im["file"]
    return out, used


def save_textures(ui_dir, dst, used, json_path, out):
    os.makedirs(dst, exist_ok=True)
    missing = []
    for name in sorted(used):
        src = find_file(ui_dir, name)
        if not src:
            missing.append(name)
            continue
        png = os.path.join(dst, os.path.splitext(name)[0] + ".png")
        try:
            im = Image.open(src)
            im = im.convert("RGBA")
            if name.endswith(".bmp"):
                # .bmp da interface não tem alfa; o jogo usa preto puro como transparente
                px = im.load()
                for y in range(im.height):
                    for x in range(im.width):
                        r, g, b, a = px[x, y]
                        if r < 4 and g < 4 and b < 4:
                            px[x, y] = (0, 0, 0, 0)
            im.save(png)
        except Exception as e:  # noqa: BLE001
            missing.append(f"{name} ({e})")
    json.dump({"screen": [1024, 768], "controls": out}, open(json_path, "w"), ensure_ascii=False, separators=(",", ":"))
    print(f"{os.path.basename(json_path)}: {len(out)} controles, {len(used)} texturas, faltando {len(missing)}: {missing[:20]}")


def export_2008(game2008, proj):
    """Janelas que só existem no GameUI.UID de dez/2008 (criação, coleta, refinamento, aviso de desgaste...).
    Vão para data/ui2008.json com ids +100000 e texturas em assets/ui/orig/2008/ (os nomes de arquivo
    repetem os de 2007 com desenho diferente). A interface de 2007 continua sendo a base."""
    ui_dir = os.path.join(game2008, "resource", "UI")
    data = open(os.path.join(ui_dir, "GameUI.UID"), "rb").read()
    out, _ = convert(data, 100000, "2008/")
    old = {c["name"] for c in json.load(open(os.path.join(proj, "data", "ui.json")))["controls"]}
    by = {o["id"]: o for o in out}
    keep = set()

    def walk(i):
        while i != -1 and i in by and i not in keep:
            keep.add(i)
            walk(by[i]["child"])
            i = by[i]["next"]
    for o in out:
        if o["kind"] == "window" and o["name"] not in old:
            keep.add(o["id"])
            walk(o["child"])
    sel = [o for o in out if o["id"] in keep]
    used = set()
    for o in sel:
        for im in [o.get("img"), o.get("nine")] + o.get("states", []):
            if im and im.get("file"):
                used.add(im["file"][5:])
    # texturas desenhadas pelo código (não estão em nenhum controle): barra de combate
    used |= {f.lower() for f in os.listdir(ui_dir) if f.upper().startswith("GAGE_BT_MAIN_")}
    save_textures(ui_dir, os.path.join(proj, "assets", "ui", "orig", "2008"), used, os.path.join(proj, "data", "ui2008.json"), sel)


if __name__ == "__main__":
    if "--2008" in sys.argv:
        export_2008(sys.argv[1], sys.argv[2])
    else:
        main()
