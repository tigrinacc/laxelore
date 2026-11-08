# Jogo online (3.9, PROJETO)

O servidor original do LaxeLore nunca foi publicado. Este é um servidor novo, feito em .NET com o mesmo núcleo (`core/`) do cliente.

## Como jogar online

1. Rode o servidor (precisa do .NET SDK 8). Na pasta `LaxeLore/server`:
   ```
   dotnet run -- .. 7171
   ```
   O primeiro argumento é a pasta do projeto (onde estão `data/` e `assets/maps/`). O segundo é a porta (o padrão é 7171).
2. No jogo, na tela de servidor, escolha **LaxeLore online** e escreva o endereço: `127.0.0.1` se o servidor roda no mesmo computador, ou o IP de quem roda o servidor (`192.168.0.10:7171`). Na rede de casa, abra a porta 7171 no firewall.
3. Escolha o personagem e entre. Cada jogador usa os personagens salvos no próprio computador.

## O que tem

| Recurso | Como usar |
|---|---|
| Outros jogadores | Aparecem no mapa com o nome (e o clã) em cima. Clique em um jogador para abrir o menu dele. |
| Monstros e itens compartilhados | O servidor é dono dos monstros e dos itens no chão. Todos veem os mesmos monstros, e quem pega um item primeiro fica com ele. |
| Grupo (até 6) | Menu do jogador → Convidar para o grupo, ou comunidade (P) → aba Grupo. As barras de vida dos colegas ficam à esquerda (janela original `INTER_PARTY_QUICK_WINDOW`). A EXP é dividida pela tabela original do Priston Tale (`PartyExpTable`): com 2 jogadores, cada um ganha 65%; com 3, 50%; com 4, 45%; com 5, 40%; com 6, 37%. Só ganha quem está a até 45 m de quem matou. |
| Troca | Menu do jogador → Trocar itens (é preciso estar a até 10 m). Na janela original de troca, arraste itens do inventário, escreva o ouro e clique em **Pronto**. A troca só acontece quando os dois clicam em Pronto. Se alguém muda a oferta, os dois precisam confirmar de novo. |
| Clã | Comunidade (P) → aba Clã: escreva o nome e clique em **Criar clã**. Só o líder convida. O nome do clã aparece em cima dos membros. |
| Amigos | Comunidade (P) → aba Amigo, ou menu do jogador → Adicionar amigo. A lista mostra quem está online e em que mapa. |
| Duelo | Menu do jogador → Desafiar para duelo abre a janela de 2008: tempo (3 min ou sem limite), modo (normal, aposta de ouro ou treino, que não conta) e vitória (1 rodada ou melhor de 3). Quem é desafiado vê as regras e aceita em 15 s. 4 s de contagem; campo de 30 m (sair perde a rodada); botão Desistir. Ninguém morre: quem chega a 0 de vida perde a rodada e todos voltam com a vida cheia na seguinte. Vitórias e derrotas ficam no personagem; cada vitória valendo dá 1 ponto PK (barra embaixo) e 10 pontos viram um Orbe da Vida (1 a 3 itens). |
| Skills de grupo | Battle Cry, Encouragement, Battle Song, Mountain Aria, Bless Power, Bless Guard e Grand Heal valem também para os colegas de grupo a até 25 m. Os estados que as skills põem nos monstros (atordoar, congelar, cegar, lentidão, sangramento, veneno, queimadura, Rugido, Desarmar) vão para o servidor e valem para todos. |
| Resurrection | A sacerdotisa levanta o jogador caído mais perto (até 10 m), no lugar e com 30% da vida. |
| Chat | Normal: quem está no mesmo mapa. `@texto`: grupo. `$texto`: clã. `!texto`: todos os mapas. `/c nome texto`: cochicho. As abas Grupo e Clã do chat mostram e mandam no canal delas. |
| Pedidos | Convites de grupo, clã, troca e duelo aparecem na janela de 2008 (`INTER_HANDSHAKE_RESPONSE_WINDOW`). Se ninguém responde em 15 s, o pedido é recusado. |

## Como funciona

- O **servidor** (`server/Server.cs`) roda uma `Simulation` por mapa, no papel `SimRole.Server`. Ela tem os monstros e os itens no chão, e um representante de cada jogador.
  - Só roda os mapas que têm alguém.
  - Manda a cada cliente os monstros e itens a até 80 m dele, 10 vezes por segundo, e só o que mudou.
- O **cliente** roda a própria `Simulation` no papel `SimRole.Client`. Lá ficam o personagem, o inventário, as skills, as quests, as lojas e o refino.
  - Os monstros vêm do servidor (ids a partir de 1.000.000) e o cliente não roda a IA deles.
  - O golpe do jogador é sorteado no cliente e vai para o servidor (`hit`). O servidor tira a vida do monstro e manda `kill` com a EXP para quem matou e para o grupo.
  - O golpe do monstro é sorteado no servidor e chega como `hurt`.
- **Protocolo**: TCP, uma mensagem JSON por linha, com o campo `t` dizendo o tipo. Veja `core/src/Net/NetLink.cs` e `OnlineClient.cs`.
- O servidor guarda só clãs e amigos, em `server/server_data/*.json`. Os personagens continuam salvos nos clientes.

## Limites (PROJETO)

- O cliente é confiável: o servidor aceita o dano, a posição e os itens que o cliente diz ter. Serve para jogar entre amigos, não para um servidor público.
- Quem cai espera 15 s para voltar (no jogo sozinho são 5 s), para dar tempo de um sacerdote ressuscitar.
- Os NPCs e os pontos de coleta continuam locais: cada um tem os seus.

## Testes

- `server/tests` (`dotnet run -- ../..`): servidor e dois clientes no mesmo processo. Testa:
  - entrada e posição;
  - combate e EXP;
  - EXP do grupo;
  - chat;
  - troca de item e ouro;
  - clã, amigos e cochicho;
  - duelo;
  - fortalecimento de grupo e Resurrection;
  - saída.
- `tests/OnlineShot.cs` (Godot, com o servidor rodando na porta de `LAXELORE_PORT`): o cliente com tela e um segundo cliente sem tela. Testa:
  - pedido de grupo;
  - clã;
  - comunidade;
  - troca pela janela.
