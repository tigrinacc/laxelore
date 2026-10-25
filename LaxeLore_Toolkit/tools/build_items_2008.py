#!/usr/bin/env python3
"""
build_items_2008 — itens do cliente LaxeLore de dez/2008 (korea Param.pda) para o projeto Godot.

  build_items_2008.py BIG_ROOT GODOT_PROJECT_DIR [--no-models] [--force]

Tabelas (offsets em bytes, little-endian):
  Item (692): +0 id, +8 nome (64, CP949), +72 descrição (512), +584 modelo (Object/Item/<id>.nif),
      +588 textura, +592 categoria (11100 espada, 10200 armadura... = família de 2007), +596 osso da mão
      direita (32), +628 osso da esquerda (32), +660 ícone, +676 som.
  ITEM_N (212): +0 id, +8 u16 nível exigido, +11 u8 grupo (1 equipamento, 2 consumível, 3 livro...),
      +12 u8 classe do item (2 lança, 3 duas mãos, 4 uma mão, 5 escudo, 6 acessório, 7 pesado, 8 leve,
      9 robe, 10 anel/colar, 11 consumível, 14 material...), +13 u8 tipo (1 espada, 2 machado, 3 martelo,
      4 garra, 5 foice, 6 lança, 7 arco, 8 cajado, 9 escudo, 10 corpo, 11 mãos, 12 pés, 13 tiara, 14 cinto,
      15 anel, 16 colar, 17 joia, 24 manto, 18 poção...), +18 u16 durabilidade, +20 u8 pilha máxima,
      +24 u32 preço, +40 u16 peso, +44 u8 encaixe (1 mão, 8 corpo), +62 u8 nível de novo.
      +88: até 5 blocos de 24 bytes de atributo: u16 código (StateEffect), u8 1 = valor base / 0 = opção em %,
      +6 i32 valor, +10 i32 2º valor (máximo do dano), +20 u32 duração em ms (comidas).
  IconImage (16): +0 ícone, +8 célula (coluna | linha << 16), +12 folha (UI/Item/<folha>.DDS, 1024 px, 64 px por ícone).
  SkinModel (20): +0 código (x0xx homem, x1xx mulher), +8 malha (Object/PC/1121xxxx homem, 1122xxxx mulher),
  +12 textura (1221xxxx/1222xxxx), +16 ícone (às vezes 0). A peça sai do ícone do item: 1321dddd -> 1121dddd/1122dddd.
  NPCShop (412): +0 id da loja, +12 pares (u32 item, u32 quantidade).
  StateEffect (556): +0 código, +12 nome (32), +44 texto em %, +300 texto do valor fixo.
  CreateCharacter (56): +0 classe, +12/+24/+36 itens iniciais.

Gera (substitui os itens de 2007):
  data/items.json, data/shops_by_title.json (lojas originais por título do NPC), data/stat_names.json, data/creation.json (itens iniciais)
  assets/items/<modelo>.glb, assets/icons/<ícone>.png, assets/parts/<peça>.glb (corpo masculino e feminino)
"""
import argparse
import json
import re
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from nif2gltf import Converter, FileIndex   # noqa: E402
from map2gltf import find_ci   # noqa: E402
from build_2008 import Tables, ko, u32   # noqa: E402
from item_names_2008_pt import item_name, DESC_PT   # noqa: E402

# (classe do item, tipo) -> (kind, slot, attack_type, stance, duas mãos)
EQUIP = {
    (4, 1): ("one-hand sword", "weapon", 2, 2, False), (3, 1): ("two-hand sword", "weapon", 6, 3, True),
    (4, 2): ("one-hand axe", "weapon", 3, 2, False), (3, 2): ("two-hand axe", "weapon", 7, 3, True),
    (4, 3): ("one-hand mace", "weapon", 4, 2, False), (3, 3): ("two-hand hammer", "weapon", 8, 3, True),
    (4, 4): ("claw", "weapon", 5, 2, False), (3, 5): ("scythe", "weapon", 9, 3, True),
    (2, 6): ("javelin", "weapon", 14, 5, False), (3, 7): ("bow", "weapon", 15, 6, True),
    (3, 8): ("staff", "weapon", 17, 8, True), (5, 9): ("shield", "shield", 0, 0, False),
    (7, 10): ("armor", "body", 0, 0, False), (7, 11): ("gauntlet", "arms", 0, 0, False), (7, 12): ("sabaton", "feet", 0, 0, False),
    (8, 10): ("light armor", "body", 0, 0, False), (8, 11): ("light gloves", "arms", 0, 0, False),
    (8, 12): ("light boots", "feet", 0, 0, False),
    (9, 10): ("robe", "body", 0, 0, False), (9, 11): ("glove", "arms", 0, 0, False), (9, 12): ("boots", "feet", 0, 0, False),
    (6, 13): ("circlet", "head", 0, 0, False), (6, 14): ("belt", "belt", 0, 0, False),
    (10, 15): ("ring", "ring", 0, 0, False), (10, 16): ("amulet", "amulet", 0, 0, False),
    (10, 17): ("sheltom", "sheltom", 0, 0, False), (6, 24): ("mantle", "", 0, 0, False),
}
# PROJETO: quem veste cada linha de armadura (classes base). Armas não têm restrição.
ARMOR_CLASSES = {7: [1, 2, 5], 8: [3, 4, 6], 9: [7, 8]}
# 2007: modelo de item no chão (efeito 42108xxx), velocidade e alcance por tipo (mediana dos itens de 2007)
GROUND = {"one-hand sword": "42108605", "two-hand sword": "42108605", "one-hand axe": "42108606", "two-hand axe": "42108606",
          "one-hand mace": "42108607", "two-hand hammer": "42108607", "claw": "42108608", "bow": "42108609",
          "javelin": "42108610", "scythe": "42108611", "staff": "42108612", "shield": "42108613",
          "armor": "42108602", "light armor": "42108602", "robe": "42108602", "gauntlet": "42108603",
          "light gloves": "42108603", "glove": "42108603", "sabaton": "42108604", "light boots": "42108604",
          "boots": "42108604", "circlet": "42108601", "belt": "42108614", "ring": "42108614", "amulet": "42108614",
          "sheltom": "42108614", "mantle": "42108614", "health potion": "42108621", "mana potion": "42108622"}
SPEED = {"one-hand sword": 1000, "two-hand sword": 850, "one-hand axe": 950, "two-hand axe": 800, "one-hand mace": 900,
         "two-hand hammer": 750, "claw": 1200, "scythe": 850, "javelin": 800, "bow": 800, "staff": 850}
RANGE = {"one-hand sword": 3, "two-hand sword": 3, "one-hand axe": 3, "two-hand axe": 3, "one-hand mace": 3,
         "two-hand hammer": 3, "claw": 2, "scythe": 3, "javelin": 7.5, "bow": 10, "staff": 3}

# códigos de atributo (StateEffect) em português, para o tooltip
STAT_PT = {
    10000: "Força", 10010: "Agilidade", 10020: "Vitalidade", 10030: "Inteligência", 10040: "Sabedoria",
    10050: "Ataque", 10051: "Ataque físico", 10052: "Ataque corpo a corpo", 10053: "Ataque à distância",
    10054: "Ataque mágico", 10060: "Defesa", 10061: "Defesa física", 10062: "Defesa corpo a corpo",
    10063: "Defesa à distância", 10064: "Defesa mágica", 10070: "Dano extra", 10071: "Dano físico extra",
    10072: "Dano corpo a corpo extra", 10073: "Dano à distância extra", 10074: "Dano mágico extra",
    10100: "Crítico", 10110: "Acerto", 10120: "Evasão", 10130: "Acerto mágico", 10140: "Resistência mágica",
    10150: "Bloqueio", 10151: "Chance de golpe duplo", 10160: "Velocidade de ataque", 10170: "Velocidade de movimento",
    10180: "Alcance", 10190: "HP máximo", 10200: "MP máximo", 10210: "Regeneração de HP", 10220: "Regeneração de MP",
    10230: "Dano de fogo", 10240: "Resistência a fogo", 10250: "Dano de água", 10260: "Resistência a água",
    10270: "Dano de terra", 10280: "Resistência a terra", 10290: "Dano de vento", 10300: "Resistência a vento",
    10310: "Ameaça", 10320: "Experiência", 10321: "Experiência extra", 10330: "Limite de peso",
    11000: "Recupera HP", 11001: "Recupera HP (10 s)", 11010: "Recupera MP", 11011: "Recupera MP (10 s)",
    11100: "Teleporte", 12020: "Ressurreição", 13120: "Dano corpo a corpo", 13130: "Dano à distância",
    13140: "Dano mágico", 13200: "Livro de skill",
}
ATTR_IDX = {10000: 0, 10020: 1, 10010: 2, 10030: 3, 10040: 4}   # Força, Vitalidade, Agilidade, Inteligência, Espírito
RESIST_IDX = {10280: 0, 10260: 1, 10240: 2, 10300: 3}           # terra, água, fogo, vento (ordem de 2007)
# título do NPC (coreano) -> loja (NPCShop)
SHOP_OF_TITLE = {"일반 무기 상인": 1100, "고급 무기 상인": 1101, "무기구 상인": 1100, "중갑 상인": 1200, "경갑 상인": 1201,
                 "로브 상인": 1202, "액세서리 상인": 1300, "잡화 상인": 1400, "제작 기술자": 1500, "레시피상인": 1600}


def stat_blocks(r):
    out = []
    for b in range(5):
        o = 88 + 24 * b
        code = struct.unpack_from("<H", r, o)[0]
        if not code:
            continue
        v1, v2 = struct.unpack_from("<ii", r, o + 6)
        out.append({"code": code, "base": r[o + 2] == 1, "v1": v1, "v2": v2,
                    "ms": struct.unpack_from("<I", r, o + 20)[0]})
    return out


def apply_stats(it, blocks):
    attr = [0] * 5
    resist = [0] * 4
    eff = []
    for b in blocks:
        c, v1, v2, base = b["code"], b["v1"], b["v2"], b["base"]
        eff.append([c, 0 if base else 1, v1, v2])
        if c in (13120, 13130):
            it["atk_min"], it["atk_max"] = min(v1, v2), max(v1, v2)
        elif c == 13140:
            it["magic"] = (v1 + v2) // 2
            it["magic_min"], it["magic_max"] = v1, v2
        elif c in ATTR_IDX:
            attr[ATTR_IDX[c]] += v1
        elif c in RESIST_IDX:
            resist[RESIST_IDX[c]] += v1
        elif c == 10060:
            it["defense" if base else "defense_pct"] = it.get("defense" if base else "defense_pct", 0) + v1
        elif c in (10050, 10051, 10052, 10053, 10070, 10071, 10072, 10073):
            if not base:
                it["damage_pct"] = it.get("damage_pct", 0) + v1
        elif c == 10100:
            it["crit"] = it.get("crit", 0) + v1
        elif c == 10110:
            it["attack_rating"] = it.get("attack_rating", 0) + v1
        elif c == 10120:
            it["avoid"] = it.get("avoid", 0) + v1
        elif c == 10150:
            it["block"] = it.get("block", 0) + v1
        elif c == 10170:
            it["move_speed"] = it.get("move_speed", 0) + v1
        elif c == 10190:
            it["add_hp"] = it.get("add_hp", 0) + v1
        elif c == 10200:
            it["add_mp"] = it.get("add_mp", 0) + v1
        elif c == 10210:
            it["hp_regen"] = it.get("hp_regen", 0) + v1
        elif c == 10220:
            it["mp_regen"] = it.get("mp_regen", 0) + v1
        elif c == 10330:
            it["carry"] = it.get("carry", 0) + v1
        elif c in (11000, 11001):
            it["hp"] = float(v1)
        elif c in (11010, 11011):
            it["mp"] = float(v1)
        elif c == 11100:
            it["teleport_map"] = v1
    if any(attr):
        it["attr_bonus"] = attr
    it["ring"] = resist
    it["effects"] = eff
    return it


def icon_cells(T):
    out = {}
    for r in T.rows("IconImage"):
        iid, _, cell, sheet = struct.unpack_from("<4I", r)
        out[iid] = (sheet, cell & 0xFFFF, cell >> 16)
    return out


def export_icons(res, proj, cells, wanted):
    from PIL import Image
    udir = find_ci(os.path.join(res, "UI"), "Item")
    sheets = {}
    out_dir = os.path.join(proj, "assets", "icons")
    os.makedirs(out_dir, exist_ok=True)
    ok = set()
    for ic in sorted(wanted):
        c = cells.get(ic)
        if not c:
            continue
        sheet, col, row = c
        if sheet not in sheets:
            src = find_ci(udir, f"{sheet}.DDS") if udir else None
            sheets[sheet] = Image.open(src).convert("RGBA") if src else None
        img = sheets[sheet]
        if img is None:
            continue
        img.crop((col * 64, row * 64, col * 64 + 64, row * 64 + 64)).save(os.path.join(out_dir, f"{ic}.png"))
        ok.add(ic)
    return ok


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("big_root")
    ap.add_argument("project")
    ap.add_argument("--no-models", action="store_true")
    ap.add_argument("--force", action="store_true")
    a = ap.parse_args()
    res = os.path.join(a.big_root, "resource")
    proj = a.project
    T = Tables(res)
    files = FileIndex(res)
    names = {u32(r, 0): r for r in T.rows("Item")}
    items = {}
    for r in T.rows("ITEM_N"):
        iid = u32(r, 0)
        row = names.get(iid)
        if row is None:
            continue
        name_ko = ko(row[8:72])
        if name_ko.startswith("드랍용") or iid == 0:   # modelos genéricos de item no chão, "mãos vazias"
            continue
        group, cls, typ = r[11], r[12], r[13]
        dko = ko(row[72:584])
        it = {"name": item_name(name_ko), "name_ko": name_ko, "desc_ko": dko, "desc_pt": DESC_PT.get(dko, ""),
              "req_level": struct.unpack_from("<H", r, 8)[0], "durability": struct.unpack_from("<H", r, 18)[0],
              "stack": r[20], "price": u32(r, 24), "weight": struct.unpack_from("<H", r, 40)[0],
              "category": u32(row, 592), "group": group, "class_code": cls, "type_code": typ,
              "kind": "misc", "slot": "", "two_handed": False}
        eq = EQUIP.get((cls, typ))
        if group == 1 and eq:
            kind, slot, atype, stance, two = eq
            it.update(kind=kind, slot=slot, two_handed=two)
            if slot == "weapon":
                it.update(attack_type=atype, stance=stance, speed=SPEED.get(kind, 1000), range=RANGE.get(kind, 3))
            if cls in ARMOR_CLASSES:
                it["classes"] = ARMOR_CLASSES[cls]
            it["tier"] = 1 + it["req_level"] // 6
        apply_stats(it, stat_blocks(r))
        if group == 2 and typ == 18 and (it.get("hp", 0) > 0 or it.get("mp", 0) > 0):
            it.update(kind="health potion" if it.get("hp", 0) >= it.get("mp", 0) else "mana potion", slot="potion")
        elif typ == 25:
            it["kind"] = "skillbook"
            m = re.match(r"Livro: (.+) \(nível (\d+)\)", it["name"])
            if m and not it["desc_pt"]:
                it["desc_pt"] = f"Ensina {m.group(1)} no nível {m.group(2)}."
        elif typ in (23, 26, 27) or cls == 14:
            it["kind"] = "material"
        elif cls == 12:
            it["kind"] = "quest"
        model, icon = u32(row, 584), u32(row, 660)
        if icon:
            it["icon"] = str(icon)
        if model and it["slot"] in ("weapon", "shield"):
            it["model"] = str(model)
            bone = ko(row[596:628])
            if bone and bone != "0":
                it["bone"] = bone
        if it["slot"] in ("body", "arms", "feet") and str(icon).startswith("1321"):
            code = str(icon)[4:]
            it["part_code"] = code
            it["part_models"] = ["1121" + code, "1122" + code]
        if it["kind"] in GROUND:
            it["ground"] = GROUND[it["kind"]]
        else:
            it["ground"] = "42108623"
        items[str(iid)] = it

    # ícones
    wanted = {int(v["icon"]) for v in items.values() if v.get("icon")}
    got = export_icons(res, proj, icon_cells(T), wanted)
    for v in items.values():
        if v.get("icon") and int(v["icon"]) not in got:
            del v["icon"]
    # modelos de arma/escudo e peças de armadura (dos dois gêneros)
    if not a.no_models:
        idir = find_ci(os.path.join(res, "Object"), "Item")
        pdir = find_ci(os.path.join(res, "Object"), "PC")
        os.makedirs(os.path.join(proj, "assets", "items"), exist_ok=True)
        os.makedirs(os.path.join(proj, "assets", "parts"), exist_ok=True)
        for m in sorted({v["model"] for v in items.values() if v.get("model")}):
            out = os.path.join(proj, "assets", "items", f"{m}.glb")
            nif = files.find(f"{m}.nif", near=idir)
            if nif and (a.force or not os.path.exists(out)):
                try:
                    Converter(files).convert(nif, name=m).write_glb(out)
                except Exception as e:   # noqa: BLE001
                    print("  modelo", m, "falhou:", e)
        parts = {p for v in items.values() for p in v.get("part_models", [])}
        parts |= {"11212000", "11214000", "11216000", "11222000", "11224000", "11226000"}   # sem armadura
        for p in sorted(parts):
            out = os.path.join(proj, "assets", "parts", f"{p}.glb")
            nif = files.find(f"{p}.nif", near=pdir)
            if nif and (a.force or not os.path.exists(out)):
                try:
                    Converter(files).convert(nif, name=p).write_glb(out)
                except Exception as e:   # noqa: BLE001
                    print("  peça", p, "falhou:", e)
    for v in items.values():
        if v.get("model") and not os.path.exists(os.path.join(proj, "assets", "items", v["model"] + ".glb")):
            del v["model"]
        pm = v.pop("part_models", None)
        if pm and not all(os.path.exists(os.path.join(proj, "assets", "parts", p + ".glb")) for p in pm):
            v.pop("part_code", None)
    json.dump(items, open(os.path.join(proj, "data", "items.json"), "w"), indent=1, ensure_ascii=False)

    # lojas originais por título do NPC
    shops = {}
    for r in T.rows("NPCShop"):
        sid = u32(r, 0)
        lst = []
        for o in range(12, len(r) - 7, 8):
            i = u32(r, o)
            if i and i != 0xCDCDCDCD and str(i) in items and str(i) not in lst:
                lst.append(str(i))
        shops[sid] = lst
    by_title = {t: shops.get(s, []) for t, s in SHOP_OF_TITLE.items()}
    json.dump({"_nota": "Lojas originais (NPCShop do cliente 2008) por título do NPC em coreano.", **by_title},
              open(os.path.join(proj, "data", "shops_by_title.json"), "w"), indent=1, ensure_ascii=False)

    json.dump({"_nota": "Nomes dos códigos de StateEffect (atributos de item) em português.",
               **{str(k): v for k, v in STAT_PT.items()}},
              open(os.path.join(proj, "data", "stat_names.json"), "w"), indent=1, ensure_ascii=False)
    # aplica as lojas aos NPCs já gerados (build_2008.py faz o mesmo nas próximas execuções)
    npath = os.path.join(proj, "data", "npcs.json")
    if os.path.exists(npath):
        nj = json.load(open(npath))
        for k, n in nj.items():
            if not k.startswith("_") and isinstance(n, dict) and n.get("title_ko") in by_title:
                n["shop"] = by_title[n["title_ko"]]
        json.dump(nj, open(npath, "w"), indent=1, ensure_ascii=False)

    # itens iniciais (CreateCharacter); classes sem linha na tabela recebem um conjunto PROJETO
    start = {}
    for r in T.rows("CreateCharacter"):
        cid = u32(r, 0)
        ids = [str(u32(r, o)) for o in (12, 24, 36) if u32(r, o) and str(u32(r, o)) in items]
        start[cid] = ids
    project = {2: ["1113000", "2111001", "2113001"], 5: ["1111000", "1191000", "2111001", "2113001"],
               6: ["1131000", "1191000", "2121001", "2123001"]}
    for cid, ids in project.items():
        if not start.get(cid):
            start[cid] = [i for i in ids if i in items]
    pots = sorted((v for v in items.values() if v["slot"] == "potion"), key=lambda v: (v.get("price", 0)))
    hp = next((k for k, v in items.items() if v["slot"] == "potion" and v["kind"] == "health potion"
               and "리파인" not in v["name_ko"] and v.get("hp", 0) > 0), None)
    mp = next((k for k, v in items.items() if v["slot"] == "potion" and v["kind"] == "mana potion"
               and "리파인" not in v["name_ko"] and v.get("mp", 0) > 0), None)
    cpath = os.path.join(proj, "data", "creation.json")
    cr = json.load(open(cpath))
    for c in cr["classes"]:
        c["start_items"] = start.get(c["id"], []) + ([hp] * 3 if hp else []) + ([mp] * 2 if mp else [])
    cr["genders"]["woman"]["part_prefix"] = "1122"
    cr["genders"]["woman"]["body"] = {"body": "11222000", "arms": "11224000", "feet": "11226000"}
    cr["genders"]["man"]["part_prefix"] = "1121"
    cr["genders"]["man"]["body"] = {"body": "11212000", "arms": "11214000", "feet": "11216000"}
    json.dump(cr, open(cpath, "w"), indent=1, ensure_ascii=False)
    n_eq = sum(1 for v in items.values() if v["slot"] not in ("", "potion"))
    print(f"itens: {len(items)} ({n_eq} equipamentos), ícones: {len(got)}, lojas: {len(shops)}, "
          f"poções iniciais: {hp}/{mp}")


if __name__ == "__main__":
    main()
