# O que falta (base: cliente LaxeLore v1.0.337, dez/2008)

Desde o protótipo 3.0 o projeto usa o cliente de 2008 ("LaxeLore-Big", Release `v1` de `tigrinacc/laxelore-big`)
como fonte principal. Ele é bem mais completo que o instalador de 2007 (382 MB), mas também não traz o servidor.

## Migração para 2008 — andamento

| Parte | Situação |
|---|---|
| Mapas | **Feito.** Ilha dos Espíritos, Floresta Canção do Vento, Floresta Canção do Crepúsculo, Mioden, Ilha dos Espíritos Malignos, Floresta Canção da Tempestade (terreno, objetos, céu, luz, minimapa, música) |
| Monstros | **Feito.** 146 tipos com modelo e animação, nível e escala da tabela `Monster`; 4.200 grupos de nascimento (4.866 monstros) |
| NPCs | **Feito.** 172 NPCs nos lugares e ângulos originais (`.MON` + `map.cfg [NPC]`), nomes e títulos traduzidos, falas da tabela `Speech` |
| Navios | **Feito.** 4 portos da tabela `PORTAL` (Ilha ↔ Floresta do Vento, Floresta do Crepúsculo, Mioden) + 2 rotas PROJETO para as ilhas malignas |
| Evolução de classe | **Feito (níveis).** Níveis oficiais 20/40/60/80 da tabela `Promotion`. A quest de evolução em Mioden ainda não |
| Curva de EXP | **Feito.** `USEREXPERIENCE` de 2008 (100 níveis) |
| Itens | **Feito (3.1).** 1.915 itens (`Item` + `ITEM_N`): nome traduzido, ícone, modelo, peças de homem e mulher, efeitos, nível e classe exigidos. 10 lojas originais (`NPCShop`) e equipamento inicial (`CreateCharacter`). Descrições em coreano ainda não traduzidas; as linhas "드랍용" (modelos de item no chão) não viram itens |
| Skills | **Feito (3.2, híbrido).** 86 skills de 2008 (`SkillBase` + `SKILL_N` + `SkillTree` + `AniInfo`) com ícone, animação e efeitos; 810 livros ensinam. Fighter, Blade Runner, Ranger, Magician e Priest usam só as de 2008; Mechanician, Knight e Atalanta ficam com as de 2007 + as passivas de 2008. Faltam: grupo (skills de grupo valem só para si), Resurrection, barra de combate (5 skills), Basic Combination e Pet Control (o próprio cliente marca "a implementar") |
| Quests | Pendente. `Quest` (182), `QuestContent` (2.155 textos), `QuestTask` (524), `NPCDialog`/`NPCDialogTask` |
| Coleta e criação | Pendente. `Collect` (6 plantas/lenha, 840 pontos nos mapas, em `data/collect.json`), `Crafting` (296 receitas) |
| Refinamento | Pendente. `Intensify`, `IntensifyEffect`, `IntensifyMaterail`, `SetItem` |
| Personagens | Parcial. Peças de armadura de 2008 dos dois gêneros (`SkinModel`, 387 modelos) já no jogo. Faltam `Hair*` e os rostos/cabelos novos |
| Sons | Parcial. Músicas de 2008 já no jogo; `Snd_*` de 2008 (monstros novos) ainda não |
| Interface | Pendente. O `GameUI.UID` de 2008 tem janelas novas (quests, árvore de skills, criação, refinamento, PvP) |
| Monstros falando | Dados prontos (`data/speech.json`: falas ao ficar parado, ao ser atacado, ao morrer). Falta mostrar no jogo |

## O que não veio nem no cliente de 2008

| Conteúdo | Situação |
|---|---|
| Savana Fértil e Savana Selvagem (mapas 40007/40008) | Estão na tabela `Map`, mas as pastas 10007/10008 não existem |
| Catacumbas (40004/40005) | Terreno e objetos existem, mas sem `.MON` (sem monstros) e sem entrada conhecida: só pelo comando de GM `/ir` |
| Passagens e cavernas secretas (40009–40011, 50003–50004) | Só terreno, sem objetos nem monstros: só pelo comando de GM `/ir` |
| Estatísticas de monstro | O cliente de 2008 não traz `MONSTER_S` completo. 38 monstros usam os atributos do cliente inglês de ago/2008; os outros 108 são ESTIMATIVA pelo nível (`build_2008.py: estimate_attrs`) |
| Servidor | Não existe. Drops, fórmulas e regras de quest continuam recriados (`docs/FORMULAS.md`) |

## Fontes

- Cliente 2008: Release `v1` do repositório privado `tigrinacc/laxelore-big` (843 MB).
- RaGEZONE: [Laxe Lore [Re-upload]](https://forum.ragezone.com/threads/laxe-lore-re-upload.1263366/) e
  [Laxe Lore [aka modified Priston Tale engine]](https://forum.ragezone.com/threads/laxe-lore-aka-modified-priston-tale-engine.585005/).
- Priston Tale 2 final (Unreal Engine 2): [Gildor's Forums](https://www.gildor.org/smf/index.php?topic=778.0).

Modelos, texturas, sons e textos são da Triglow/Yedang: servem para estudo e protótipo.
