"""Atualiza só os números dos itens (ITEM_S) em data/items.json, sem reconverter modelos e ícones.

  python patch_item_stats.py <raiz do jogo> <projeto>
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from build_items import item_stats   # noqa: E402


def main():
    game, proj = sys.argv[1], sys.argv[2]
    path = os.path.join(proj, "data", "items.json")
    items = json.load(open(path))
    stats = item_stats(os.path.join(game, "resource"))
    n = 0
    for k, v in items.items():
        st = stats.get(int(k))
        if st:
            st = {a: b for a, b in st.items() if a != "name"}
            v.update(st)
            n += 1
    json.dump(items, open(path, "w"), indent=1, ensure_ascii=False)
    print(f"{n} itens atualizados")


if __name__ == "__main__":
    main()
