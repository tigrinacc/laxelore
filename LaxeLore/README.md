# LaxeLore — Protótipo 4.0 (Godot 4.4 .NET + núcleo C#)

## Como abrir
1. Instale o **.NET SDK 8** (dotnet.microsoft.com) e o **Godot 4.4.1 .NET** (a versão "Godot Engine - .NET", não a padrão).
2. Abra o Godot .NET → Importar → `project.godot`. A primeira importação demora alguns minutos.
3. Clique em **Build** (martelo, canto superior direito) uma vez e depois **F5**.

## O que tem
- **Interface original inteira** (lida do `GameUI.UID` do jogo: 2.021 controles, 364 texturas), em português:
  - **Entrada**: login → escolha de servidor → **seleção de personagem no cenário 3D original** (acampamento do Intro, até 5 personagens nas posições originais) → **criação de personagem** na tenda original (tribo, 8 classes, gênero, rosto, cabelo, **cor do cabelo (9)**, 5 pontos livres de atributo, descrição da classe) → **tela de carregamento** original.
  - **No jogo**: retrato com o rosto do personagem, HP e MP; janela do alvo; barra de atalhos com 10 espaços (1..0); menu; barra de EXP; minimapa original; chat com abas; **conversa com NPC no estilo original** (faixa de diálogo embaixo); sistema (Esc); informações e skills (C/K); inventário (I) com 3 abas e prévia 3D; loja; armazém (3 abas de 45); mestre de skills; mapa da região (M); **mapa de portos** para o navio; ajuda (guia original).
  - **Arrastar e soltar**: itens entre inventário, equipamento, loja e armazém; skills e poções para a barra de atalhos.
- **Mundo do cliente de dez/2008 (v1.0.337)**: começa na **Ilha dos Espíritos**; de navio com o capitão Spankle vai à **Floresta Canção do Vento**, **Floresta Canção do Crepúsculo** e à cidade de **Mioden**. As ilhas "malignas" (**Ilha dos Espíritos Malignos** e **Floresta Canção da Tempestade**) também estão no capitão (rota PROJETO: o cliente não tem porto para elas).
- **172 NPCs** nos lugares e ângulos originais (Mioden tem 105, com guardas que patrulham), **146 tipos de monstro** e 4.866 monstros nos mapas. Só os monstros a menos de 70 m ganham modelo 3D (o jogo original também só desenhava os de perto).
- Montado por `tools/build_2008.py` (toolkit) a partir do cliente de 2008. A interface é a de 2007 mais as janelas novas de 2008 (`data/ui2008.json`: criação, coleta, refino, desgaste, barra de combate).
- **Itens de 2008** (3.1, `tools/build_items_2008.py`): 1.915 itens (764 equipamentos: 13 tipos de arma, armaduras pesadas, leves e robes, mantos, anéis, amuletos, sheltoms), com nome traduzido, ícone, modelo, peças do homem e da mulher e os atributos da tabela `ITEM_N`. Cada armadura só serve para a sua linha de classes e cada item pede o nível original. As 10 lojas originais (`NPCShop`) estão nos NPCs certos e cada classe começa com o equipamento da tabela `CreateCharacter`.
- **Lojas**, **armazém da conta** (todos os seus personagens usam o mesmo; `user://warehouse.json`), **mestres de skills**.
- **Skills de 2008** (3.2, `tools/build_skills_2008.py`): Fighter, Blade Runner, Ranger, Magician e Priest usam as skills do cliente de 2008, 10 por classe (5 iniciais e 5 depois da 1ª evolução), com 10 níveis, ícone, animação e os efeitos originais (atordoar, congelar, sono, cegueira, sangramento, veneno, queimadura, roubo de HP, fortalecimentos, invisibilidade...). Cada nível se aprende **lendo o livro da skill** (botão direito no inventário) ou comprando o livro com o mestre da classe. As 31 passivas de 2008 (treinos, maestrias de arma, regeneração) valem para todas as classes que a árvore libera. Do 3º estágio em diante (níveis 40, 60 e 80) essas 5 classes aprendem no mestre as skills de 2007 da própria classe, porque o cliente de 2008 só tem skills até o 2º estágio (PROJETO). Mechanician, Knight e Atalanta (que não existiam em 2008) continuam com as skills de 2007 nos mestres.
- Equipamento visível, drops, poções, efeitos, fórmulas.
- **Músicas e sons originais** (`assets/sound`, mapa em `data/sounds.json`, gerado por `tools/build_sounds.py`): música da entrada e de cada mapa (troca suave), golpes por tipo de arma (acerto, crítico, bloqueio, erro), gritos/dor/morte do personagem (voz masculina e feminina), sons de cada monstro (ataque, dano, morte), skills com som próprio, passos, cliques e sons de interface (subir de nível, pegar item, viagem). Volumes (geral, música, efeitos, vozes) nas opções (**O**), salvos em `user://audio.json`. O papel exato de alguns sons de interface é uma estimativa.
- **Evolução de classe**: cada uma das 8 classes tem 4 evoluções (Fighter → Mercenary → Berserker → Warrior → Warlord, Knight → Templar → Paladin → Royal Guard → Champion...). Fale com o mestre de skills da sua classe: **Evoluir para...** nos níveis **20, 40, 60 e 80** (tabela `Promotion` do cliente 2008). Cada evolução dá +5 pontos de atributo e libera a próxima camada de skills (camada 3 no 2º estágio, 4 no 3º, 5 no 4º). A 1ª evolução pede o **exame de promoção** (quest do mestre da classe em Mioden; Knight e Mechanician fazem o do Fighter, Atalanta o do Ranger). As skills das camadas 3 a 5 sem ícone no cliente original ganham um ícone gerado (dourado, violeta, vermelho).
- **CRIAR PERSONAGEM FULL** (tela de criação, para testes): a classe escolhida já no último estágio, nível 100, 2 bilhões de ouro, todas as skills no máximo, atributos distribuídos no perfil da classe, o melhor equipamento que tem arte no jogo e poções. Itens de nível mais alto que só existem na tabela (Sword1_11, Bow20, Armor_20...) não têm ícone nem modelo e ficam de fora.
- **Descrições originais**: as skills mostram a descrição e os efeitos de cada nível do `Skill_SubInfo` do cliente (traduzidos), com o valor do nível atual e do próximo. Os itens mostram a lista de efeitos do `ITEM_N` (atributos, dano, defesa, crítico, regeneração, resistências, valores fixos e %), o nível exigido e as classes. Esses efeitos valem no combate (`docs/FORMULAS.md`).
- **Comandos de GM** no chat (`/ajuda`): ir para qualquer mapa (inclusive Catacumbas, passagens e cavernas, que não têm entrada no jogo), nível, ouro, itens, skills, classe, evolução, modo deus, invisível, velocidade, criar e derrotar monstros. Lista completa em `docs/COMANDOS_GM.md`.
- **O que falta** (andamento da migração para 2008 e o que nem o cliente de 2008 traz): `docs/FALTANDO.md`.
- **Quests de 2008** (3.4, `tools/build_quests_2008.py`): 178 quests com textos traduzidos, quadro de quests do NPC, conversa na faixa de diálogo, diário (**L**), rastreador na tela e **!**/**?** em cima dos NPCs.
- **Coleta e criação** (3.5, `tools/build_craft_2008.py`): plantas e lenha nos mapas (clique para coletar, 6 s, a barra original de 2008 aparece). Com o **Artesão** (Dashima, Mioden): 241 receitas na janela de criação de 2008 (materiais, armas, armaduras, acessórios, **chás e sopas** que dão efeito por 10 minutos), técnicas de **decompor** equipamento em pós de elemento (botão direito no inventário com a janela aberta) e de juntar/desfazer pó.
- **Refinamento** (3.5, `tools/build_intensify_2008.py`): com o **Christopher** (Mioden), refine armas (ataque físico ou mágico) e armaduras (defesa, HP ou MP) até **+11** com as pedras (Obsidiana, Opala, Topázio, Granatas, Água-marinha) e os acessórios (Lucidi, Sereneo...). Falha (regra do Priston Tale): até +5 perde 1 nível; do +6 perde 1 ou 2; do +8 o item pode se desfazer. **Conjuntos** (`SetItem`): 4 conjuntos com bônus por peças vestidas.
- **Regras do Priston Tale** (3.6): o LaxeLore usa o motor do Priston Tale; da fonte dele vieram a tabela de acerto, crítico e bloqueio por diferença de nível, as chances e o que acontece na falha do refino (de +8 em diante o item pode se desfazer), preço de venda e de conserto (`docs/FORMULAS.md`).
- **Nível 40 ao 100** (3.7, PROJETO, `tools/build_highlevel.py`): o jogo de 2008 termina no nível 40. Cada linha de equipamento ganhou **12 níveis novos** até o 100 (692 itens: Espada Rúnica, Celeste, Dracônica, Lendária, Ancestral, Abissal, Sagrada, Divina, Eterna, Primordial, Imortal, Suprema...), com os números extrapolados dos últimos itens da linha, o mesmo modelo e o ícone e o modelo **tingidos com a cor do nível**. **80 monstros de elite** (maiores e tingidos) nas **8 zonas de nível alto**: Ilha dos Espíritos Malignos (40+), Floresta da Tempestade (55+), Catacumbas 1º e 2º subsolo (70+, 78+), Passagem e Caverna dos Espíritos (86+, 90+), Passagem e Caverna dos Espíritos Malignos (94+, 97+). Entrada pelo **Guardião dos Abismos** (Darion, ao lado do capitão em Mioden), que também traz de volta e tem uma **loja** com o melhor item de cada linha até o seu nível + 4 (muda conforme você sobe). Os itens também caem das elites.
- **Brilho do refino e conselheiro** (3.8): arma refinada brilha com o efeito original da tabela `IntensifyEffect` (um por nível, de +1 a +11; garra, foice e lança usam o de uma arma parecida, PROJETO); janela de resultado do refino de 2008 ("refinar de novo?"). **Conselheiro** de 2008 (`tools/build_advise_2008.py`): 26 dicas da tabela `Advise` aparecem no balão conforme o nível e a % de EXP, e ele avisa quando dá para evoluir de classe; desliga nas opções (O).
- **Jogo online** (3.9, PROJETO, `server/`, `docs/ONLINE.md`): servidor .NET com o mesmo núcleo. Na tela de servidor, escolha **LaxeLore online**. Outros jogadores aparecem no mapa, os monstros e os itens no chão são compartilhados, e há **grupo** de até 6 (barras originais à esquerda; EXP dividida pela tabela do Priston Tale), **troca** na janela original, **clã**, **amigos** e **duelo**. Também há chat do mapa, do grupo (`@`), do clã (`$`), de todos (`!`) e cochicho (`/c nome`), e a janela de **comunidade** (P). Para rodar o servidor: `cd server && dotnet run -- .. 7171`.
- **Desgaste** (3.5): a arma gasta ao acertar e a armadura ao apanhar; o boneco de aviso de 2008 mostra a peça gasta (amarelo) ou quebrada (vermelho). Peça quebrada não conta. Conserte nos NPCs de arma, armadura e acessório.
- **Barra de combate** (3.5): derrotar monstros acende até 5 lâmpadas (arco ao lado do retrato); as 5 skills de barra (Invencível, Velocidade da Luz, Rugido, Desarmar, Crescimento) gastam todas as lâmpadas e ficam mais fortes com elas.
- **Monstros falam** (balões com as falas originais traduzidas) e têm os **sons de 2008** (26 famílias). **10 rostos** por gênero na criação (5 novos de 2008).
- **Chão e navio**: a altura do chão foi recalculada a partir do terreno 3D (o personagem não afunda mais) e o convés do navio tem saída para o porto em todos os mapas.

- **4.0 (nov/2026, PROJETO):** cada classe com a sua cor e peças próprias (Blade Runner como o Pikeman do Priston Tale, com máscaras que mudam com o rosto; capa do Knight; véus da Priest), raridade com status sorteados, os itens de variante do cliente como progressão do 40 ao 100, dia e noite com chuva, postes e lanternas acesos à noite, grama que balança. Detalhes e imagens em `LaxeLore_HANDOFF.md` (seção 3.1), **catálogo de todos os itens em `docs/ITENS.md`** e as armaduras de cada classe em `docs/img/armaduras/`.

## Controles
- Andar: **WASD** ou setas (relativo à câmera) **ou** clique no chão · **R**: correr
- Clique: atacar / falar com NPC / pegar item · **Tab**: próximo monstro (segurar: nomes dos itens no chão) · **Y**: trocar arma · **F1–F9**: 2ª barra de atalhos · **F**: atacar alvo, ou falar/pegar o mais perto · **Espaço**: pular (passa por cima de cercas e obstáculos baixos)
- Câmera: botão direito arrastando, roda = zoom, **Q/E** girar, **PageUp/PageDown** inclinar, **Home** padrão, **V** liga/desliga "seguir atrás"
- **1..0**: barra de atalhos · **I**: inventário · **C**: personagem · **K**: skills · **M**: mapa · **N**: minimapa · **+/−**: zoom do minimapa
- **Enter**: chat · **Esc**: fecha janelas / menu do sistema · **O**: opções de câmera e som · **T**: hora do dia
- Botão direito (ou duplo clique): equipar/usar, tirar, comprar, vender (com a loja aberta), guardar/retirar (com o armazém aberto).

## Arquitetura (pensada para ir para a Unity)
Veja `docs/ARQUITETURA.md`. Resumo:
- `core/` — **LaxeLore.Core**: C# puro (netstandard2.1, C# 9, sem dependências). Dados, fórmulas, personagem, inventário, armazém, skills, lojas e a **simulação do mundo**. É o mesmo código que vai rodar no servidor e dentro da Unity.
- `scripts/` — cliente Godot em C#: só desenha o que a simulação diz e transforma clique/tecla em comando.
  - `OrigUi.cs` monta qualquer parte da interface original a partir de `data/ui.json` (imagens, botões com estados, textos, medidores, espaços de item, caixa de mensagem).
  - `FrontEnd.cs` (entrada), `IntroStage.cs` (cenário 3D da seleção/criação), `Hud.cs` (jogo).
- `assets/` e `data/` — formatos abertos (glTF, PNG e JSON), lidos igual por Godot e Unity.
  - `data/ui.json` + `assets/ui/orig/` vêm de `tools/build_ui.py`; `data/ui_strings_pt.json` são os textos da interface traduzidos (IDs do StringRes original).

## Testes
- Núcleo (sem engine): `dotnet run --project core/tests -- .`
- Skills de todas as classes (animação e efeito): `godot --headless -s tests/SkillAnimTest.cs`
- Skills de 2008 (capturas): `xvfb-run godot --rendering-driver vulkan -s tests/SkillShot.cs`
- Evolução e personagem full (capturas): `xvfb-run godot --rendering-driver vulkan -s tests/PromoteShot.cs`
- Cliente: `godot --headless -s tests/ClientTest.cs` (cria personagem, luta na Ilha dos Espíritos, viaja para Mioden, compra, aprende skills, armazém)
- Mapas (capturas): `xvfb-run godot --rendering-driver vulkan -s tests/MapTour.cs [-- 40001 40006]` · um ponto: `tests/Spot.cs -- mapa x y [dist incl giro nome]`
- Telas de entrada (com capturas): `xvfb-run godot --rendering-driver opengl3 -s tests/FrontShot.cs`
- Interface do jogo (capturas): `xvfb-run godot --rendering-driver opengl3 -s tests/HudShot.cs`
- Quests (capturas): `xvfb-run godot --rendering-driver vulkan -s tests/QuestShot.cs`
- Coleta, criação, refino, desgaste e barra de combate (capturas): `xvfb-run godot --rendering-driver vulkan -s tests/CraftShot.cs`

## Ainda não
Grupo, clã, amigos e troca entre jogadores (precisam de outros jogadores: ficam para quando houver servidor), PvP, árvore de skills de 2008, rede (o servidor vai usar o mesmo núcleo).

Modelos, texturas e a arte da interface são da Triglow: servem para o protótipo e precisam ser trocados antes de publicar.
