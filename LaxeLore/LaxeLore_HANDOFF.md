# LaxeLore — documento de passagem do projeto

Este documento descreve o projeto inteiro para quem vai continuar o trabalho, numa conta do Claude ou não: o que já existe, como abrir, como o código está organizado, como os dados foram tirados do jogo original e o que falta.

Versão atual: **Protótipo 3.3** (outubro de 2026) — mundo, itens e skills do cliente de dez/2008, comandos de GM.

---

## 1. O que é o projeto

O LaxeLore é a restauração de um MMORPG coreano de 2007 que nunca foi lançado. Ele é o antecessor do Priston Tale 2, feito em Gamebryo pela Yedang/Triglow (e-motion).

- **O que sobreviveu:** dois clientes. O instalador `Laxelore.exe` (382 MB, `PTGameD.exe` de 2007-03-05) e,
  desde a 3.0, o **cliente v1.0.337 de dez/2008** (`PTGameR.exe`, 843 MB), guardado na Release `v1` do repositório
  privado `tigrinacc/laxelore-big`. O de 2008 é a base nova: 15 mapas na tabela, 180 monstros, 220 NPCs,
  1.936 itens, 182 quests, criação, refinamento e a tabela oficial de evolução.
- **O que se perdeu:** o servidor nunca foi achado. Tudo o que ele fazia (combate, drops, evolução de classe, regras de quest) é recriado aqui e vem marcado como **PROJETO** no código e na documentação.

**Objetivo:** um jogo jogável e moderno com a arte e os dados originais. Ele roda hoje no **Godot 4.4.1 .NET** e tem um núcleo em **C# puro** que vai ser reaproveitado no servidor e numa futura migração para a **Unity**.

**Licença:** modelos, texturas, sons, textos e interface são da Triglow/Yedang. Servem para estudo e protótipo e **precisam ser trocados antes de qualquer publicação**.

### Preferências do dono do projeto
- Conversa em **português do Brasil**. Fuso America/Sao_Paulo.
- Entrega sempre o **projeto completo em .zip**, com uma única pasta `LaxeLore/` na raiz, mais o toolkit em outro .zip.
- O projeto também está no GitHub, no repositório privado `tigrinacc/laxelore` (pastas `LaxeLore/` e `LaxeLore_Toolkit/`), compartilhado com o sócio.
- No PC dele o projeto fica em `C:\Users\Pichau\Desktop\LaxeLore`.
- Gosta de saber o que veio do jogo original e o que é estimativa.

---

## 2. Como abrir e jogar

1. Instale o **.NET SDK 8** e o **Godot 4.4.1 .NET** (a edição ".NET", não a padrão).
2. No Godot: Importar → `LaxeLore/project.godot`. A primeira importação leva de 15 a 30 minutos (cerca de 550 sons, 450 modelos e 6 mapas grandes).
3. Clique em **Build** (martelo) e depois em **F5**.

**Fluxo:**
1. Login (qualquer conta).
2. Servidor.
3. Seleção de personagem no cenário 3D original.
4. Criação de personagem, que tem também o botão **CRIAR PERSONAGEM FULL**.
5. Carregamento.
6. Ilha dos Espíritos (perto do capitão da guarda Schatten Yager).

### Controles

| Ação | Tecla ou mouse |
|---|---|
| Andar | WASD/setas ou clique no chão |
| Correr | R |
| Atacar, falar ou pegar | clique, ou **F** no mais perto |
| Próximo alvo | Tab |
| Pular | Espaço |
| Girar a câmera | botão direito arrastando, ou Q/E |
| Zoom | roda do mouse |
| Inclinar a câmera | PageUp/PageDown |
| Barra de atalhos | 1..0 |
| Inventário / personagem / skills | I / C / K |
| Mapa / minimapa | M / N |
| Chat | Enter |
| Sistema | Esc |
| Opções (câmera e som) | O |
| Hora do dia | T |

---

## 3. O que já funciona

- **Interface original inteira**, lida do `GameUI.UID` (2.021 controles, 364 texturas) e traduzida:
  - telas de entrada, HUD, inventário com 3 abas e prévia 3D, ficha, skills, loja, armazém da conta, mestre de skills, mapa da região e minimapa;
  - chat com abas, sistema, ajuda e caixas de mensagem;
  - arrastar e soltar entre janelas.
- **Mapas (cliente 2008):** Ilha dos Espíritos, Floresta Canção do Vento, Floresta Canção do Crepúsculo, Mioden
  (cidade), Ilha dos Espíritos Malignos e Floresta Canção da Tempestade, com céu, luz por hora do dia, minimapa e música.
  - A grade de chão foi re-assada a partir do terreno 3D.
  - Viagem de navio entre os portos (tabela `PORTAL`; as duas ilhas malignas são rota PROJETO).
- **NPCs:** 172 NPCs nos lugares e ângulos originais, com lojas, armazém, mestres de skill, capitães e guardas que
  patrulham (rotas do `.MON`). Falas da tabela `Speech` traduzidas.
- **Monstros:** 146 tipos, 4.866 monstros. Só os que estão a menos de 70 m do jogador ganham modelo 3D.
- **Personagens:** 8 classes × 2 gêneros, com rosto, cabelo, 9 cores de cabelo e equipamento visível.
- **Evolução de classe:** 4 estágios por classe, nos níveis 20/40/60/80 (ORIGINAL, tabela `Promotion` de 2008), no mestre de skills da própria classe.
  - Cada estágio libera a próxima camada de skills e dá +5 pontos.
- **Skills (híbrido, desde a 3.2):** Fighter, Blade Runner, Ranger, Magician e Priest usam as **skills de 2008** (10 por classe: 5 iniciais e 5 do 2º estágio, 10 níveis cada), aprendidas lendo o livro de cada nível (no inventário ou comprando com o mestre da classe). As 31 passivas de 2008 (treinos, maestrias de arma, regeneração) valem para as classes que a árvore libera. Mechanician, Knight e Atalanta, que não eram jogáveis em 2008, ficam com as 152 skills de 2007 (camadas 1–5 nos mestres).
  - Efeitos das skills de 2008: dano extra, vários golpes, ignorar defesa, atordoar, congelar, sono, cegueira, confusão, sangramento/veneno/queimadura, roubo de HP, fortalecimentos, invisibilidade, escudos de fogo e gelo (`core/src/World/Simulation2008.cs`).
  - Descrição e efeitos por nível vêm do `Skill_SubInfo` original, traduzidos.
- **Itens (2008):** 1.915 itens do `Item` + `ITEM_N` (`build_items_2008.py`). Os efeitos (atributos, dano, defesa, crítico, regeneração, velocidade, resistências, fixos e %) valem no combate; nível exigido e linha de classe (pesada 1/2/5, leve 3/4/6, robe 7/8) são checados ao equipar. Lojas originais do `NPCShop` por título do NPC (`data/shops_by_title.json`).
- **Sons:** música por mapa, golpes por tipo de arma, vozes masculina e feminina, monstros, skills, passos e interface. Volumes ficam nas opções.
- **Jogabilidade:**
  - pulo;
  - auto-alvo das skills (sem alvo, pega o monstro mais perto);
  - nível máximo 100;
  - apagar personagem (o OK da caixa de confirmação estava escondido; corrigido na 2.7).
- **Personagem full (teste):** último estágio, nível 100, 2 bilhões de ouro, skills no máximo e o melhor equipamento com arte.

---

## 4. Organização do código

```
LaxeLore/
├── core/                 LaxeLore.Core — C# puro (netstandard2.1), sem Godot. Mesmo código para servidor e Unity.
│   ├── src/Data/         GameDb (carrega data/*.json), Json, TerrainGrid
│   ├── src/Model/        Character (ficha salva, evolução, skills), FullCharacter, Warehouse...
│   ├── src/Rules/        Formulas (combate: ORIGINAL x PROJETO)
│   ├── src/World/        Simulation: autoridade do mundo. Recebe comandos (CmdMove, CmdSkill, CmdPromote...)
│   │                     e emite SimEvent (Hit, Died, SkillCast, LevelUp, Travel...)
│   └── tests/            testes do núcleo: dotnet run --project core/tests -- .
├── scripts/              cliente Godot: só desenha o que a simulação diz e transforma tecla/clique em comando
│   ├── Game.cs           autoload: banco de dados, saves (user://saves), armazém, Sfx
│   ├── FrontEnd.cs       login → servidor → seleção → criação → carregando
│   ├── WorldView.cs      mundo 3D, visões das entidades, eventos, sons de combate
│   ├── Hud.cs            todas as janelas do jogo
│   ├── OrigUi.cs         monta qualquer janela original a partir de data/ui.json
│   ├── UiKit.cs          tooltips (itens/skills), botões, ícones (com ícone gerado p/ skills sem arte)
│   ├── CharacterView.cs  personagem montado por partes (glTF) + animações
│   ├── CameraRig.cs, Sfx.cs, ModelKit.cs (efeitos), effect_player.gd, SkyDome.cs, IntroStage.cs...
├── data/                 tudo em JSON aberto (gerado pelo toolkit, veja §5)
├── assets/               glTF (.glb) + PNG + OGG/MP3: characters, parts, items, monsters, npcs, maps, effects,
│                         icons, skills, ui/orig, sound, sky, minimap, intro
├── tests/                testes Godot (ClientTest, FrontShot, HudShot, PromoteShot, SkillAnimTest, TooltipDump...)
└── docs/                 ARQUITETURA.md, FORMULAS.md, FALTANDO.md
```

**Regra de ouro:** o núcleo não conhece o Godot. O que o jogo decide fica em `core/`. O que só aparece na tela fica em `scripts/`. Isso deixa o servidor e a Unity usarem o mesmo núcleo.

---

## 5. Toolkit: como os dados saem do jogo original

`LaxeLore_Toolkit.zip` traz `tools/` (Python 3) e `vendor/pyffi` (PyFFI com patch). A raiz do jogo é a pasta onde o instalador extraiu `PTGameD.exe` e `resource/`.

| Script | Gera |
|---|---|
| `extract_data.py` | todas as tabelas `.PDA` em JSON (para estudo) |
| `nif2gltf.py`, `nifload.py`, `textures.py` | conversor NIF/KF → glTF (aceita a versão inventada 90.0.0.4 e texturas em NiPixelData; nomes `Arquivo#textura.bmp` resolvidos) |
| `convert_all.py` | conversão em lote (monstros, NPCs, peças, itens, mapas, texturas) |
| `map2gltf.py`, `build_godot_assets.py` | mapa completo (terreno + objetos + spawns) e `.grid` de chão |
| `build_2008.py` + `names_2008_pt.py` | **mundo do cliente 2008**: mapas, grade, céus, ambiente, monstros, NPCs, portos, minimapas, falas, coletáveis, curva de EXP (`data/world.json`, `npcs.json`, `monsters.json`, `<Pasta>_spawns.json`...) |
| `build_world.py` | (cliente 2007) personagens, NPCs, mundo, portos, minimapas, skills (`skills.json`...) |
| `fill_skill_anims.py` | empresta animações para as skills que não têm no cliente (camadas 3–5) |
| `build_items.py` / `patch_item_stats.py` | itens (stats do ITEM_S + modelos/ícones), classes, animações do jogador, efeitos |
| `build_skill_texts.py` + `skill_texts_pt.py` | descrição e efeitos por nível das skills (Skill_SubInfo) traduzidos |
| `effect2json.py` | efeitos .nif → glb + json de trilhas/partículas (tocados por `effect_player.gd`) |
| `build_ui.py`, `uid2json.py` | interface original (`GameUI.UID`) → `data/ui.json` + `assets/ui/orig` |
| `build_sounds.py` | músicas e sons (wav → ogg) + `data/sounds.json` |
| `object_collision.py`, `fix_grid.py`, `ground_offset.py` | bloqueio por objetos, saída do navio, bordas do chão |

**Ordem para regerar tudo** (`<2007>` = pasta do instalador de 2007; `<2008>` = pasta `LaxeLore-Big` do cliente de 2008):
1. `build_world.py <2007>` (personagens, skills) — os mapas de 2007 não são mais usados
2. `build_2008.py <2008> <projeto>` (mundo inteiro; ~25 min)
3. `fill_skill_anims.py`
4. `build_items.py`
5. `build_skill_texts.py`
6. `build_ui.py`
7. `build_sounds.py`
8. `object_collision.py`
9. Godot `tests/GroundBake.cs`
10. `fix_grid.py`

Cada script explica no cabeçalho de onde vem cada campo.

---

## 6. Formatos decifrados (resumo)

O detalhe completo está em `FORMATS.md` e `RE_REPORT.md`, nas notas do projeto.

### Modelos e animações
- **NIF:** Gamebryo 20.0.0.4 com cabeçalho trocado para "90.0.0.4".
- **Texturas:** são `.nif` com um único `NiPixelData` (DXT1).
- **Skinning:** a inverse-bind é `NiSkinData.bone_list[i]` sozinha.
- **Escala:** 1 unidade = 4 cm; 1 célula de mapa = 1 m.

### Mapas
| Arquivo | Conteúdo |
|---|---|
| `.PCC` | grade do terreno (altura e bloqueio) |
| `.QMO` | objetos do cenário |
| `.MON` | zonas de monstros, NPCs (x1 = x2) e coletáveis; no cliente 2008 o byte +20 de cada registro diz quantos pontos de patrulha vêm depois (9 bytes cada: u8, u32 x, u32 y) |
| `.cfg` | luz, névoa e BGM; `[NPC]` = ângulo de cada NPC (em Mioden, centésimos de grau) |

No cliente 2008 cada mapa é uma pasta `resource/Object/map/<10001..>` com `map.PCC/MON/qMO/cfg`, o terreno em
`bottom.nif` e a tabela `Map` do `language/korea/Param.pda` ligando o id (40001) à pasta, música, céus e à área do minimapa.

### Tabelas do cliente 2008 (`language/korea/Param.pda`, 67 tabelas)
Decifradas: `Map`, `Monster` (+612 nível, +616 modelo, +672 escala), `NPC` (+36 modelo, +72.. peças, +88 ícone),
`PORTAL`, `Promotion`, `Collect`, `Speech`, `Sky`, `BGM`, `NPC_ICON`, `USEREXPERIENCE` (offsets em `build_2008.py`).
Decifradas na 3.1: `Item`, `ITEM_N`, `StateEffect`, `IconImage`, `SkinModel`, `NPCShop`, `CreateCharacter` (offsets em `build_items_2008.py`).
Decifradas na 3.2: `SkillBase`, `SKILL_N`, `SkillTree`, `AniInfo` (`build_skills_2008.py`).
Por decifrar: `Quest`/`QuestContent`/`QuestTask`, `NPCDialog`,
`Crafting`, `Intensify*`, `SetItem`, `Hair*`, `Message`.

### `SKILL_N` (188 bytes) e `SkillTree` (20 bytes)
- Id = skill × 10 + (nível − 1). `+11` tipo (1 passiva, 2 ativa, 4 barra de combate), `+12` ação (1 corpo a corpo, 2 à distância, 3 magia, 4 cura, 5 fortalecimento, 6 enfraquecimento), `+13` raio, `+16` alvo, `+17` 16 = em área.
- 5 blocos de efeito a partir de `+24`, iguais aos do `ITEM_N` (código `StateEffect`, fixo/%, valor, 2º valor, duração). `+144` recarga em ms, `+152` MP, `+184` armas permitidas (bits 1–3 mãos; 4 espada, 5 machado, 6 maça, 7 garra, 8 foice, 9 lança, 10 arco, 11 cajado, 12 escudo).
- `SkillTree`: `+12` byte 1 = nível do personagem exigido; `+16` classes (bit k = classe k+1; bit 8+k = a mesma classe depois da 1ª evolução).
- `AniInfo`: registros de tamanho variável (id, kf, eventos de efeito, golpe, som e projétil com o quadro de cada um). `SkillBase +8/+12/+16` apontam para eles (1 mão, 2 mãos, duas armas).

### `ITEM_N` (212 bytes)
- `+8` u16 nível exigido, `+12` classe do item (2 lança, 3 duas mãos, 4 uma mão, 5 escudo, 6 acessório, 7 pesada, 8 leve, 9 robe, 10 joia, 11 consumível, 12 quest, 14 material), `+18` durabilidade, `+20` pilha, `+24` preço, `+40` peso.
- 5 blocos de efeito a partir de `+88` (24 bytes): u16 código `StateEffect`, u8 1 = base / 0 = %, `+6` valor mín., `+10` valor máx., `+20` duração em ms.
- Ícones: `IconImage` aponta para folhas `UI/Item/*.DDS` de 1024 px em células de 64 px (`col | lin<<16`).
- Peças de armadura: o ícone `1321dddd` dá a malha `Object/PC/1121dddd` (homem) e `1122dddd` (mulher). `1221`/`1222` são só as texturas (o `SkinModel` lista malha, textura e ícone; blocos x0xx homem, x1xx mulher).

### Tabelas `.PDA`
- **Cabeçalho:** `u8 versão | u32 n | nome[256] | u32 (linhas<<8 | colunas) | u8 | linhas`.
- **Strings:** CP949, preenchidas com `0xCD`.

### `ITEM_S` (180 bytes)
Os nomes das colunas estão dentro do PTGameD.exe. Offsets em `build_items.py`; efeito de cada campo em `docs/FORMULAS.md`.
- **Corrigido na 2.7:** `+132/+134` não são "nível e força exigidos" (são faixas de bônus aleatório).
- **Corrigido na 2.7:** o cinto dá **limite de peso**, não HP.
- **Ainda em aberto:** a exigência original é `EquipLimitType/Value` (+46/+48). Ela não é aplicada porque os itens iniciais pedem mais do que o personagem inicial tem.

### `Skill_S` (160 bytes por nível)
- **Custo e tempos:** preço +39, MP +43, recarga +49, duração +51.
- **Efeitos:** 6 blocos de 16 bytes a partir de +53, com o valor em +61+16i e o 2º valor (u16) em +65+16i.

### `Skill_SubInfo` (ClientRes, 3680 bytes)
id, nome, 6 linhas de efeito com `%d` (uma por bloco do Skill_S) e a descrição.

### Outras tabelas
| Tabela | Conteúdo |
|---|---|
| `SkillEffect.pda SkillInfo` | animação (.kf), frames, frames de acerto e efeitos de cada skill |
| `MiniMap +88` | música de cada mapa |
| `MonSound +40` | sons de monstro |
| `PCSound` | sons de arma |

**Vozes, passos e cliques** vêm de endereços do executável (veja `build_sounds.py`).

---

## 7. O que é ESTIMATIVA (não veio do original)

- **Fórmulas de combate** (HP, dano, defesa, acerto, crítico, absorção, evasão, limite de peso): `docs/FORMULAS.md` separa ORIGINAL e PROJETO e guarda todos os coeficientes em `Formulas.F`.
- **Evolução de classe:** os níveis (20/40/60/80) são originais; os +5 pontos por estágio e a camada de skill que cada
  estágio libera são PROJETO (`ClassDef.PromoteLevel`, `Character.MaxSkillTier`). A quest de evolução ainda não existe.
- **Atributos de 108 dos 146 monstros:** o cliente de 2008 não traz as estatísticas; são estimadas pelo nível
  (`build_2008.py: estimate_attrs`). Os outros 38 usam o `MONSTER_S` do cliente inglês de ago/2008.
- **Lojas:** as listas são as originais (`NPCShop`); a ligação título do NPC → loja (`SHOP_OF_TITLE`) é dedução.
- **Itens iniciais** dos Mechanician, Blade Runner e Atalanta (o `CreateCharacter` só tem as classes 1, 3, 4, 7 e 8) e as poções iniciais.
- **Linha de classe das armaduras** (pesada/leve/robe) e o peso de cada efeito no combate (`Formulas.Make`).
- **Rotas de navio para as ilhas malignas** (50201/50202).
- **Drops** (o MONSTER_S só tem o que o monstro veste).
- **Papel de alguns sons de interface** (clique, nível, viagem).
- **Animações das skills das camadas 3–5 (2007):** são emprestadas (`fill_skill_anims.py`).
- **Skills de 2008:** a divisão híbrida das classes; o mestre vender o livro; as fórmulas (dano = golpe × % + valor fixo; cura = valor + Espírito/2; dano contínuo = 2º valor no total; raio de área = metade do valor da tabela); sem grupo, "grupo" e "jogador" valem só para si mesmo; Resurrection e a barra de combate não fazem nada ainda.
- **Ícones gerados** para as skills sem ícone.

---

## 8. O que falta

Lista completa e fontes em `docs/FALTANDO.md`.

- **Migração para 2008 em andamento** (tabela de etapas em `docs/FALTANDO.md`): itens, skills, quests, coleta,
  criação, refinamento, personagens (armaduras femininas), sons dos monstros novos e interface de 2008.
- **Nem o cliente de 2008 traz:** as Savanas (40007/40008, sem pasta), monstros nas Catacumbas, estatísticas de
  monstro e o servidor.
- **Ainda não feito no jogo:**
  - quests;
  - grupo, clã e amigos;
  - troca entre jogadores;
  - aging/refinamento;
  - durabilidade gastando;
  - exigência de atributo dos itens;
  - rede: servidor com o mesmo `core/` (o emulador Python antigo do cliente original está em `TUTORIAL.md`).

### Próximos passos sugeridos
1. Quests de 2008 (`Quest`/`QuestContent`/`QuestTask`, `NPCDialog`), começando pela quest de evolução em Mioden.
2. Coleta e criação (`Collect`, `Crafting`) e refinamento (`Intensify*`).
3. Servidor: hospedar `Simulation` num processo .NET com rede. Os comandos e eventos já são o protocolo.
4. Trocar a arte por arte própria antes de publicar.

---

## 9. Testes e ambiente

| Teste | Comando |
|---|---|
| Núcleo | `dotnet run --project core/tests -- .` (evolução, full, combate, pulo, navio, chão, saves) |
| Cliente | `godot --headless -s tests/ClientTest.cs` (cria personagem, luta na Ilha, navio até Mioden, loja, mestre, armazém, sons) |
| Mapas | `xvfb-run godot --rendering-driver vulkan -s tests/MapTour.cs [-- 40001 40006]`; um ponto: `tests/Spot.cs -- mapa x y` |
| Skills de todas as classes | `godot --headless -s tests/SkillAnimTest.cs` (cada skill toca animação e efeito) |
| Comandos de GM (capturas dos mapas só de GM) | `xvfb-run godot --rendering-driver vulkan -s tests/GmShot.cs` |
| Skills de 2008 (capturas) | `xvfb-run godot --rendering-driver vulkan -s tests/SkillShot.cs` (Ranger evoluído: mestre, livro, janela de skills, combate) |
| Capturas | `xvfb-run godot --rendering-driver vulkan -s tests/FrontShot.cs`, `HudShot.cs`, `PromoteShot.cs` (saem em `screenshots/`) |

**Antes dos testes** (inclusive depois de trocar sons ou modelos), rode `godot --headless --import`.

**No Linux sem placa de vídeo:** use `VK_ICD_FILENAMES=/usr/share/vulkan/icd.d/lvp_icd.json` (lavapipe).

**Atenção:** o binário precisa ser o **mono** (`Godot_v4.4.1-stable_mono_linux.x86_64`). O godot comum não carrega os scripts C#.

---

## 10. Histórico de versões (resumo)

| Versão | O que entrou |
|---|---|
| 1.x | Engenharia reversa, conversor NIF → glTF, emulador Python, primeiro protótipo |
| 2.0–2.3 | Núcleo C#, simulação, skills, lojas, NPCs, 3 mapas, navio |
| 2.4 | Interface original inteira, entrada 3D, criação de personagem original |
| 2.5 | Músicas e sons, chão re-assado, saída do navio, pulo, HUD alinhado |
| 2.6 | Evolução de classe, CRIAR PERSONAGEM FULL, nível máximo |
| 2.7 | Apagar personagem consertado; stats do ITEM_S corretos e aplicados; descrições originais das skills traduzidas; texturas das armas Lv08 recuperadas; auto-alvo; levantamento do que falta |
| 3.0 | **Mundo do cliente 2008**: 6 mapas, 146 monstros, 172 NPCs (guardas patrulhando), portos novos, Mioden, níveis oficiais de evolução, curva de EXP de 2008, minimapas de 2008, monstros desenhados só por perto |
| 3.3 | **Comandos de GM** no chat (`docs/COMANDOS_GM.md`); 7 mapas sem entrada (Catacumbas, passagens, cavernas) convertidos e acessíveis com `/ir` |
| 3.2 | **Skills de 2008 (híbrido)**: 86 skills (10 por classe para Fighter, Blade Runner, Ranger, Magician e Priest + 31 passivas) com ícone, animação e efeitos originais; 810 livros ensinam; mestre vende o livro |
| 3.1 | **Itens de 2008**: 1.915 itens com ícone, modelo e peças dos dois gêneros, efeitos do `ITEM_N`, nível e classe exigidos, 10 lojas originais, equipamento inicial do `CreateCharacter` |
