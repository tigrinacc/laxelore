# Comandos de GM

Digite no chat do jogo (Enter abre o chat). Todo comando começa com `/`. As respostas aparecem no chat em amarelo.
Nomes podem ser parciais e sem acento (`/ir catacumbas`, `/item espada do aprendiz`, `/monstro bring 3`).
Código: `core/src/World/GmCommands.cs`. Não há senha nem conta de GM: é um protótipo de um jogador só.

**Modo GM:** os comandos só funcionam depois de digitar `/gm` (de novo `/gm` desliga e desfaz deus, invisível,
velocidade e voo). No modo GM:
- **CTRL segurado:** corre 4× mais rápido;
- **tecla `'`** (no teclado ABNT2, a tecla à esquerda do 1): liga/desliga o voo, a 6 m do chão, passando por
  cima de muros, água e pedras. Ao pousar onde não há chão, desce no lugar livre mais perto.

| Comando | O que faz |
|---|---|
| `/gm` | liga/desliga o modo GM (e lista os comandos) |
| `/ajuda` | lista os comandos |
| `/taxaexp [x]` | multiplica a EXP dos monstros (1 = normal, até 1000; fica salvo no personagem). Sem número mostra a taxa |
| `/voar` | liga/desliga o voo (o mesmo que a tecla `'`) |
| `/mapas` | todos os mapas com o id; `[GM]` = sem entrada no jogo |
| `/ir <mapa> [x y]` | vai para o mapa (id ou parte do nome), opcionalmente numa célula |
| `/tp <x> <y>` | vai para a célula do mapa atual (procura chão andável perto) |
| `/pos` | mapa e célula onde você está |
| `/npcs [texto]` | NPCs do mapa atual, com a célula |
| `/npc <nome>` | vai até o NPC |
| `/nivel <n>` | muda o nível (1–100); ganha os pontos dos níveis novos |
| `/exp <n>` | ganha experiência |
| `/ouro <n>` | ganha ouro |
| `/pontos <n>` | ganha pontos de atributo |
| `/itens <texto>` | procura itens pelo nome (mostra id, nível e tipo) |
| `/item <id ou nome> [qtd] [raro\|epico\|lendario]` | ganha o item (até 60), com raridade se for equipamento |
| `/item <categoria> [nível]` | ganha todos os itens da categoria: `armas`, `armaduras`, `luvas`, `botas`, `elmos`, `escudos`, `aneis`, `amuletos`, `cintos` (com nível: só os desse nível). Ex.: `/item armaduras 60` |
| `/raridade <comum\|raro\|epico\|lendario> [peça]` | muda a raridade do equipamento (padrão arma; peça: `arma`, `armadura`, `luvas`, `botas`, `elmo`, `escudo`, `anel`, `amuleto`, `cinto` ou `tudo`). Lendário de arma sorteia o efeito |
| `/randomizar [peça]` | sorteia de novo os status da peça (qualidade 0–99%: bônus da raridade de 0,75× a 1,25×) e o efeito lendário |
| `/skill <id ou nome> [nível]` | aprende a skill (padrão: nível máximo) |
| `/skills` | todas as skills da sua classe no máximo |
| `/classe [id ou nome]` | muda de classe (sem argumento: lista as 40 classes) |
| `/evoluir` | próximo estágio da classe (sobe o nível se precisar) |
| `/full` | último estágio, nível 100, tudo no máximo, melhor equipamento |
| `/cura` | HP e MP cheios (e revive) |
| `/deus` | liga/desliga: não leva dano, skills sem MP e sem recarga |
| `/invisivel` | liga/desliga: os monstros não veem você |
| `/velocidade <x>` | multiplica a velocidade de movimento (0,2 a 10) |
| `/monstros [texto]` | procura monstros (id e nível) |
| `/monstro <id ou nome> [qtd] [passivo] [parado] [forte\|x5]` | cria monstros perto de você (até 30; não renascem). `passivo` não ataca nem revida, `parado` não sai do lugar, `forte` = 3× vida e dano (`x5`, `x10`… escolhe o multiplicador, até 50) |
| `/matar [raio]` | derrota o alvo, ou todos os monstros no raio (padrão 10 m) |
| `/limpar` | esvazia o inventário |
| `/barra [0-5]` | acende lâmpadas da barra de combate (padrão 5) |
| `/tecnicas` | aprende as técnicas do Artesão (decompor até o nível 100, juntar e desfazer pó) |
| `/materiais [qtd]` | ganha materiais de criação, pedras e acessórios de refino (padrão 20 de cada) |
| `/consertar` | conserta todo o equipamento de graça |
| `/refinar [nível] [peça]` | refina o equipamento, sem custo nem falha (0–11; padrão +11 na arma; peça: `arma`, `armadura`, `luvas`, `botas`, `elmo`, `escudo` ou `tudo`) |

## Mapas

| Id | Mapa | Como entra |
|---|---|---|
| 40001 | Ilha dos Espíritos | início |
| 40002 | Floresta Canção do Vento | navio |
| 40003 | Floresta Canção do Crepúsculo | navio |
| 40006 | Mioden | navio |
| 50001 | Ilha dos Espíritos Malignos | navio (rota PROJETO) |
| 50002 | Floresta Canção da Tempestade | navio (rota PROJETO) |
| 40004 | Catacumbas — 1º subsolo | só `/ir` · mortos-vivos 21–27, chefe Líder Corrupto |
| 40005 | Catacumbas — 2º subsolo | só `/ir` · esqueletos 24–25 e Mimesis 33–35 |
| 40009 | Passagem dos Espíritos | só `/ir` · espíritos e plantas 20–25 |
| 40010 | Caverna Secreta dos Espíritos | só `/ir` · plantas, slimes e gremlins 25–32 |
| 40011 | Passagem Canção do Vento | só `/ir` · goblins-urso e espíritos do vento 11–21 |
| 50003 | Passagem dos Espíritos Malignos | só `/ir` · lobos, slimes e gorilas sombrios 14–19 |
| 50004 | Caverna Secreta dos Espíritos Malignos | só `/ir` · fantasmas e Marids sombrios 19–23, chefe Chefe de Guerra Marid Sombrio |

Os mapas só de GM são montados por `tools/build_gm_maps.py` (toolkit) e ficam em `data/world.json["gm_maps"]`;
`entry` é a célula onde o `/ir` deixa você (nas Catacumbas, a sala de entrada no fim do corredor da esquerda).
As Savanas (40007/40008) não existem no cliente de 2008.

**Monstros (PROJETO):** o cliente não tem a lista de monstros desses mapas (o `.MON` é vazio). `tools/build_gm_spawns.py`
escolhe pelo tema do nome coreano (지하묘지 = catacumbas, 정령 = espíritos, 악령 = espíritos malignos) e pelo nível dos
mapas vizinhos, e espalha as áreas pelo chão livre da grade, longe da entrada.

**As 4 passagens/cavernas dos espíritos são o mesmo mapa:** as pastas 10009, 10010, 20003 e 20004 do cliente têm
os mesmos arquivos (byte a byte), uma caverna provisória (`cave_w`). Só os monstros mudam aqui.

**Chão e colisão:** o `.PCC` dessas masmorras é incompleto. O `tests/GroundBake.cs` acerta as alturas pela malha,
tira o andável sem piso embaixo (o vazio onde o `/ir` caía), espalha o andável por todo piso contínuo (as salas
laterais das Catacumbas ficavam de fora) e apaga as ilhas pequenas soltas. Partes cinza no fundo das Catacumbas são
o céu (cor de fundo do mapa), não chão.
