#!/usr/bin/env python3
"""PROJETO: ícones e descrições das skills de 2007 das camadas 3 a 5.

O cliente não traz ícone para 79 delas (o jogo tingia o ícone de outra skill qualquer da classe, e o desenho não
tinha nada a ver) e algumas têm ícone repetido dentro da classe (Lightning Nova, Hurricane e Chaos Blade usavam o
mesmo redemoinho; Curse of Earth usava a rede do Net). Aqui cada uma ganha um ícone escolhido à mão das folhas de
ícones do próprio cliente de 2008 (UI/Skill/1001.DDS = skills, 2001.DDS = estados), que combina com o que a skill faz.
Também corrige descrições que o cliente repetiu de outra skill e liga o avanço girando da Curse.

Uso (na pasta LaxeLore):  python3 ../LaxeLore_Toolkit/tools/fix_skill_icons.py . <pasta resource do cliente 2008>
"""
import json
import os
import sys
from collections import OrderedDict

from PIL import Image

root, res = sys.argv[1], sys.argv[2]
sheets = {"A": Image.open(os.path.join(res, "UI/Skill/1001.DDS")).convert("RGBA"),
          "B": Image.open(os.path.join(res, "UI/Skill/2001.DDS")).convert("RGBA")}

# skill -> célula (folha, linha, coluna em hexa), ex.: "B3e" = folha 2001, linha 3, coluna 14
ICONS = {
    # Fighter
    "131": "A1e", "132": "A1f", "133": "B3e", "141": "A31", "143": "B3b", "144": "B3c",
    "151": "A0d", "152": "B3a", "153": "A1b",
    # Mechanician
    "232": "B40", "233": "B41", "234": "B45", "241": "A30", "242": "B4a", "243": "A02",
    "244": "A04", "251": "A2a", "252": "B33", "253": "B35",
    # Blade Runner
    "331": "B32", "332": "A0c", "333": "A3a", "334": "B44", "341": "A2e", "342": "A36",
    "343": "B1d", "344": "B17", "351": "B3e", "352": "B1e", "353": "B3a",
    # Ranger
    "431": "B0f", "432": "A2f", "433": "A2a", "434": "A35", "441": "B30", "442": "B31",
    "443": "B27", "444": "B1e", "451": "B18", "452": "B37", "453": "A42",
    # Knight
    "531": "A4c", "532": "A04", "533": "A47", "534": "A0f", "541": "A49", "542": "A1b",
    "543": "B3c", "544": "A4a", "551": "A0d", "552": "A16", "553": "A52",
    # Atalanta
    "631": "B30", "632": "B31", "633": "B27", "634": "B1e", "641": "B46", "643": "B3f",
    "644": "B42", "651": "A4e", "652": "B18", "653": "B39",
    # Magician
    "731": "B3e", "732": "A1b", "733": "B41", "741": "A02", "742": "B38", "743": "B4b",
    "744": "A46", "751": "B40", "752": "A32", "753": "A06",
    # Priest
    "831": "B36", "832": "B2b", "833": "B35", "834": "B2c", "841": "A0d", "842": "A0f",
    "843": "A01", "844": "A16", "851": "A46", "852": "A50", "853": "A1b",
}

DESC = {
    "151": "Aumenta a arma num instante e golpeia com força todos os inimigos em volta.",
    "331": "Fica invisível e mais rápido por um tempo.",
    "334": "Avança girando até o inimigo (até 8 m), acerta ele e quem estiver colado nele e rouba MP com o dano.",
    "541": "Lança uma cruz de luz sagrada no inimigo. (Efeito extra: dano extra em mortos-vivos)",
    "644": "Raízes amaldiçoadas prendem o inimigo e o calam. (Efeito extra: silêncio)",
    "833": "Bênção divina: aumenta a resistência elemental do alvo.",
    "834": "Bênção divina: aumenta a defesa do alvo.",
}

out = os.path.join(root, "assets/skills")
skills = json.load(open(os.path.join(root, "data/skills.json"), encoding="utf-8"), object_pairs_hook=OrderedDict)
for sid, cell in ICONS.items():
    sh, r, c = cell[0], int(cell[1]), int(cell[2], 16)
    sheets[sh].crop((c * 64, r * 64, c * 64 + 64, r * 64 + 64)).save(os.path.join(out, f"{sid}.png"))
    skills[sid]["icon"] = sid
for sid, d in DESC.items():
    skills[sid]["desc_pt"] = d
cu = skills["334"]
cu["dash"] = 8
cu["lines_pt"] = ["Recupera MP: %d%% do dano causado"]
for lv in cu["levels"]:
    lv["cooldown"] = 15
    lv["duration"] = 0      # o "duration" da tabela virava 10 s de atordoamento; o giro não atordoa
json.dump(skills, open(os.path.join(root, "data/skills.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(f"{len(ICONS)} ícones, {len(DESC)} descrições, Curse com avanço")
