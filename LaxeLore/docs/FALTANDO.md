# O que falta no instalador do LaxeLore (e onde procurar)

Levantamento feito comparando as tabelas do próprio cliente (`ClientRes`, `PristonParam`, `Skill_SubInfo`) com os arquivos que vieram no instalador `Laxelore.exe` (382 MB, PTGameD.exe de 2007).

## Resumo

| Conteúdo | Definido nas tabelas | Com arquivos no instalador | Falta |
|---|---|---|---|
| Mapas jogáveis | 7 (+ arena e 2 de teste) | 3: Sprits Island, Wind Forest, Sprits Valley | Ricarten Town, Phillai (Pilai), Mushroom Cave, Beehive Cave (Honey Cave), arena GK_Test (Ricarten_Small) |
| NPCs | 128 | 32 (todos já no jogo) | 96, a maioria de Ricarten e Pilai |
| Quests | 144 (tabela QUEST, em `data/quests.json`) | 0 jogáveis | Os NPCs e mapas delas (Ricarten, Pilai) |
| Tipos de monstro | 90 (`ClientRes Monster`) | 52 | 38: Ghost, Cocris, Zombi, Ghoul, Giant Scorpion, Dune Specter/Striker/Holder/Stalker, Kript Runemaster/Hunter/Shaman/Rogue, Bronze/Silver/Golden Wolverine, Almond Cromwell, Ricarten e Philai Guardian Knight, Guilty Gordon e mais 15 sem nome legível |
| Itens | 532 (`ITEM_S`) | 223 com ícone (e modelo 3D, nas armas) | 162 equipamentos só existem como números: armas Lv09–Lv20, armaduras e robes 17–20, escudos Lv08–Lv20, luvas, botas, manoplas, sabatons e cintos altos |
| Ícones de itens | 387 linhas no `ClientRes Item` | 383 | 4: Ring_19, Ring_20, Amulet_20 e 72109 |
| Animações de skill | 152 | 64 (camadas 0–2) com animação e efeito próprios | 88 das camadas 3–5 não têm animação nem efeito neste cliente (ClientRes Skill +40 = 0). `tools/fill_skill_anims.py` empresta: 12 usam animações da própria classe que estão nos .kf sem uso (provavelmente as originais); 76 copiam animação e efeito de outra skill da mesma classe e tipo, e por isso parecem repetidas |
| Ícones de skill | 152 | 72 | 80 (quase todas das camadas 3–5); o jogo gera um ícone tingido |
| Armaduras femininas | — | Até Lv07 | Acima do Lv07 a personagem fica com a roupa básica |
| Servidor | — | Não existe | Fórmulas, drops, quests e evolução de classe foram recriados (`docs/FORMULAS.md`) |

Os arquivos de configuração `Ricarten.cfg` e `Pilai.cfg` vieram no instalador, mas sem malha, objetos, minimapa nem `.mon`.

## Onde procurar

1. **Cliente maior do LaxeLore (~1,7 GB extraído).** No RaGEZONE, os usuários SunnyZ e Drz dizem ter uma versão mais nova e completa que o instalador de 382 MB. Também citam o cliente de "Legend of the Ring Online" (lrol) como provável versão posterior. Os links ficam atrás de login no fórum:
   - [Laxe Lore [Re-upload]](https://forum.ragezone.com/threads/laxe-lore-re-upload.1263366/) (2026, Nura; MEGA e MediaFire; também traz o `server_v4.py` e um mapa extra do cliente de 2008)
   - [Laxe Lore [aka modified Priston Tale engine]](https://forum.ragezone.com/threads/laxe-lore-aka-modified-priston-tale-engine.585005/) (2009–2022: instalador original, FixNif, StringRes traduzido)
   - É o melhor caminho para Ricarten, Pilai, monstros, itens e NPCs **no mesmo formato** (NIF/Gamebryo) que as ferramentas já convertem.
2. **Ricarten substituto do cliente de 2008.** As notas do projeto (`PROJECT_NOTES.md` §4.2) registram que um usuário do fórum montou Ricarten com assets de um cliente de 2008 ("Temple US/EU" nº 10006). Eles vêm no `PTGameD_server_v4.7z` do mesmo tópico, em `resource/map/Ricarten` e `resource/Object/map/Ricarten`.
3. **Priston Tale 2 final (Unreal Engine 2).** É o jogo que substituiu o LaxeLore, com o mesmo mundo (Ricarten, Pilai...). A arte é refeita e o formato é outro: os pacotes são criptografados, abrem com os scripts QuickBMS do [Gildor's Forums: [UE2] Priston Tale 2](https://www.gildor.org/smf/index.php?topic=778.0), e o UE Viewer (umodel) exporta malhas, texturas e animações. Serve de referência ou de fonte de arte, mas exigiria um conversor novo.
4. **Priston Tale 1.** Mushroom Cave, Beehive Cave, Ricarten e Pilai também existem no PT1, em formato próprio (.smd/.ase). Os servidores privados e o [fórum Priston Tale do RaGEZONE](https://forum.ragezone.com/community/priston-tale.286/) têm esses arquivos. Também há um tópico [Release: Laxe Lore Weapons for PT!](https://forum.ragezone.com/threads/release-laxe-lore-weapons-for-pt.669192/), com as armas do LaxeLore convertidas para o PT1.

Ao conseguir um cliente mais completo: rode `tools/convert_all.py`, `build_world.py`, `build_items.py`, `build_sounds.py`, `build_skill_texts.py` e `fix_grid.py` (veja `LaxeLore_HANDOFF.md`). Tudo o que estiver nas tabelas e tiver arquivo entra automaticamente.

Os modelos, texturas, sons e textos são da Triglow/Yedang: servem para estudo e protótipo e precisam ser trocados antes de qualquer publicação.
