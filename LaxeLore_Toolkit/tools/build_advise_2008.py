#!/usr/bin/env python3
"""
Conselheiro de 2008 (tabela Advise): dicas que aparecem no balão INTER_ADVISER_WINDOW conforme o nível e a
porcentagem de EXP do nível (ex.: nível 2 com 60% de EXP). Saída: data/advise.json.

As dicas foram traduzidas e ajustadas aos controles do LaxeLore (ex.: diário de quests no L, F age no que
estiver perto). Dicas de recursos que ainda não existem aqui (grupo, emoções, filtro do chat, escolher onde
renascer, barra de menu recolhível) ficam de fora até esses recursos existirem.

Uso: python3 build_advise_2008.py LAXELORE_BIG PROJETO
"""
import json
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(__file__))
from build_2008 import Tables, ko   # noqa: E402

PT = {
    100: "Quer saber como jogar? Clique no ponto de interrogação na parte de baixo da tela.",
    120: "Dá para conversar com os NPCs que mostram um balão de fala. É só clicar neles.",
    160: "NPC com ! em cima tem quest para você; com ? você entrega a quest.",
    180: "Para ver as informações do personagem, aperte C ou clique no ícone de rosto embaixo da tela.",
    200: "Você subiu de nível! Parabéns! Distribua seus pontos de atributo na janela de informações (C).",
    220: "Para aprender uma skill, leia o livro dela (botão direito no inventário) ou compre com o mestre da sua classe.",
    260: "Completando quests você ganha experiência extra e itens de recompensa.",
    280: "Clique com o botão direito em um item do inventário para usá-lo na hora.",
    300: "Arraste um item do inventário para a barra de atalhos, embaixo da tela.",
    320: "O que está na barra de atalhos se usa com a tecla do número do espaço (1 a 0).",
    360: "Quando a quest estiver pronta para entregar, o NPC mostra um ? em cima da cabeça.",
    380: "Aperte L para ver a lista de quests em andamento.",
    400: "Clique em um monstro para atacar. Com F você ataca o monstro selecionado ou o mais perto.",
    420: "Sem alvo, o F pega o item, fala com o NPC ou coleta a planta que estiver mais perto.",
    460: "Aperte Esc para abrir o menu do sistema; O abre as opções do jogo.",
    500: "Aperte M para ver o mapa inteiro da região.",
    520: "As lojas aparecem no minimapa e no mapa da região.",
    600: "Não quer mais ver as dicas? Clique no X deste balão.",
    620: "Passe o mouse em cima de um item para ver as informações dele.",
    700: "Durante a conversa com um NPC, Esc fecha o diálogo na hora.",
    730: "A cada nível você ganha 5 pontos de atributo: não esqueça de distribuí-los (C).",
    760: "Os atributos que você escolhe deixam o personagem com um estilo só seu.",
    780: "Aperte I ou clique na bolsinha embaixo da tela para ver o equipamento e os itens.",
    900: "Item gasto precisa de conserto: fale com os NPCs de armas, armaduras ou acessórios.",
    920: "Aperte Tab para selecionar o monstro mais perto.",
    950: "Aperte R para trocar entre correr e andar.",
}


def main():
    big, proj = sys.argv[1], sys.argv[2]
    T = Tables(os.path.join(big, "resource"))
    out = {"_nota": "Conselheiro (tabela Advise do cliente 2008): nível, % de EXP do nível e a dica. Ver tools/build_advise_2008.py.",
           "tips": []}
    for r in T.rows("Advise"):
        tid, lv, pct = struct.unpack_from("<I", r, 0)[0], struct.unpack_from("<I", r, 260)[0], struct.unpack_from("<I", r, 264)[0]
        if tid in PT:
            out["tips"].append({"id": tid, "level": lv, "pct": pct, "text": PT[tid], "text_ko": ko(r[4:260])})
    json.dump(out, open(os.path.join(proj, "data", "advise.json"), "w"), indent=1, ensure_ascii=False)
    print("dicas", len(out["tips"]))


if __name__ == "__main__":
    main()
