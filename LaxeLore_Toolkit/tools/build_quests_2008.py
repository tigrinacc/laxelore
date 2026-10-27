#!/usr/bin/env python3
"""
Quests do cliente LaxeLore de dez/2008 -> data/quests.json.

Uso: python3 -I build_quests_2008.py <raiz LaxeLore-Big> <projeto LaxeLore> [--dump-texts arquivo.json]

Tabelas (language/korea/Param.pda):
  Quest (104 bytes): +0 id, +9 nível mínimo (u8; 99 = sem limite), +10 classe (u8; 0 = qualquer),
    +35 10 × u32: tarefas 1-6, próxima quest, quest anterior (exigida), ?, ?; +76 6 textos (QuestContent):
    título, objetivo, conversa ao aceitar, "ainda não terminou" (quem deu), "falta o item" (quem recebe),
    conversa ao terminar; +100 NPC que dá a quest.
  QuestTask (40 bytes): +0 id, +4 tipo, +8..+28 parâmetros, +36 NPC onde a tarefa acontece.
     1000 aceitar · 1400/1500 derrotar [monstro, qtd]×3 · 1600 juntar itens que caem de monstros [item, qtd]×3 ·
     2000 receber item ao aceitar · 2110 entregar item ao NPC · 2100 o item sai do inventário ao terminar ·
     10 recompensa [exp, ouro, item, qtd] · 12/13 escolha de recompensa [item, qtd]×3 · 14 recompensa por classe
     (4 itens) · 15 evolução de classe · 4002 sequência de abates · 4003 barra de combate · 4007 usar skill ·
     4012 inimigo registrado · 4020 duelo.
  QuestContent (1028 bytes): +0 id, +4 texto (com <BR>, <USERNAME> e cores <C0xAARRGGBB>...</C>).
  NPCDialog / NPCDialogTask: quais quests cada NPC oferece (tipo 1000 = quest).

PROJETO (o servidor não existe): de quais monstros caem os itens de "juntar" (pelo nome coreano do item, ou os
monstros do mapa de quem deu a quest perto do nível), a chance (35%) e as quests sem NPC no mapa (o NPC de
entrega vira quem deu a quest).
"""
import json
import os
import re
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_2008 import Tables, ko   # noqa: E402

i32 = lambda r, o: struct.unpack_from("<i", r, o)[0]   # noqa: E731

KIND = {1000: "accept", 1400: "kill", 1500: "kill", 1600: "collect", 2000: "give", 2110: "deliver", 2100: "take",
        10: "reward", 12: "choice", 13: "choice", 14: "class_reward", 15: "promote", 4002: "streak", 4003: "gauge",
        4007: "use_skill", 4012: "enemy", 4020: "duel"}
# PROJETO: quests que o cliente deixou com o NPC provisório 42422 ("estátua da deusa") ou 50001; quem dá e quem
# recebe vem do texto de cada uma (Kapur, Kinski, Gessel, Dirt, Carlos na Ilha dos Espíritos Malignos; Elda, Donald,
# Swell, Blier na Floresta Canção do Vento). "Marie" (sem NPC no mapa) vira a mercadora Lena.
# giver, end, conversa com (talk), droppers dos itens de "juntar"
OVERRIDE = {
    10770: (41143, 41143, None, {6100054: [10072, 10073, 10076, 10077]}),
    10780: (41143, 42421, 42421, None),
    10790: (41143, 41144, None, None),
    10800: (41221, 41221, None, None), 10810: (41221, 41221, None, None), 10820: (41221, 41221, None, None),
    10830: (41328, 41328, None, None), 10840: (41328, 41328, None, None),
    10850: (41328, 41331, None, None), 10860: (41331, 41326, None, None), 10870: (41326, 41326, None, None),
    10890: (41331, 41331, None, None), 10900: (41331, 41331, None, {6100058: [10091, 10093]}),
    10910: (41332, 41332, None, {6100059: [10081, 10083]}),
    10920: (41332, 41332, None, {6100063: [10150, 10151, 10152, 10153, 10160, 10161, 10162, 10163]}),
    10930: (41221, 41221, None, None), 10940: (41221, 41221, None, None),
    10950: (41330, 41221, 41221, None), 10960: (41221, 41221, None, None),
    11240: (42141, 42320, None, None), 11250: (42320, 42320, None, None),
    11260: (42321, 42420, 42420, None), 11270: (42420, 42321, None, None),
    11280: (42232, 42232, None, None), 11290: (42232, 42232, None, None), 11300: (42232, 42322, None, None),
    11520: (41325, 41325, None, None), 11530: (41325, 41232, None, None),
}
# variações por classe de "A ameaça que resta (2)" sem NPC nem texto próprio: ficam de fora
SKIP = {10970, 10980, 10990, 11000}
# 2007 + 2008: as classes que não têm aulas próprias em 2008 seguem a linha mais parecida
CLASS_ALIAS = {2: 1, 5: 1, 6: 4}


# PROJETO: de quem cai o item de "juntar", tirado do texto da quest (o palpite automático errava: caninos de
# Goblin-urso caindo de Espantalho, ossos de esqueleto de Minig...). None = todos os itens da quest; [] = só de
# ponto de coleta (a lenha).
DROP_FROM = {10530: {6100044: [10110, 10112]}, 10610: {None: [10120, 10122]}, 10680: {None: [10130, 10132]}, 10690: {None: [10150, 10151, 10152, 10153, 10160, 10161, 10162, 10163]}, 10740: {None: [10031, 10041]}, 10890: {None: [10081, 10083]}, 11060: {None: [10170, 10172]}, 11090: {None: [10190, 10193]}, 11100: {None: [10382, 10385]}, 11170: {None: [10230, 10231]}, 11220: {None: [10200, 10201]}, 11230: {None: [10210, 10211, 10212, 10213, 10214, 10215]}, 11340: {None: [10263, 10267]}, 11360: {None: [10320, 10321]}, 11470: {None: [10290, 10292]}, 11480: {None: [10291, 10293]}, 11620: {None: [10380, 10381, 10382, 10383, 10384, 10385]}, 11720: {None: []}}


def main():
    big, proj = sys.argv[1], sys.argv[2]
    T = Tables(os.path.join(big, "resource"))
    texts = {i32(r, 0): ko(r[4:]) for r in T.rows("QuestContent")}
    items = json.load(open(os.path.join(proj, "data", "items.json")))
    mons = json.load(open(os.path.join(proj, "data", "monsters.json")))
    npcs = json.load(open(os.path.join(proj, "data", "npcs.json")))
    world = json.load(open(os.path.join(proj, "data", "world.json")))
    tr_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "quest_texts_pt.json")
    tr = json.load(open(tr_path)) if os.path.exists(tr_path) else {}

    # onde fica cada NPC e que monstros há em cada mapa
    npc_map = {}
    for mid, m in world["maps"].items():
        for p in m.get("npcs", []):
            npc_map.setdefault(p["npc"], int(mid))
    map_mons = {}
    for mid, m in world["maps"].items():
        sp = os.path.join(proj, "data", m["folder"] + "_spawns.json")
        if os.path.exists(sp):
            map_mons[int(mid)] = sorted({s["monster_id"] for s in json.load(open(sp))})

    tasks = {}
    for r in T.rows("QuestTask"):
        v = [i32(r, o) for o in range(0, 40, 4)]
        tasks[v[0]] = {"type": v[1], "p": v[2:9], "npc": v[9]}

    offered = {}
    dtask = {i32(r, 0): (i32(r, 4), i32(r, 8)) for r in T.rows("NPCDialogTask")}
    for r in T.rows("NPCDialog"):
        nid = i32(r, 0)
        for o in range(8, 84, 4):
            d = dtask.get(i32(r, o))
            if d and d[0] == 1000:
                offered[d[1]] = nid

    mons_by_ko = sorted(((m["name_ko"], int(k)) for k, m in mons.items() if m.get("name_ko")), key=lambda x: -len(x[0]))

    def monster_id(raw):
        if str(raw) in mons:
            return raw
        # ids da tabela de quest que não estão na Monster de 2008 (10372 = Chefe de Guerra Marid Sombrio)
        return {10372: 20161}.get(raw, raw)

    def droppers(item_id, giver_map, level):
        it = items.get(str(item_id), {})
        name = it.get("name_ko", "")
        hit = [mid for ko_, mid in mons_by_ko if ko_ and ko_ in name.replace(" ", "") or ko_ in name]
        if hit:
            best = hit[0]
            base = mons[str(best)]["name_ko"]
            return sorted({int(k) for k, m in mons.items() if m.get("name_ko") == base})
        pool = map_mons.get(giver_map, [])
        near = [m for m in pool if abs(mons[str(m)]["level"] - level) <= 4]
        return near or pool[:6]

    quests = {}
    for r in T.rows("Quest"):
        qid = i32(r, 0)
        if qid in SKIP:
            continue
        lvl = r[9]
        cls = r[10]
        f = [i32(r, 35 + 4 * k) for k in range(10)]
        cont = [i32(r, 76 + 4 * k) for k in range(6)]
        giver = i32(r, 100)
        q = {"id": qid, "class": cls, "min_level": 0 if lvl in (0, 99) else lvl, "next": f[6], "prev": f[7],
             "giver": offered.get(qid, giver)}
        names = ["title", "objective", "intro", "reminder", "missing", "done"]
        for n, c in zip(names, cont):
            t = texts.get(c, "0")
            if t and t != "0":
                q[n + "_ko"] = t
                if str(c) in tr:
                    q[n] = tr[str(c)]
        q["text_ids"] = cont
        ov = OVERRIDE.get(qid)
        if ov:
            q["giver"] = ov[0]
        steps, give, take, reward = [], [], [], {"exp": 0, "gold": 0, "items": [], "choice": []}
        end = q["giver"]
        level_ref = 0
        for tid in f[:6]:
            t = tasks.get(tid)
            if not t:
                continue
            ty, p, npc = t["type"], t["p"], t["npc"]
            kind = KIND.get(ty, "other")
            pairs = [[p[i], p[i + 1]] for i in (0, 2, 4) if p[i] > 0 and p[i + 1] > 0]
            if kind == "kill":
                tg = [[monster_id(a), b] for a, b in pairs]
                steps.append({"type": "kill", "targets": tg})
                level_ref = max([level_ref] + [mons.get(str(a), {}).get("level", 0) for a, _ in tg])
            elif kind == "collect":
                steps.append({"type": "collect", "items": pairs})
            elif kind == "give":
                give += pairs
            elif kind == "deliver":
                steps.append({"type": "deliver", "items": pairs, "npc": npc})
                end = npc
            elif kind == "take":
                take += pairs
            elif kind == "reward":
                reward["exp"] += max(0, p[0])
                reward["gold"] += max(0, p[1])
                if p[2] > 0:
                    reward["items"].append([p[2], max(1, p[3])])
                end = npc or end
            elif kind == "choice":
                reward["choice"] = pairs
                end = npc or end
            elif kind == "class_reward":
                reward["class_items"] = [x for x in p[:4] if x > 0]
                end = npc or end
            elif kind == "promote":
                reward["promote"] = True
                end = npc or end
            elif kind in ("streak", "gauge", "use_skill", "enemy", "duel"):
                steps.append({"type": kind, "value": p[0], "count": p[1], "extra": p[2]})
        if ov:
            end = ov[1]
            for st in steps:
                if st["type"] == "deliver":
                    st["npc"] = end
            if ov[2] and not any(st["type"] in ("kill", "collect", "deliver") for st in steps):
                steps = [st for st in steps if st["type"] != "talk"] + [{"type": "talk", "npc": ov[2]}]
        # "fale com X": sem tarefa além de aceitar/recompensa, termina em outro NPC
        if not any(s["type"] in ("kill", "collect", "deliver") for s in steps) and end != q["giver"]:
            steps.append({"type": "talk", "npc": end})
        # itens de "juntar": de quem caem
        gmap = npc_map.get(q["giver"], 0)
        fixed_drop = DROP_FROM.get(qid, {})
        for s in steps:
            if s["type"] == "collect":
                fixed = ov[3] if ov and ov[3] else {}
                s["from"] = {str(a): (fixed_drop[a] if a in fixed_drop else fixed_drop[None] if None in fixed_drop else
                                      fixed.get(a) or droppers(a, gmap, level_ref or q["min_level"] or 5)) for a, _ in s["items"]}
                # PROJETO: item que só um chefe (id 2xxxx, um por mapa) deixa cai sempre; dos outros, 35%
                bosses = all(len(str(m)) == 5 and str(m).startswith("2") for ms in s["from"].values() for m in ms)
                s["chance"] = 100 if bosses and s["from"] else 35
        q.update({"steps": steps, "give": give, "take": take, "reward": reward, "end": end,
                  "giver_map": gmap, "end_map": npc_map.get(end, 0)})
        q["alias_classes"] = [k for k, v in CLASS_ALIAS.items() if v == cls] if cls else []
        quests[str(qid)] = q
    out = {"source": "2008", "quests": quests}
    json.dump(out, open(os.path.join(proj, "data", "quests.json"), "w"), indent=1, ensure_ascii=False)
    missing = sum(1 for q in quests.values() for n in ("title", "objective", "intro", "done") if n + "_ko" in q and n not in q)
    print(f"{len(quests)} quests; {sum(len(q['steps']) for q in quests.values())} passos; textos sem tradução: {missing}")
    print("sem NPC no mapa:", sorted({q['giver'] for q in quests.values() if not q['giver_map']}))
    if "--dump-texts" in sys.argv:
        dst = sys.argv[sys.argv.index("--dump-texts") + 1]
        want = {}
        for q in quests.values():
            for n, c in zip(["title", "objective", "intro", "reminder", "missing", "done"], q["text_ids"]):
                if n + "_ko" in q and str(c) not in tr:
                    want[str(c)] = q[n + "_ko"]
        json.dump(want, open(dst, "w"), indent=0, ensure_ascii=False)
        print("textos para traduzir:", len(want), "->", dst)


if __name__ == "__main__":
    main()
