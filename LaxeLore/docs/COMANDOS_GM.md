# Comandos de GM

Digite no chat do jogo (Enter abre o chat). Todo comando começa com `/`. As respostas aparecem no chat em amarelo.
Nomes podem ser parciais e sem acento (`/ir catacumbas`, `/item espada do aprendiz`, `/monstro bring 3`).
Código: `core/src/World/GmCommands.cs`. Não há senha nem conta de GM: é um protótipo de um jogador só.

| Comando | O que faz |
|---|---|
| `/ajuda` (ou `/gm`) | lista os comandos |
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
| `/item <id ou nome> [qtd]` | ganha o item (até 60) |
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
| `/monstro <id ou nome> [qtd]` | cria monstros perto de você (até 30; não renascem) |
| `/matar [raio]` | derrota o alvo, ou todos os monstros no raio (padrão 10 m) |
| `/limpar` | esvazia o inventário |

## Mapas

| Id | Mapa | Como entra |
|---|---|---|
| 40001 | Ilha dos Espíritos | início |
| 40002 | Floresta Canção do Vento | navio |
| 40003 | Floresta Canção do Crepúsculo | navio |
| 40006 | Mioden | navio |
| 50001 | Ilha dos Espíritos Malignos | navio (rota PROJETO) |
| 50002 | Floresta Canção da Tempestade | navio (rota PROJETO) |
| 40004 | Catacumbas — 1º subsolo | só `/ir` (o cliente não tem monstros nem entrada) |
| 40005 | Catacumbas — 2º subsolo | só `/ir` |
| 40009 | Passagem dos Espíritos | só `/ir` (só terreno) |
| 40010 | Caverna Secreta dos Espíritos | só `/ir` (só terreno) |
| 40011 | Passagem Canção do Vento | só `/ir` (só terreno) |
| 50003 | Passagem dos Espíritos Malignos | só `/ir` (só terreno) |
| 50004 | Caverna Secreta dos Espíritos Malignos | só `/ir` (só terreno) |

Os mapas só de GM são montados por `tools/build_gm_maps.py` (toolkit) e ficam em `data/world.json["gm_maps"]`.
As Savanas (40007/40008) não existem no cliente de 2008. Nas Catacumbas, partes do chão aparecem cinza
(textura do terreno que não veio na conversão) e as passagens/cavernas são só o terreno, sem objetos nem monstros
(use `/monstro` para testar combate nelas).
