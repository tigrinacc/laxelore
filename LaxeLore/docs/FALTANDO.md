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
| Evolução de classe | **Feito.** Níveis oficiais 20/40/60/80 da tabela `Promotion`; a 1ª evolução exige o exame de promoção (quest no mestre da classe, em Mioden) |
| Curva de EXP | **Feito.** `USEREXPERIENCE` de 2008 (100 níveis) |
| Itens | **Feito (3.1).** 1.915 itens (`Item` + `ITEM_N`): nome traduzido, ícone, modelo, peças de homem e mulher, efeitos, nível e classe exigidos. 10 lojas originais (`NPCShop`) e equipamento inicial (`CreateCharacter`). Descrições traduzidas (consumíveis, materiais e os 810 livros; o cliente não tem descrição para armas e armaduras); as linhas "드랍용" (modelos de item no chão) não viram itens |
| Skills | **Feito (3.2, híbrido).** 86 skills de 2008 (`SkillBase` + `SKILL_N` + `SkillTree` + `AniInfo`) com ícone, animação e efeitos; 810 livros ensinam. Fighter, Blade Runner, Ranger, Magician e Priest usam as de 2008 na base e no 2º estágio (o cliente só tem essas) e, do 3º ao 5º estágio, as de 2007 da mesma classe (PROJETO, 11 a mais por classe); Mechanician, Knight e Atalanta ficam com as de 2007 + as passivas de 2008. Barra de combate feita (5 skills, 3.5). Skills de grupo e Resurrection funcionam no jogo online (3.9). **4.1 (PROJETO):** Basic Combination junta itens iguais num melhor (19 receitas, `data/combination.json`) e Pet Control leva um monstro memorizado como mascote (o cliente marcava as duas como "a implementar") |
| Quests | **Feito (3.4).** 178 quests (`Quest`, `QuestContent`, `QuestTask`, `NPCDialog`) com textos traduzidos, quadro do NPC, diário (L), rastreador, ! e ? nos NPCs. A 1ª evolução exige o exame da linha da classe (Knight e Mechanician usam o do Fighter; Atalanta o do Ranger) |
| Coleta e criação | **Feito (3.5).** Pontos de planta e lenha nos mapas (`Collect`, modelos de `Object/Collect`), barra de coleta de 2008; 241 receitas (`Crafting`) na janela de criação de 2008 no Artesão (Dashima, Mioden): materiais, armas, armaduras, acessórios, chás e sopas (efeito de 10 min); técnicas de decompor (até o nível 40/80/100) e de juntar/desfazer pó. PROJETO: o que a decomposição devolve |
| Refinamento | **Feito (3.5).** `Intensify` + `IntensifyMaterail` na janela de refino de 2008 (Christopher, Mioden): ataque físico, mágico, defesa, HP e MP, até +11, com pedras e acessórios. `SetItem`: 4 conjuntos com bônus por peças. PROJETO: chance, custo, falha (perde 1 nível) e quanto cada nível dá |
| Personagens | **Feito.** Peças de armadura de 2008 dos dois gêneros (`SkinModel`), 10 rostos por gênero (5 novos de 2008) e 9 cabelos com 5 cores (`Hair`, `HairTex`). O 10º cabelo da `HairModel` não veio no cliente |
| Sons | **Feito.** Músicas de 2008 e os sons das 26 famílias de monstro de 2008 (`Snd_Monster`, 137 de 146 monstros; a ligação monstro → família é PROJETO porque a `MonSound` de 2008 não veio) |
| Interface | Parcial. Do `GameUI.UID` de 2008 (`data/ui2008.json`) já estão no jogo: criação, barra de coleta, refino e o resultado do refino, aviso de desgaste, barra de combate e conselheiro (3.8, tabela `Advise`: 26 das 41 dicas; as outras falam de recursos que ainda não existem). Online (3.9): grupo (`INTER_PARTY_QUICK_WINDOW`), troca (`INTER_TRADE_WINDOW`), comunidade (`INTER_COMMUNITY_WINDOW`) e pedidos (`INTER_HANDSHAKE_RESPONSE_WINDOW`). Árvore de skills (`SkillTreeUI`, tecla K) feita. **4.1:** memória de teleporte (`INTER_WARP_MEMORY_WINDOW`, tecla V, 3 a 9 lugares), aba de transformação (`INTER_DISGUISE_*`: memorizar monstro com o Orbe da Memória, virar o monstro), janelas de PvP (`INTER_PVP_*`: pedido com regras, resposta, tempo; `INTER_PK_*`: barra de pontos PK e Orbe da Vida). Tudo da interface de 2008 está no jogo |
| Brilho do refino | **Feito (3.8).** `IntensifyEffect`: 69 efeitos (425GGNN) convertidos; o brilho do nível vai preso na arma. Garra, foice e lança não estão na tabela (PROJETO: usam o de espada/espadão) |
| Desgaste do equipamento | **Feito (3.5).** Durabilidade da tabela `Item`; arma gasta ao acertar, armadura ao apanhar; quebrada não conta; conserto nos NPCs de arma, armadura e acessório. PROJETO: ritmo do desgaste e preço |
| Monstros falando | **Feito (3.5).** Balões com as falas da tabela `Speech` (parado, apanhando, atacando, morrendo), 572 falas traduzidas |

## Visual e mundo (4.0, PROJETO)

| Parte | Situação |
|---|---|
| Cor da armadura por classe | **Feito.** `data/class_colors.json` + `shaders/armor_class.gdshader`: as 8 classes (Ranger vermelho/dourado, Atalanta oliva/dourado/roxo, Magician cinza escuro). Ajustes por armadura (`items`): cruz no peito da última do Knight, Robe Lendário de Elite. Nas armaduras leves simples da Ranger as meias bege continuam bege (mesma cor da pele na textura) |
| Peças de classe | **Feito.** `scripts/ClassGear.cs`: capa do Knight (4 estilos), véus da Priest, máscaras e casaco/tabardo do Blade Runner, ombreiras remodeladas. Ranger, Atalanta e Magician ainda sem |
| Luzes à noite | **Feito.** Postes de Mioden, castiçais das ilhas e farol (`data/lamps.json`). A lanterna azul pendurada numa árvore (print do dono) ainda não foi achada |
| Grama viva | **Feito.** Tufos, juncos, samambaias, flores e trepadeiras. Pode haver plantas com outro nome de textura ainda paradas |

## O que não veio nem no cliente de 2008

| Conteúdo | Situação |
|---|---|
| Savana Fértil e Savana Selvagem (mapas 40007/40008) | Estão na tabela `Map`, mas as pastas 10007/10008 não existem |
| Catacumbas (40004/40005) | Terreno e objetos existem, mas sem `.MON` e sem entrada conhecida. **3.7 (PROJETO):** viraram zonas de nível 70+ e 78+ com elites, entrada pelo Guardião dos Abismos em Mioden |
| Passagens e cavernas secretas (40009–40011, 50003–50004) | Só terreno. **3.7 (PROJETO):** 40009/40010/50003/50004 viraram zonas de nível 86 a 100 com elites; a 40011 continua só de GM |
| Arte de 2008 sem item | **Resolvido:** elixires, pergaminhos, cristais de invocação, gemas de refino e itens de missão criados a partir dos ícones (`add_2008_art_items.py`). Falta: o aliado invocado aparecer para os outros jogadores online |
| Armaduras leves sem modelo | **Resolvido:** Vento Furioso (nv 37–39) e Redemoinho (nv 28–30) usam o modelo da linha pesada do mesmo nível e o Vento Furioso ganhou ícones novos (`LaxeLore_Toolkit/tools/fix_light_sets.py`) |
| Conteúdo acima do nível 40 | O cliente de 2008 para no 40 (armas 40, armaduras 39, anéis 46, monstros até 39). **4.0:** os 228 itens de variante do próprio cliente (só com nome técnico, como Sword1_5_04) viraram a progressão do 40 ao 100, com modelo e ícone próprios (`GameDb.FixUnnamedVariants`, lista em `docs/ITENS.md`). **3.7 (PROJETO, `build_highlevel.py`):** 692 itens novos (12 níveis por linha até o 100, números extrapolados, ícone e modelo tingidos), 80 elites (atributos pela estimativa, exp e ouro da tabela `MonsterExp`, dano ×(1 + nível/10) e vida ×0,8), Ilha dos Espíritos Malignos 40+ e Floresta da Tempestade 55+ (o navio pede o nível) |
| Estatísticas de monstro | O cliente de 2008 não traz `MONSTER_S` completo. 38 monstros usam os atributos do cliente inglês de ago/2008; os outros 108 são ESTIMATIVA pelo nível (`build_2008.py: estimate_attrs`) |
| Sistemas "a implementar" de 2008 | **4.1 (PROJETO, `SimulationMemory.cs`, `SimulationPvp.cs`):** memória de teleporte, memorizar monstro + transformação (monstros iguais não atacam), mascote, combinação, duelo com tempo/rodadas/aposta/treino/campo/desistência e pontos PK (duelo vencido; 10 = Orbe da Vida). Online, a transformação e o mascote só aparecem para o próprio jogador |
| Servidor | O original não existe. Drops, fórmulas e regras de quest continuam recriados (`docs/FORMULAS.md`). **3.9 (PROJETO):** servidor novo em .NET (`server/`, `docs/ONLINE.md`) com mapas compartilhados, grupo (EXP pela `PartyExpTable` do PT), troca, clã, amigos, duelo e chat. Skills de grupo e Resurrection valem nos colegas. O cliente ainda é confiável (bom para jogar entre amigos) |

## Fontes

- Cliente 2008: Release `v1` do repositório privado `tigrinacc/laxelore-big` (843 MB).
- RaGEZONE: [Laxe Lore [Re-upload]](https://forum.ragezone.com/threads/laxe-lore-re-upload.1263366/) e
  [Laxe Lore [aka modified Priston Tale engine]](https://forum.ragezone.com/threads/laxe-lore-aka-modified-priston-tale-engine.585005/).
- Priston Tale 2 final (Unreal Engine 2): [Gildor's Forums](https://www.gildor.org/smf/index.php?topic=778.0).

Modelos, texturas, sons e textos são da Triglow/Yedang: servem para estudo e protótipo.
