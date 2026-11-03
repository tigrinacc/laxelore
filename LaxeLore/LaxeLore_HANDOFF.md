# LaxeLore — documento de passagem do projeto

Este documento descreve o projeto inteiro para quem vai continuar o trabalho, numa conta do Claude ou não. Ele cobre:
- o que já existe;
- como abrir;
- como o código está organizado;
- como os dados foram tirados do jogo original;
- o que falta.

Versão atual: **Protótipo 4.0** (novembro de 2026). Tem:
- o mundo, os itens, as skills, as quests, a coleta, a criação, o refino, o desgaste e a barra de combate do cliente de dez/2008;
- regras do Priston Tale;
- conteúdo do nível 40 ao 100;
- conselheiro;
- jogo online com grupo, troca, clã, amigos e duelo;
- comandos de GM;
- **4.0:** visual de cada classe (cor e peças próprias), luzes e grama vivas, dia e noite com clima, raridade dos itens e a progressão 40–100 com os itens de variante do cliente (seção 3.1).

---

## 1. O que é o projeto

O LaxeLore é a restauração de um MMORPG coreano de 2007 que nunca foi lançado. Ele é o antecessor do Priston Tale 2, feito em Gamebryo pela Yedang/Triglow (e-motion). O motor de jogo dele é o do Priston Tale.

- **O que sobreviveu:** dois clientes.
  - O instalador `Laxelore.exe` (382 MB, `PTGameD.exe` de 2007-03-05).
  - Desde a 3.0, o **cliente v1.0.337 de dez/2008** (`PTGameR.exe`, 843 MB). Ele fica na Release `v1` do repositório privado `tigrinacc/laxelore-big`. É o cliente mais recente que se conhece.
  - O cliente de 2008 é a base nova: 15 mapas na tabela, 180 monstros, 220 NPCs, 1.936 itens, 182 quests, criação, refinamento e a tabela oficial de evolução.
  - O conteúdo original termina por volta do nível 40.
- **O que se perdeu:** o servidor nunca foi achado.
  - Tudo o que ele fazia é recriado aqui e vem marcado como **PROJETO** no código e na documentação. Isso inclui combate, drops, evolução de classe, regras de quest, refino e desgaste.
  - Desde a 3.6, as regras que existem na fonte pública do **Priston Tale** (o mesmo motor) foram copiadas de lá e marcadas como ORIGINAL do PT:
    - tabela de acerto;
    - crítico e bloqueio por nível;
    - chances e falhas do refino;
    - preço de venda e de conserto;
    - EXP de grupo.

**Objetivo:** um jogo jogável e moderno com a arte e os dados originais. Ele roda no **Godot 4.4.1 .NET** e tem um núcleo em **C# puro**. O mesmo núcleo roda no servidor (3.9) e serve para uma futura migração para a **Unity**.

**Licença:** modelos, texturas, sons, textos e interface são da Triglow/Yedang. Servem para estudo e protótipo e **precisam ser trocados antes de qualquer publicação**.

### Preferências do dono do projeto
- Conversa em **português do Brasil**. Fuso America/Sao_Paulo.
- Entrega sempre o **projeto completo em .zip**, com uma única pasta `LaxeLore/` na raiz, mais o toolkit em outro .zip.
- O projeto também está no GitHub, no repositório privado `tigrinacc/laxelore` (pastas `LaxeLore/` e `LaxeLore_Toolkit/`). O repositório é compartilhado com o sócio.
- No PC dele o projeto fica em `C:\Users\Pichau\Desktop\LaxeLore`.
- Gosta de saber o que veio do jogo original e o que é estimativa.
- Em out/2026 pediu para "arrumar tudo que falta, pode fazer o que quiser para finalizar". Isso trouxe as versões 3.6 a 3.9, inclusive o servidor.

---

## 2. Como abrir e jogar

1. Instale o **.NET SDK 8** e o **Godot 4.4.1 .NET** (a edição ".NET", não a padrão).
2. No Godot: Importar → `LaxeLore/project.godot`. A primeira importação leva de 15 a 30 minutos.
3. Clique em **Build** (martelo) e depois em **F5**.

**Fluxo:**
1. Login (qualquer conta).
2. Servidor: **LaxeLore (sozinho)** ou **LaxeLore online** + endereço.
3. Seleção de personagem no cenário 3D original.
4. Criação de personagem (tem também **CRIAR PERSONAGEM FULL**).
5. Carregamento.
6. Ilha dos Espíritos.

**Jogo online:** na pasta `LaxeLore/server`, rode `dotnet run -- .. 7171`. Detalhes em `docs/ONLINE.md`.

### Controles

| Ação | Tecla ou mouse |
|---|---|
| Andar | WASD/setas ou clique no chão |
| Correr | R |
| Atacar, falar, pegar ou coletar | clique, ou **F** no mais perto |
| Próximo alvo | Tab |
| Pular | Espaço |
| Câmera | botão direito arrastando, Q/E, roda, PageUp/PageDown |
| Barra de atalhos | 1..0 |
| Inventário / personagem / skills | I / C / K |
| Diário de quests | L |
| Mapa / minimapa | M / N |
| Comunidade (online: amigos, grupo, clã) | P |
| Chat (comandos de GM com /) | Enter. Online: `@` grupo, `$` clã, `!` todos, `/c nome` cochicho |
| Sistema / opções / hora do dia | Esc / O / T |
| 2ª barra de atalhos | botão da barra; teclas F1–F9 (mudam em Opções → Atalhos) |
| Trocar arma (conjunto 1/2) | Y |
| Nomes dos itens no chão | passar o mouse ou segurar Tab |
| Jogar item no chão | arrastar para fora das janelas |

---

## 3. O que já funciona

- **Interface original inteira:** a do `GameUI.UID` de 2007 mais as **janelas novas do de 2008** (`data/ui2008.json`). As de 2008 são:
  - criação e barra de coleta;
  - refino e o **resultado do refino**;
  - aviso de desgaste e barra de combate;
  - **conselheiro**;
  - **pedido** (online).
- **Mapas (cliente 2008):** Ilha dos Espíritos, Floresta Canção do Vento, Floresta Canção do Crepúsculo, Mioden, Ilha dos Espíritos Malignos e Floresta Canção da Tempestade. Todos com céu, luz, minimapa e música.
  - **3.7:** as Catacumbas, passagens e cavernas viraram **zonas de nível alto**. A entrada é pelo **Guardião dos Abismos** (Darion, em Mioden). Ele também tem uma **loja** com o melhor item de nível alto de cada linha até o nível do jogador + 4.
- **NPCs:** 172, com lojas, armazém, mestres, capitães, guardas, Artesão (criação), Christopher (refino) e o Guardião dos Abismos.
- **Monstros:** 146 tipos originais e **80 de elite** (3.7), com sons de 2008 e falas.
- **Personagens:** 8 classes × 2 gêneros, 10 rostos, 9 cabelos, 9 cores, equipamento visível.
- **Evolução de classe:** níveis 20/40/60/80, com o exame de promoção.
- **Skills (híbrido):**
  - Fighter, Blade Runner, Ranger, Magician e Priest usam as de 2008 na base e no 2º estágio, e as de 2007 da própria classe do 3º ao 5º estágio.
  - Mechanician, Knight e Atalanta usam as de 2007 + passivas de 2008.
  - Barra de combate.
  - Online: skills de grupo e Resurrection.
- **Itens:** 1.915 de 2008 + **692 de nível alto** (3.7, do 41 ao 100, tingidos com a cor do nível). Na 4.0, os **228 itens de variante** do cliente viraram a progressão 40–100 com modelo próprio. Catálogo completo, em ordem de nível e com os ícones: **`docs/ITENS.md`**.
- **Quests, coleta, criação, refino** (até +11, com **brilho original** na arma desde a 3.8), **conjuntos, desgaste, barra de combate.**
- **Conselheiro (3.8):** 26 dicas da tabela `Advise` por nível e % de EXP, e o aviso de evolução.
- **Jogo online (3.9, `docs/ONLINE.md`):**
  - monstros e itens compartilhados;
  - outros jogadores no mapa;
  - grupo com EXP pela tabela do PT;
  - troca, clã, amigos, duelo e chat por canal;
  - skills de grupo e Resurrection.
- **Comandos de GM** (`docs/COMANDOS_GM.md`) e **personagem full**.

### 3.1 Novidades da 4.0 (nov/2026, PROJETO)

Imagens em `docs/img/novidades/` e `docs/img/armaduras/` (todas as armaduras de cada classe, homem e mulher, como ficam no jogo).

**Itens**
- **Raridade** (`core/src/Rules/Rarity.cs`): comum, raro, épico e lendário no próprio id (`*t.e.q`). Cada nível soma uma parte dos status base (12/25/42%) com uma **qualidade sorteada** de 0 a 99% (0,75× a 1,25×); lendário de arma pode vir com um efeito. Drops sorteiam (chefes e elites mais).
- **Variantes do cliente** (`GameDb.FixUnnamedVariants`): os 228 itens que vinham só com nome técnico (`Sword1_5_04`, `Armor_03_02`, `Ring_4_02`…) ocupam os degraus de nível alto da própria linha (41–99) com status um pouco acima e o título *de Elite / Real / Imperial*. Escudos não têm degraus altos: ficam no nível da base, uma qualidade acima. "Amuleto 9–12" viraram **Colar Antigo I–IV** (48–63).
- **Dicas estilizadas** (RichTip), nomes no chão, ouro cai em montinho de moedas, troca de armas (Y), jogar item no chão.
- **Armas furadas/translúcidas:** materiais com alfa viram opacos (`ModelKit.OpaqueWeapon`).
- **GM:** `/item <categoria> [nível]`, `/raridade`, `/randomizar` (`docs/COMANDOS_GM.md`).

**Visual das classes** (`data/class_colors.json`, `shaders/armor_class.gdshader`, `scripts/ClassGear.cs`)
- A armadura muda de cor pela classe de quem veste. Pele detectada por uma **máscara por textura** (áreas grandes, sem buracos), tecido claro neutro, detalhes amarelos viram metal. Ajuste por peça em `"parts"` (ex.: Armadura do Aprendiz do Fighter em carmesim escuro).
- **Fighter:** vermelho/preto; ombreiras e joelheiras da própria armadura mais pesadas conforme o nível.
- **Mechanician:** verde escuro, pele pintada vira cota de malha.
- **Blade Runner com duas garras (PROJETO):** a 2ª garra vai no espaço do escudo (arrastar para ele, ou equipar com a mão esquerda livre; outra arma na direita devolve a garra da esquerda à mochila). Soma os status da 2ª garra (menos o dano), ataca **25% mais rápido** (`balance.json` `dual_claw_speed_pct`) e alterna os golpes: um com a direita, o seguinte com a esquerda, que é a animação original **espelhada** na hora (`ModelKit.EnsureMirrored`, sufixo `_L`). A garra da esquerda é o espelho exato da direita (`CharacterView.AttachMirrored`). Não conta como escudo para skills nem bloqueio. Testes: `tests/DualClawShot.cs` e `tests/DualClawGame.cs`.
- **Blade Runner (Pikeman do Priston Tale):** a armadura leve usa o **modelo da pesada do mesmo nível** (status continuam de leve), índigo com metal prateado, sombreado e metal polido, cota de malha, casaco de duas abas atrás, tabardo azul na frente, espinhos nas ombreiras e avambraço, pedra na joelheira e **máscara moldada no rosto**: 5 estilos, um por opção de rosto da criação. Luvas e botas mais escuras (quase pretas, `class_colors.json` → `slots`) com desgaste na textura (`wear`: granulado de metal, arranhões finos e contorno escuro nas bordas das placas).
- **Nível alto sem repetição (PROJETO, `diversify_highlevel.py`):** cada degrau 41–100 usa outro modelo/peça da mesma família (os maiores degraus das 4 linhas de qualidade de 2008), na cor do degrau, com ícone próprio (`<ícone>_vN`); antes todos eram a peça do nível ~40 tingida. Também cria a **linha leve de nível alto** (armadura, luvas e botas leves 2121/2122/2123 009–020, níveis 42–99) que faltava para Blade Runner, Ranger e Atalanta.
- **Curva de 2007 (`apply_2007_curve.py`, não aplicada):** a tabela ITEM_S de 2007 tem os degraus 9–20 de cada família só com status. A forma da curva é linear (igual à atual) em quase tudo; em armaduras e robes cresce devagar no meio, o que baixaria a defesa dos níveis 44–89 (ex.: 112 → 78 no 69). Ficou pronta para rodar se quiserem.
- **Poção da Forja, Poção da Identidade e Saco do Tesouro** (5119006–008): consertam tudo, devolvem os pontos de atributo e dão um consumível aleatório da faixa (efeitos 19003–19005).
- **Lista por classe:** `docs/EQUIPAMENTOS.md` (`build_class_docs.py`) com as imagens `docs/img/armas` (`tests/WeaponAudit.cs`) e `docs/img/armaduras`.
- **Golpe recebido:** mesmo tempo curto do golpe dado, em vermelho (`effect_player.gd` → `tint`).
- **Grama:** sem o contorno escuro de recorte (a textura é preta na parte transparente), base mais escura que a ponta e some em pontilhado colada na câmera (`grass.gdshader`).
- **Arte de 2008 sem item → itens funcionais (PROJETO, `add_2008_art_items.py`):** o cliente tinha ícones sem item em nenhuma tabela. Viraram:
  - **Elixires** (5119001–005): Menor/Maior recuperam HP e MP juntos; Fúria (ataque +10%), Pele de Pedra (defesa +15%) e Vento (ataque 10% mais rápido, movimento +8%) duram 5 min.
  - **Pergaminhos** (5149001–005), 15–30 min: Sabedoria (EXP +30%, efeito 19001), Fortuna (ouro +50%, efeito 19002), Proteção, Caça e Vigor.
  - **Cristais de invocação** (5191001–011): chamam um monstro aliado por 2 min (`SimulationSummon.cs`). Ele segue o dono, ataca o alvo dele, fica mais forte com o nível do dono e não é alvo do jogador nem dos monstros; um por vez. O Cristal Misterioso sorteia o monstro. Online o aliado existe só para o dono.
  - **Gemas de refino** (5192001–012), em 3 graus: Topázio (+5/10/15% de chance), Safira (o item não se desfaz / perde no máximo 1 nível / não perde nada), Rubi (10/20/30% de subir 2 níveis) e Diamante (ouro 25/50/75% mais barato). Na janela de refino, botão direito na gema escolhe; ela é gasta mesmo se falhar.
  - **Missões:** 18 itens de missão novos nas 9 missões de coleta da Rachel, a Colecionadora (Ilha dos Espíritos, níveis 4 a 37, 19010–19090). Os outros 5 ícones foram para itens de missão que já existiam sem ícone. As 4 tigelas são os ícones certos dos chás 5133017–020.
  - **Drops:** gemas, cristais, elixires e pergaminhos caem raramente pela faixa de nível do monstro (campo `drop` do item; chefes 6×, elites 2×). Elixir Menor/Maior e Pergaminho da Sabedoria também estão no Mercador.
- **Conjuntos (`SetItem`):** já funcionavam (`data/intensify.json` → `sets`, `Intensify.SetBonus`).
- **Ícones do cliente sem item (PROJETO, `use_unused_icons.py`):** as famílias de ícones de acessório continuam além do nível 36/46 do cliente; os acessórios de nível alto usam essas artes originais em vez do ícone tingido (cintos 41–56, anéis 51–96, colares 51–81, tiaras 45–50). As peças de armadura têm ícone feminino (1322xxxx) no cliente: com personagem mulher, o inventário mostra o feminino (`UiKit.ItemIcon`).
- **Armas do cliente sem item (PROJETO, `add_unused_weapons.py`):** o cliente tinha 3 modelos prontos que nenhum item usava (`Object/Item/21110004..06`; 07 e 08 são as mesmas com luz). Viraram itens raros que caem dos monstros da faixa de nível: **Lâmina do Crepúsculo** (espadão, nv 33), **Machado Áureo** (machado de duas mãos, nv 38) e **Escudo do Sol Nascente** (nv 38). Ícones gerados do modelo (`tests/IconRender.cs`) com a moldura dos originais. Todas as linhas das tabelas `Item`/`ITEM_N` (coreana e chinesa) já estão no jogo.
- **Armadura leve sem modelo no cliente (PROJETO, `fix_light_sets.py`):** o conjunto **Vento Furioso** (nv 37–39) não tem modelo nem ícone no cliente de 2008; usa o modelo da linha pesada do Vento (2045/4045/6045) e ícones novos em tom violeta (13212308, 13214308, 13216308). O **Redemoinho** (nv 28–30) não apontava para modelo; usa a linha pesada do Redemoinho (2041/4041/6041).
- **Mechanician (tecnológico):** verde escuro com cota de malha; trilhas de circuito gravadas em todas as armaduras, com brilho verde-ciano que pulsa (`armor_class.gdshader` → `tech`, `tech_color`). A partir do nível 14 (`ClassGear.Mechanician`): núcleo de energia no peito, gerador nas costas (aletas acesas e visor; exaustores do nível 35 em diante) e medidor aceso no antebraço, encaixados na superfície medida da armadura.
- **Knight (celestial):** branco perolado, azul e dourado claro; capa longa (4 estilos por armadura, fixa e moldada nas costas, com balanço leve e sem atravessar as pernas); ombreira e joelheira um pouco mais cheias.
- **Priest:** lilás; véus transparentes em camadas nas costas.
- Ranger, Atalanta e Magician: cor original por enquanto.

**Mundo**
- **Dia e noite** (48 min de jogo), relógio, chuva e trovões, clima amaldiçoado nas zonas altas, opções de gráfico.
- **Postes, castiçais e farol acendem à noite** (`scripts/MapLamps.cs`, `data/lamps.json`): a luz vai no vidro da lanterna, com halo, mancha no chão e luz nos personagens.
- **Grama viva** (`shaders/grass.gdshader`): tufos, juncos, samambaias, flores e trepadeiras balançam com o vento e abrem quando o jogador passa; o chão fica parado.
- Névoa da tela de escolha de personagem mais fraca; sem a linha de direitos do cliente original.

**Combate e interface**
- Golpe e crítico estouram e somem em ~0,35/0,5 s; números de dano saltam e somem em ~0,55 s (Morris Roman, meio transparentes).
- Skills de 2007 pedem a arma da tabela (Atalanta: dardo; skills de escudo: escudo). Buffs que vinham com duração 0 ganham 60 s; grupos que não acumulam (`data/buff_groups.json`) aparecem na dica.
- Pedra de Retorno e Pedras de Viagem, 2ª barra de atalhos com teclas configuráveis, NPCs e quests no mapa.


---

## 4. Organização do código

```
LaxeLore/
├── core/                 LaxeLore.Core — C# puro (netstandard2.1), sem Godot. O mesmo código no cliente e no servidor.
│   ├── src/Data/         GameDb (data/*.json), CraftDefs (coleta, receitas, refino, brilho, conselheiro), Json
│   ├── src/Model/        Character, FullCharacter, Warehouse...
│   ├── src/Rules/        Formulas (combate, regras do PT), Intensify (refino), ItemRef (estado da peça no id)
│   ├── src/World/        Simulation (+ 2008, Quests, Craft, Wear, Gauge, Speech, Zones, Net, GmCommands)
│   ├── src/Net/          NetLink (TCP, JSON por linha), OnlineClient (lado do cliente do jogo online)
│   └── tests/            dotnet run -- ../..
├── server/               servidor .NET (Server.cs) e server/tests (servidor + 3 clientes no mesmo processo)
├── scripts/              cliente Godot: Hud*.cs (Quests, Craft, Aging, Wear, Gauge, Zones, Adviser, Online), WorldView...
├── data/  assets/  tests/  docs/ (ARQUITETURA, FORMULAS, FALTANDO, COMANDOS_GM, ONLINE)
```

- **Papéis da `Simulation` (3.9):**
  - `SimRole.Local`: jogo sozinho.
  - `SimRole.Client`: personagem local; monstros e itens vêm do servidor, com ids a partir de 1.000.000. Outros jogadores usam ids a partir de 2.000.000.
  - `SimRole.Server`: monstros, itens no chão e um representante de cada jogador.
- **Estado de cada peça no id do item:** `1111003+5.1~12` = refinado +5 em ataque físico, com durabilidade 12.
- **Regra de ouro:** o núcleo não conhece o Godot.

---

## 5. Toolkit: como os dados saem do jogo original

`LaxeLore_Toolkit/tools` (Python 3).

| Script | Gera |
|---|---|
| `extract_data.py` | todas as tabelas `.PDA` em JSON |
| `nif2gltf.py`, `nifload.py`, `textures.py`, `convert_all.py` | conversor NIF/KF → glTF |
| `effect2json.py` | efeitos (`Object/effect/*.nif`) → glb + json (também os 69 brilhos de refino 425GGNN) |
| `map2gltf.py`, `build_godot_assets.py` | mapa completo e `.grid` |
| `build_2008.py` + `names_2008_pt.py` | mundo do cliente 2008 |
| `build_gm_maps.py`, `build_gm_spawns.py` | mapas sem entrada e os monstros deles |
| `build_items_2008.py` + `item_names_2008_pt.py` | itens de 2008, lojas, equipamento inicial |
| `build_skills_2008.py` | skills de 2008 |
| `build_quests_2008.py` | quests |
| `build_craft_2008.py` | receitas e coleta |
| `build_intensify_2008.py` | refino, conjuntos e **brilho do refino** (`IntensifyEffect` → `glow` por tipo de arma) |
| `build_advise_2008.py` | **conselheiro** (`Advise` → `data/advise.json`, dicas traduzidas e ajustadas aos controles) |
| `build_highlevel.py` | **nível 40–100** (PROJETO): itens novos tingidos, elites, zonas, Guardião dos Abismos. Rode **depois** de `build_items_2008.py` e `build_2008.py` (refaz o que gerou antes) |
| `build_faces_2008.py`, `build_sounds_2008.py`, `build_sounds.py`, `build_ui.py` | rostos, sons, interface |
| `object_collision.py`, `fix_grid.py`, `ground_offset.py` | chão e colisão |
| `build_item_docs.py` | **docs/ITENS.md** e as folhas de ícones (`docs/img/itens/`), a partir de `core/tests --catalog` |

**Ordem para regerar tudo:**
1. `build_world.py <2007>`
2. `build_2008.py`, `build_gm_maps.py`, `build_gm_spawns.py`
3. Itens e skills:
   1. `build_items.py`
   2. `build_items_2008.py`
   3. `build_skills_2008.py`
   4. `build_skill_texts.py`
4. Quests, criação, rostos e conselheiro:
   1. `build_quests_2008.py`
   2. `build_craft_2008.py --models`
   3. `build_intensify_2008.py`
   4. `build_faces_2008.py`
   5. `build_advise_2008.py`
5. `build_highlevel.py`
6. `build_ui.py <2007>` e `build_ui.py <2008> --2008`
7. Sons e efeitos: `build_sounds.py`, `build_sounds_2008.py`, `effect2json.py` (brilhos 42510*)
8. Chão: `object_collision.py`, Godot `tests/GroundBake.cs`, `fix_grid.py`

---

## 6. Formatos decifrados (resumo)

O detalhe completo está em `FORMATS.md` e `RE_REPORT.md`, nas notas do projeto.

- **NIF:** Gamebryo 20.0.0.4 com cabeçalho "90.0.0.4". Escala: 1 unidade = 4 cm; 1 célula = 1 m.
- **Tabelas de 2008 já usadas:** todas as anteriores (ver 3.5), mais estas:
  - `IntensifyEffect` (64 bytes): item, efeitos de brilho 425GG01..13 por nível de refino. GG é o grupo por tipo de arma: 01 espada, 02 espadão, 05 machado e martelo de uma mão, 06 de duas mãos e cajado, 09 arco. Garra e foice não aparecem.
  - `Advise` (268 bytes): `+0` id, `+4` texto, `+260` nível, `+264` % de EXP do nível.
- **Ainda por usar:** `SkillTreeUI` (árvore de skills), `PcEffect`, `PkEffect`, `Emotion`, `Message`.

---

## 7. O que é ESTIMATIVA (não veio do original)

- **Combate:** `docs/FORMULAS.md` separa ORIGINAL, ORIGINAL do PT e PROJETO.
- **Evolução:** pontos por estágio; exame do Knight/Mechanician/Atalanta.
- **Monstros:** atributos de 108 dos 146 originais e todos os de elite.
- **Drops, lojas, rotas de navio, coleta, decomposição.**
- **Refino:** chance e falha são do PT; custo e bônus por nível são PROJETO. O brilho de garra, foice e lança também é PROJETO.
- **Desgaste, barra de combate, falas.**
- **Nível 40–100 (3.7), todo PROJETO:**
  - itens: reta pelos dois últimos da linha; o ataque cresce 1,4× mais rápido;
  - elites: dano ×(1 + nível/10), vida ×0,8;
  - zonas e níveis de entrada.
- **Conselheiro:** 15 das 41 dicas ficaram de fora (falam de recursos que não existem). As outras foram ajustadas aos controles.
- **Online (3.9):** todo o servidor.
  - O cliente é confiável: bom para jogar entre amigos.
  - Distância de grupo de 45 m (`PARTY_GETTING_DIST` do PT).
  - Duelo sem morte.
  - Espera de 15 s para renascer.

---

## 8. O que falta

Lista completa em `docs/FALTANDO.md`.

- **Ainda não feito:**
  - cor e peças próprias para Ranger, Atalanta e Magician;
  - janelas de PvP de 2008 (pontos de PK, contador de mortes);
  - memória de teleporte;
  - Basic Combination e Pet Control;
  - servidor "à prova de trapaça" (hoje o cliente decide dano e itens).
- **Nem o cliente de 2008 traz:** as Savanas (40007/40008), estatísticas completas de monstro, o servidor original e conteúdo acima do 40.

### Próximos passos sugeridos
1. Visual de Ranger, Atalanta e Magician (mesmo sistema da 4.0).
2. Servidor autoritativo: personagem salvo no servidor, dano sorteado no servidor, contas.
3. Trocar a arte por arte própria antes de publicar.

---

## 9. Testes e ambiente

| Teste | Comando |
|---|---|
| Núcleo | `cd core/tests && dotnet run -- ../..` |
| Auditoria | `cd core/tests && dotnet run -- ../.. --audit`. Usa de verdade todas as skills ativas das 40 classes (541 usos) e confere a colisão dos 13 mapas: NPCs, chegadas, grupos de monstros, coleta, caminhos a pé e monstros fora do chão |
| Online sem tela | `cd server/tests && dotnet run -- ../..`. Testa servidor + 3 clientes: combate, EXP de grupo, chat, troca, clã, amigos, cochicho, duelo, skills de grupo e Resurrection |
| Online com tela | Servidor na porta 7272, depois `LAXELORE_PORT=7272 xvfb-run godot --rendering-driver vulkan -s tests/OnlineShot.cs` |
| Cliente | `godot --headless -s tests/ClientTest.cs` |
| Capturas | `CraftShot`, `QuestShot`, `PromoteShot`, `GmShot`, `ZonesShot` (nível alto), `GlowShot` (brilho), `AdviserShot`, `FacesShot`, `UiWinShot -- NOME` |
| Armaduras (4.0) | `ArmorAudit -- <classe> <gênero> usaveis` (todas as que a classe veste, uma por nível; as de `docs/img/armaduras/`), `WorldArmorShot -- <gênero> <classes> <níveis>` (dentro do jogo), `ArmorShot`, `OneArmor -- <classe> <gênero> <ids>`, `MaskShot` (máscaras), `ClothTest` (capa correndo) |
| Mundo (4.0) | `LampShot -- <mapa> <textura> <hora>` (luzes), `GrassShot -- <mapa>`, `DayShot`, `FloatShot` (golpes) |
| Catálogo | `cd core/tests && dotnet run -- ../.. --catalog cat.json` e `python3 LaxeLore_Toolkit/tools/build_item_docs.py cat.json LaxeLore`; `--topbody` lista as armaduras mais fortes; `--variantes` confere as variantes |

- **Antes dos testes**, rode `godot --headless --import`.
- **No Linux sem placa de vídeo:** use `VK_ICD_FILENAMES=/usr/share/vulkan/icd.d/lvp_icd.json` (lavapipe) e o binário **mono**.

---

## 10. Histórico de versões (resumo)

| Versão | O que entrou |
|---|---|
| 1.x | Engenharia reversa, conversor NIF → glTF, primeiro protótipo |
| 2.0–2.7 | Núcleo C#, interface original, sons, evolução, personagem full |
| 3.0 | **Mundo do cliente 2008** |
| 3.1 | **Itens de 2008** |
| 3.2 | **Skills de 2008 (híbrido)** |
| 3.3 | **Comandos de GM** |
| 3.4 | **Quests de 2008** |
| 3.5 | **Coleta, criação, refino, conjuntos, desgaste, barra de combate**, falas e sons de monstros |
| 3.6 | **Regras do Priston Tale** (acerto, crítico, bloqueio, refino, preços); skills de 2007 do 3º ao 5º estágio para as classes de 2008 |
| 3.7 | **Nível 40 ao 100**: 692 itens, 80 elites, 8 zonas, Guardião dos Abismos |
| 3.8 | **Brilho do refino** (`IntensifyEffect`), resultado do refino, **conselheiro** (`Advise`) |
| 3.9 | **Jogo online**: servidor .NET, grupo, troca, clã, amigos, duelo, chat, skills de grupo, Resurrection. Depois: loja de nível alto do Darion |
| 4.0 | **Visual e itens**: cor e peças por classe (Blade Runner Pikeman com máscaras, capa do Knight, véus da Priest), raridade com qualidade, variantes do cliente como progressão 40–100, dia/noite e clima, luzes à noite, grama viva, combate mais rápido, catálogo de itens |
