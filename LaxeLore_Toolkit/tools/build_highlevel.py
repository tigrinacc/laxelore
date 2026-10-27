#!/usr/bin/env python3
"""
PROJETO — conteúdo do nível 40 ao 100 (o cliente de 2008 para por volta do 40).

Gera, a partir do que já existe nos dados do jogo:
  * itens de nível alto: para cada linha de equipamento (armas, armaduras, escudos, luvas, botas, tiaras,
    anéis, colares, cintos) novos níveis a cada 5 níveis até o 100, com os números extrapolados em linha
    reta a partir dos dois últimos itens da linha, o mesmo modelo 3D e o ícone tingido com a cor do nível;
  * monstros de elite: versões mais fortes (maiores e tingidas) dos monstros de cada zona de nível alto,
    com atributos pela mesma estimativa usada nos monstros de 2008 e exp/ouro pela tabela do jogo (até 130);
  * zonas de nível alto: as spawns da Ilha dos Espíritos Malignos, Floresta Canção da Tempestade, Catacumbas,
    passagens e cavernas trocam os monstros originais pelas versões de elite; as Catacumbas e cavernas
    ganham entrada pelo Guardião dos Abismos (NPC novo em Mioden).

Pode rodar de novo à vontade: tudo que ele gerou antes é apagado e refeito (marca "projeto": "highlevel").

Uso: python3 build_highlevel.py [pasta do projeto Godot]
"""
import json
import os
import sys

from PIL import Image

PROJ = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "LaxeLore")
DATA = os.path.join(PROJ, "data")
ICONS = os.path.join(PROJ, "assets", "icons")
MARK = "highlevel"

JOB_PROFILE = {   # igual ao build_2008.py
    "melee": [1.0, 1.05, 0.75, 0.3, 0.33],
    "tank": [1.0, 1.6, 0.6, 0.3, 0.35],
    "agile": [1.0, 0.85, 1.4, 0.32, 0.33],
    "archer": [1.0, 0.95, 1.45, 0.34, 0.36],
    "mage": [1.0, 1.55, 1.95, 2.6, 2.65],
}


def estimate_attrs(level, job):
    s = 6 + 2.2 * max(1, level)
    return [max(5, int(round(s * k))) for k in JOB_PROFILE.get(job, JOB_PROFILE["melee"])]


def load(name):
    with open(os.path.join(DATA, name), encoding="utf-8") as f:
        return json.load(f)


def save(name, obj):
    with open(os.path.join(DATA, name), "w", encoding="utf-8") as f:
        json.dump(obj, f, ensure_ascii=False, indent=1)


# ============================================================================ itens
# nível do bando (1..12): 41-45 → 1 ... 96-100 → 12. Adjetivo (m, f, m pl., f pl.) e cor do ícone.
TIERS = [
    (("Rúnico", "Rúnica", "Rúnicos", "Rúnicas"), (90, 150, 255)),
    (("Celeste", "Celeste", "Celestes", "Celestes"), (110, 230, 255)),
    (("Dracônico", "Dracônica", "Dracônicos", "Dracônicas"), (255, 80, 60)),
    (("Lendário", "Lendária", "Lendários", "Lendárias"), (255, 200, 60)),
    (("Ancestral", "Ancestral", "Ancestrais", "Ancestrais"), (110, 220, 110)),
    (("Abissal", "Abissal", "Abissais", "Abissais"), (170, 90, 255)),
    (("Sagrado", "Sagrada", "Sagrados", "Sagradas"), (245, 245, 255)),
    (("Divino", "Divina", "Divinos", "Divinas"), (255, 235, 150)),
    (("Eterno", "Eterna", "Eternos", "Eternas"), (60, 230, 200)),
    (("Primordial", "Primordial", "Primordiais", "Primordiais"), (255, 140, 40)),
    (("Imortal", "Imortal", "Imortais", "Imortais"), (255, 80, 200)),
    (("Supremo", "Suprema", "Supremos", "Supremas"), (255, 215, 0)),
]

# tipo → (substantivo, gênero: 0 m, 1 f, 2 m pl., 3 f pl.)
NOUNS = {
    "one-hand sword": ("Espada", 1), "two-hand sword": ("Espadão", 0), "one-hand axe": ("Machado", 0),
    "two-hand axe": ("Machado Duplo", 0), "one-hand mace": ("Martelo", 0), "two-hand hammer": ("Marreta", 1),
    "javelin": ("Lança", 1), "claw": ("Garra", 1), "scythe": ("Foice", 1), "staff": ("Cajado", 0),
    "bow": ("Arco", 0), "shield": ("Escudo", 0), "armor": ("Armadura", 1), "light armor": ("Armadura Leve", 1),
    "robe": ("Robe", 0), "gauntlet": ("Manoplas", 3), "glove": ("Luvas", 3), "light gloves": ("Luvas Leves", 3),
    "boots": ("Sapatos", 2), "light boots": ("Botas Leves", 3), "sabaton": ("Botas", 3), "circlet": ("Tiara", 1),
    "ring": ("Anel", 0), "amulet": ("Colar", 0), "belt": ("Cinto", 0),
}
# linhas que repetem o tipo de outra: o substantivo muda para não ficar com nomes iguais
LINE_NOUN = {"21111": ("Armadura Pesada", 1), "21131": ("Grevas", 3), "21121": ("Manoplas Pesadas", 3)}

# campos numéricos que crescem com o nível (o resto fica igual ao último item da linha)
GROW = {"atk_min", "atk_max", "magic", "magic_min", "magic_max", "defense", "block", "attack_rating", "absorb",
        "avoid", "add_hp", "add_mp", "hp", "mp", "price", "durability", "carry", "crit", "hp_regen", "mp_regen",
        "req_str"}
# o ataque cresce 40% mais rápido que a reta dos últimos itens (os monstros de elite ganham vida mais rápido)
ATK_BOOST = 1.4
ATK_KEYS = {"atk_min", "atk_max", "magic", "magic_min", "magic_max"}
CAP = {"crit": 25, "block": 40, "durability": 400}
SLOTS = {"weapon", "shield", "body", "arms", "feet", "head", "ring", "amulet", "belt"}


def band(level):
    return max(1, min(12, (level - 41) // 5 + 1))


def tint_icon(src, dst, color):
    im = Image.open(src).convert("RGBA")
    px = im.load()
    cr, cg, cb = color
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            lum = (0.3 * r + 0.59 * g + 0.11 * b) / 255.0
            k = 0.6
            nr = int(r * (1 - k) + min(255, cr * lum * 1.35) * k)
            ng = int(g * (1 - k) + min(255, cg * lum * 1.35) * k)
            nb = int(b * (1 - k) + min(255, cb * lum * 1.35) * k)
            px[x, y] = (min(255, nr), min(255, ng), min(255, nb), a)
    im.save(dst)


def lin(top, prev, dl_prev, dl):
    slope = max(0.0, (top - prev) / dl_prev) if dl_prev > 0 else 0.0
    return top + slope * dl


def build_items(items):
    for k in [k for k, v in items.items() if v.get("projeto") == MARK]:
        del items[k]
    for f in os.listdir(ICONS):
        if "_hl" in f:
            os.remove(os.path.join(ICONS, f))

    lines = {}
    for iid, it in items.items():
        if it.get("slot") in SLOTS and it.get("req_level", 0) > 0 and it.get("price", 0) > 0 and len(iid) == 7:
            lines.setdefault(iid[:5], []).append((it["req_level"], iid))
    made = 0
    icon_cache = {}
    for line, lst in sorted(lines.items()):
        lst.sort()
        top_lv, top_id = lst[-1]
        top = items[top_id]
        if top_lv < 30 or not top.get("icon") or (top.get("slot") in ("weapon", "shield") and not top.get("model")):
            continue   # sem arte no cliente: não vale criar níveis novos
        top = items[top_id]
        prev_lv, prev_id = lst[-2] if len(lst) > 1 else (0, None)
        prev = items[prev_id] if prev_id else {}
        dlp = top_lv - prev_lv
        noun, gender = LINE_NOUN.get(line, NOUNS.get(top.get("kind"), (top["name"].split()[0], 0)))
        next_num = int(top_id[5:]) + 1
        lv = top_lv + 5
        while lv <= 100:
            nid = f"{line}{next_num:02d}"
            while nid in items:
                next_num += 1
                nid = f"{line}{next_num:02d}"
            dl = lv - top_lv
            b = band(lv)
            adj, color = TIERS[b - 1]
            it = json.loads(json.dumps(top))
            it["name"] = f"{noun} {adj[gender]}"
            it["name_ko"] = f"{top.get('name_ko', '')} +{dl}"
            it["req_level"] = lv
            it["desc_ko"] = "0"
            it["desc_pt"] = f"Equipamento de nível {lv} (PROJETO do LaxeLore: o jogo de 2008 terminava no nível 40)."
            it["tier"] = top.get("tier", 1) + b
            it["projeto"] = MARK
            it["tint"] = [round(c / 255.0, 3) for c in color]
            for key in GROW:
                if isinstance(top.get(key), (int, float)) and top.get(key):
                    p = prev.get(key, 0) if isinstance(prev.get(key), (int, float)) else 0
                    if key == "price":
                        v = max(lin(top[key], p, dlp, dl), top[key] * (1 + 0.12 * dl / 5))
                    elif not p:
                        v = top[key] * lv / max(1, top_lv)
                    else:
                        v = lin(top[key], p, dlp, dl * (ATK_BOOST if key in ATK_KEYS else 1))
                    v = int(round(v))
                    if key in CAP:
                        v = min(v, max(CAP[key], top[key]))
                    it[key] = v
            if top.get("weight"):
                it["weight"] = min(top["weight"] * 2, top["weight"] + b)
            # efeitos (o que o jogo realmente soma): extrapola cada valor pelo mesmo efeito no item anterior
            pe = {e[0]: e for e in prev.get("effects", [])}
            new_eff = []
            for e in top.get("effects", []):
                e = list(e)
                q = pe.get(e[0])
                for i in (2, 3):
                    if i < len(e) and e[i]:
                        pv = q[i] if q and i < len(q) else 0
                        boost = ATK_BOOST if e[0] in (13120, 13140) else 1
                        v = lin(e[i], pv, dlp, dl * boost) if pv else e[i] * lv / max(1, top_lv)
                        if e[0] == 10100:      # crítico
                            v = min(v, 25)
                        e[i] = int(round(v))
                new_eff.append(e)
            it["effects"] = new_eff
            icon = top.get("icon", "")
            if icon:
                src = os.path.join(ICONS, icon + ".png")
                nicon = f"{icon}_hl{b}"
                if os.path.exists(src):
                    if nicon not in icon_cache:
                        tint_icon(src, os.path.join(ICONS, nicon + ".png"), color)
                        icon_cache[nicon] = True
                    it["icon"] = nicon
            items[nid] = it
            made += 1
            next_num += 1
            lv += 5
    return made


# ============================================================================ monstros e zonas
# mapa → (pasta, nível mín., nível máx., nome, cor, nível para entrar)
ZONES = [
    (50001, "EvilSpiritIsland", 40, 55, "Infernal", (1.0, 0.6, 0.55), 40),
    (50002, "StormSongForest", 55, 70, "da Tempestade", (0.65, 0.78, 1.1), 55),
    (40004, "Catacomb1", 70, 78, "Ancestral", (0.8, 1.0, 0.72), 70),
    (40005, "Catacomb2", 78, 86, "Sepulcral", (0.72, 0.9, 0.62), 78),
    (40009, "SpiritPassage", 86, 90, "Espectral", (0.75, 0.95, 1.15), 86),
    (40010, "SpiritCave", 90, 94, "Espectral", (0.7, 0.9, 1.2), 90),
    (50003, "EvilPassage", 94, 97, "Abissal", (0.85, 0.6, 1.15), 94),
    (50004, "EvilCave", 97, 100, "Abissal", (0.8, 0.5, 1.2), 97),
]
ELITE_BASE = 100000   # id da elite = zona × 100000 + id do monstro original
# mapas normais (com porto e quests de nível baixo) viram zona alta numa CÓPIA: mesmo cenário, outro id e outro arquivo
# de monstros; o original continua com os monstros e as quests de sempre (Ilha dos Espíritos Malignos: nível 5 a 23).
COPIES = {50001: (60001, "EvilSpiritIsland_hl", "Infernal"), 50002: (60002, "StormSongForest_hl", "Furiosa")}


def zone_map(mid):
    return COPIES[mid][0] if mid in COPIES else mid


def build_monsters(mons, explv):
    for k in [k for k, v in mons.items() if v.get("projeto") == MARK]:
        del mons[k]
    total = 0
    for zi, (mid, folder, lo, hi, adj, color, _) in enumerate(ZONES, start=1):
        path = os.path.join(DATA, f"{folder}_spawns.json")
        spawns = json.load(open(path, encoding="utf-8"))
        if mid in COPIES:
            path = os.path.join(DATA, f"{COPIES[mid][1]}_spawns.json")
        bases = []
        for s in spawns:
            base = str(int(s["monster_id"]) % ELITE_BASE)
            s["monster_id"] = int(base)
            if base in mons:
                bases.append(base)
        if not bases:
            continue
        lvs = [mons[b]["level"] for b in bases]
        a, bmax = min(lvs), max(lvs)
        for s in spawns:
            base = str(s["monster_id"])
            if base not in mons:
                continue
            m = mons[base]
            t = (m["level"] - a) / (bmax - a) if bmax > a else 0.5
            lv = int(round(lo + t * (hi - lo)))
            eid = str(zi * ELITE_BASE + int(base))
            if eid not in mons:
                e = json.loads(json.dumps(m))
                e["name"] = f"{m['name']} {adj}"
                e["name_ko"] = f"{m.get('name_ko', '')} (정예)"
                e["level"] = lv
                e["attrs"] = estimate_attrs(lv, m.get("job", "melee"))
                e["attrs_source"] = "projeto"
                lvd = explv.get(str(lv), {})
                e["exp"] = lvd.get("exp", m.get("exp", 0))
                e["gold"] = lvd.get("gold", m.get("gold", 0))
                e["scale"] = round(m.get("scale", 1) * 1.15, 3)
                e["radius"] = round(m.get("radius", 1) * 1.15, 3)
                e["tint"] = list(color)
                # elites batem mais forte (a defesa das armaduras novas engoliria o ataque desarmado) e têm um pouco menos de vida
                e["dmg_mult"] = round(1 + lv / 10, 2)
                e["hp_mult"] = 0.8
                e["base"] = base
                e["elite"] = True
                e["projeto"] = MARK
                mons[eid] = e
                total += 1
            s["monster_id"] = int(eid)
            s["name"] = mons[eid]["name"]
        json.dump(spawns, open(path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    return total


GUARDIAN = "49901"


def build_world(world, npcs, texts):
    # cópias das zonas que eram mapas normais (só o Darion leva até elas)
    for src, (cid, stem, adj) in COPIES.items():
        orig = world["maps"][str(src)]
        port = next((p for p in world.get("portals", {}).values() if p.get("map") == src), None)
        cp = {k: json.loads(json.dumps(v)) for k, v in orig.items() if k not in ("ports", "npcs")}
        cp.update({"id": cid, "name": f"{orig['name']} ({adj})", "npcs": [], "spawns": stem, "gm_only": True, "high_zone": True,
                   "entry": list(port["arrival"]) if port else None, "projeto": MARK})
        world.setdefault("gm_maps", {})[str(cid)] = cp
        orig.pop("high_zone", None)
    world["high_zones"] = [{"map": zone_map(mid), "min_level": need, "name": None} for (mid, _, _, _, _, _, need) in ZONES]
    names = {}
    for sect in ("maps", "gm_maps"):
        for k, m in world.get(sect, {}).items():
            names[int(k)] = m["name"]
    for z in world["high_zones"]:
        z["name"] = names.get(z["map"], str(z["map"]))
    # NPC novo: usa o modelo do capitão Lionel (41191) com outro nome
    base = json.loads(json.dumps(npcs["41191"]))
    base.update({"name": "Darion", "name_ko": "다리온", "title": "Guardião dos Abismos", "title_ko": "심연의 수호자",
                 "role": "zones", "speech_ko": [], "projeto": MARK})
    npcs[GUARDIAN] = base
    texts["npc:" + GUARDIAN] = ("Além do nível 40 há terras que poucos viram: ilhas corrompidas, florestas em tempestade, "
                                "catacumbas e cavernas cheias de criaturas de elite. Posso levar você até lá.")
    texts["role:zones"] = "Zonas de nível alto"

    def place(m, cell):
        m["npcs"] = [p for p in m["npcs"] if p["npc"] != int(GUARDIAN)]
        m["npcs"].append({"npc": int(GUARDIAN), "cell": cell, "angle": 180.0})

    place(world["maps"]["40006"], [44, 276])      # Mioden, ao lado do capitão Lionel
    for (mid, *_rest) in ZONES:
        mid = zone_map(mid)
        m = world["maps"].get(str(mid)) or world["gm_maps"].get(str(mid))
        if str(mid) in world.get("gm_maps", {}):
            m["high_zone"] = True
            ent = m.get("entry")
            if ent:
                place(m, [ent[0] + 2, ent[1] + 2])


def main():
    items = load("items.json")
    n_items = build_items(items)
    save("items.json", items)
    mons = load("monsters.json")
    exp = load("experience.json")["monster_levels"]
    n_mons = build_monsters(mons, exp)
    save("monsters.json", mons)
    world, npcs, texts = load("world.json"), load("npcs.json"), load("texts_pt.json")
    build_world(world, npcs, texts)
    save("world.json", world)
    save("npcs.json", npcs)
    save("texts_pt.json", texts)
    print(f"itens de nível alto: {n_items}, monstros de elite: {n_mons}, zonas: {len(ZONES)}")


if __name__ == "__main__":
    main()
