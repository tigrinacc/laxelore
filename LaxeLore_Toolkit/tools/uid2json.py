#!/usr/bin/env python3
"""
GameUI.UID (Priston Tale 2 / LaxeLore) -> JSON.

Formato reconstruído a partir do PTGameD.exe (carregador em 0x5b9da0, fábrica de
controles em 0x5b8ec0, Load base em 0x5afd60). Tudo little-endian, sem alinhamento.

Cabeçalho (0x1c bytes): u32 versão (0x11), u32 nFontes, u32 nA (blocos de 0x200),
  u32 nC (blocos de 0x518), u32 nControles, u32 ?, u32 ?
Fontes: nFontes × 0x4c bytes  { u32 ?, char nome[64], u32 altura, u32 peso }   (aprox.)
Controle:
  u32 tipo
  base (0x29a bytes): u32 tipo, i32 x, i32 y, i32 w, i32 h, u16 id, char comentário[256] (cp949),
                      char nome[256], 132 bytes de propriedades
  u32 nEstados + nEstados × 64 bytes
  dados do tipo (tabela SPECIFIC)
  4 × i32 ligações: pai, anterior?, próximo, primeiro filho (−1 = nenhum)
"""
import json
import struct
import sys

BASE = 0x29a


class Reader:
    def __init__(self, data, pos=0):
        self.d = data
        self.p = pos

    def u32(self):
        v = struct.unpack_from("<I", self.d, self.p)[0]
        self.p += 4
        return v

    def i32(self):
        v = struct.unpack_from("<i", self.d, self.p)[0]
        self.p += 4
        return v

    def raw(self, n):
        v = self.d[self.p:self.p + n]
        if len(v) != n:
            raise EOFError(f"fim do arquivo em {self.p:#x}")
        self.p += n
        return v


def cstr(b, enc="cp949"):
    return b.split(b"\0")[0].decode(enc, "replace")


# ---------------------------------------------------------------- dados por tipo
def fixed(n):
    return lambda r: {"raw": r.raw(n)}


def t_list(r):          # 0x10000010 (lista/tabela)
    head = r.raw(0x132)
    n = r.u32()
    rows = [r.raw(0x49) for _ in range(n)]
    m = r.u32()
    cols = [r.raw(12) for _ in range(m)]
    return {"raw": head, "rows": rows, "cols": cols}


def t_40(r):            # 0x10000040
    mode = r.u32()
    extra = r.raw(0x18) if mode == 1 else r.raw(4) if mode == 0 else b""
    return {"mode": mode, "raw": extra}


def t_tree(r):          # 0x10000080 (árvore)
    head = r.raw(0x39f)
    n = r.u32()
    nodes = [r.raw(0x1c + 0x23) for _ in range(n)]
    return {"raw": head, "nodes": nodes}


def t_400(r):
    head = r.raw(0x18)
    n = r.u32()
    return {"raw": head, "items": [r.raw(0x14) for _ in range(n)]}


def t_800(r):
    head = r.raw(0x6c8)
    l1, l2 = r.u32(), r.u32()
    return {"raw": head, "s1": r.raw(l1), "s2": r.raw(l2)}


def t_8000(r):
    head = r.raw(0x20)
    n = r.u32()
    return {"raw": head, "items": [r.raw(0x124) for _ in range(n)]}


def t_11(r):
    head = r.raw(0x98)
    n = struct.unpack_from("<i", head, 0x3fc - 0x390)[0]
    return {"raw": head, "items": [r.raw(0x10c) for _ in range(max(0, n))]}


SPECIFIC = {
    0x10000010: t_list, 0x10000020: fixed(0x371), 0x10000040: t_40, 0x10000080: t_tree,
    0x10000100: fixed(0xc18), 0x10000400: t_400, 0x10000800: t_800, 0x10001000: fixed(4),
    0x10002000: fixed(0x254), 0x10008000: t_8000, 0x10010000: fixed(4), 0x10020000: fixed(0xc),
    0x10040000: fixed(0x834), 0x10080000: fixed(0x120), 0x10100000: fixed(0x33),
    0x10400000: fixed(0x7c), 0x10800000: fixed(0x8d), 0x11000000: t_11, 0x14000000: fixed(0x3a),
}
TYPE_NAMES = {
    0x10010000: "screen", 0x10020000: "window", 0x10040000: "button", 0x10080000: "image",
    0x10100000: "group", 0x10400000: "text", 0x10800000: "edit", 0x10000010: "list",
    0x10000020: "t20", 0x10000040: "t40", 0x10000080: "tree", 0x10000100: "t100",
    0x10000400: "t400", 0x10000800: "t800", 0x10001000: "t1000", 0x10002000: "t2000",
    0x10008000: "t8000", 0x11000000: "t11", 0x14000000: "t14",
}


def read_control(r):
    start = r.p
    t = r.u32()
    b = r.raw(BASE)
    bt, x, y, w, h = struct.unpack_from("<Iiiii", b, 0)
    cid = struct.unpack_from("<H", b, 20)[0]
    n = r.u32()
    states = [r.raw(64) for _ in range(n)]
    if t not in SPECIFIC:
        raise ValueError(f"tipo desconhecido {t:#x} em {start:#x}")
    spec = SPECIFIC[t](r)
    links = [r.i32() for _ in range(4)]
    return {
        "offset": start, "type": t, "kind": TYPE_NAMES.get(t, hex(t)), "id": cid,
        "name": cstr(b[278:534], "latin1"), "comment": cstr(b[22:278]),
        "x": x, "y": y, "w": w, "h": h, "props": b[534:], "states": states,
        "spec": spec, "links": links,
    }


def parse(data):
    """Cabeçalho (7 × u32): versão 0x11, nFontes, nA (0x200), nC (0x518), nControlesTotal,
    nRaiz, nGruposDeCarga. Depois: fontes, controles-raiz (tela + grupos de carga),
    pares (id do grupo, offset do bloco) e, em cada bloco: u32 nTexturas, nTexturas × 284
    { u32 id, char arquivo[256], u32 w, u32 h, u32 ?, u32 ?, u32 formato, u32 ? },
    u32 nControles e os controles do grupo."""
    r = Reader(data)
    hdr = struct.unpack_from("<7I", data, 0)
    r.p = 0x1c
    r.raw(0x200 * hdr[2])
    fonts = []
    for _ in range(hdr[1]):
        b = r.raw(0x4c)
        fonts.append({"name": cstr(b[4:68], "latin1"), "raw": b})
    r.raw(0x518 * hdr[3])
    controls = [read_control(r) for _ in range(hdr[5])]
    groups = [(r.u32(), r.u32()) for _ in range(hdr[6])]
    textures = {}
    for gid, off in groups:
        r.p = off
        for _ in range(r.u32()):
            b = r.raw(284)
            tid = struct.unpack_from("<I", b, 0)[0]
            w, h, a, bb, fmt, z = struct.unpack_from("<6I", b, 260)
            textures[tid] = {"id": tid, "file": cstr(b[4:260], "latin1"), "w": w, "h": h, "group": gid}
        for _ in range(r.u32()):
            c = read_control(r)
            c["group"] = gid
            controls.append(c)
    return hdr, fonts, controls, textures, r.p


def to_json(c):
    """Campos úteis para montar a interface (imagens e textos já decodificados)."""
    out = {k: c[k] for k in ("id", "kind", "name", "comment", "x", "y", "w", "h")}
    out["parent"], out["l1"], out["next"], out["child"] = c["links"]
    sp = c["spec"]
    raw = sp.get("raw", b"")
    if c["kind"] == "image":
        out["image"] = cstr(raw[4:260], "latin1")
        out["img"] = list(struct.unpack_from("<7i", raw, 260))
    elif c["kind"] == "button":
        out["images"] = [cstr(raw[i:i + 256], "latin1") for i in range(0, len(raw) - 255, 4)
                         if raw[i:i + 1].isalpha() and (i == 0 or raw[i - 1] == 0)][:6]
    out["props_hex"] = c["props"].hex()
    out["spec_hex"] = raw.hex() if isinstance(raw, (bytes, bytearray)) else ""
    return out


if __name__ == "__main__":
    data = open(sys.argv[1], "rb").read()
    hdr, fonts, controls, textures, end = parse(data)
    print("header", hdr, "controles", len(controls), "texturas", len(textures), "fim", end, "de", len(data), file=sys.stderr)
    if len(sys.argv) > 2:
        json.dump({"header": hdr, "fonts": [f["name"] for f in fonts], "textures": textures,
                   "controls": [to_json(c) for c in controls]},
                  open(sys.argv[2], "w"), ensure_ascii=False, indent=0)
