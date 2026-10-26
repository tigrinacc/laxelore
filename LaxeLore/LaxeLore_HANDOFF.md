# LaxeLore — documento de passagem do projeto

Este documento descreve o projeto inteiro para quem vai continuar o trabalho, numa conta do Claude ou não. Ele cobre:
- o que já existe;
- como abrir;
- como o código está organizado;
- como os dados foram tirados do jogo original;
- o que falta.

Versão atual: **Protótipo 3.9** (outubro de 2026). Tem:
- o mundo, os itens, as skills, as quests, a coleta, a criação, o refino, o desgaste e a barra de combate do cliente de dez/2008;
- regras do Priston Tale;
- conteúdo do nível 40 ao 100;
- conselheiro;
- jogo online com grupo, troca, clã, amigos e duelo;
- comandos de GM.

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
- **Itens:** 1.915 de 2008 + **692 de nível alto** (3.7, do 41 ao 100, tingidos com a cor do nível).
- **Quests, coleta, criação, refino** (até +11, com **brilho original** na arma desde a 3.8), **conjuntos, desgaste, barra de combate.**
- **Conselheiro (3.8):** 26 dicas da tabela `Advise` por nível e % de EXP, e o aviso de evolução.
- **Jogo online (3.9, `docs/ONLINE.md`):**
  - monstros e itens compartilhados;
  - outros jogadores no mapa;
  - grupo com EXP pela tabela do PT;
  - troca, clã, amigos, duelo e chat por canal;
  - skills de grupo e Resurrection.
- **Comandos de GM** (`docs/COMANDOS_GM.md`) e **personagem full**.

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
  - árvore de skills de 2008 (janela `INTER_SKILLINFO_WINDOW` + `SkillTreeUI`);
  - janelas de PvP de 2008 (pontos de PK, contador de mortes);
  - memória de teleporte;
  - Basic Combination e Pet Control;
  - exigência de atributo dos itens;
  - servidor "à prova de trapaça" (hoje o cliente decide dano e itens).
- **Nem o cliente de 2008 traz:** as Savanas (40007/40008), estatísticas completas de monstro, o servidor original e conteúdo acima do 40.

### Próximos passos sugeridos
1. Árvore de skills (`SkillTreeUI`).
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
