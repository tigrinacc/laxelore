# Fórmulas de combate — LaxeLore (Protótipo 1.2)

Tudo fica em `core/src/Rules/Formulas.cs` (classe `Formulas.F`). É só mudar um número ali para rebalancear o jogo inteiro.

## O que é ORIGINAL (veio dos arquivos do jogo)
| Dado | Fonte |
|---|---|
| Atributos iniciais das 40 classes (Str, Health, Agi, Int, Spirit) e 5 pontos por nível | PristonParam `dCHARACTER_STATE` |
| Atributos, classe e equipamento (arma/escudo/armadura) dos monstros | PristonParam `MONSTER_S` (+36 classe, +50 atributos, +60 equipamento) |
| Dano mín/máx, velocidade, alcance, defesa, bloqueio, HP/MP das poções, nível/força exigidos, peso, preço | PristonParam `ITEM_S` |
| Curva de EXP do jogador; EXP e ouro por nível de monstro | `USEREXPERIENCE`, `MOBEXPERIENCE` |
| Dispersão do dano mágico: `int(base*0.2+1)` → base ± dispersão | código do cliente (SC_bStatModifiedInfo) |
| Velocidade exibida = speed/100 (1000 → 10.0) | tooltip do cliente |
| Animações por arma (normal, crítico), osso onde cada arma fica | ClientRes `PCAni`, `PCAttackAni`, `PCStateAni`, `Item` |

## O que é PROJETO (o servidor original nunca foi achado)
As contas de dano/HP eram feitas no servidor. As fórmulas abaixo seguem o estilo Priston Tale e usam **só** os dados originais como entrada. Jogador e monstro usam a mesma conta (o próprio MONSTER_S “veste” itens, então o original também fazia assim).

- HP jogador = 20 + Health×3 + Str×1 + (nível−1)×6 · HP monstro = 10 + Health×2 + nível×6
- MP = 10 + Int×2 + Spirit×2 + (nível−1)×2
- Dano = dano da arma + atributo principal/4 + nível/3 (Str; Agi para arco/besta/dardo; Int para cajado, com a dispersão mágica original). Sem arma: 1–2 + bônus
- Defesa = soma da defesa das armaduras + Agi×0,2 + nível · dano recebido = dano × 100/(100 + defesa×3)
- Acerto = AR/(AR + DR×0,5), limitado a 30–97 % · AR = Agi×2 + nível×3 · DR = Agi + nível×2 + defesa
- Crítico = 5 % + Agi×0,1 % → dano ×1,5 e usa a animação de crítico original da arma
- Bloqueio = valor de bloqueio do escudo × 1 % + Agi×0,05 %
- Drops: 35 % de chance; 30 % disso é equipamento (o que o monstro veste, ou item de nível próximo), o resto poção de HP/MP no grau do nível

## Skills (2.0)
Dados do `Skill_S` (por nível): preço (+39), MP (+43), recarga em s (+49), duração em s (+51), valor (+61), valor 2 (+77).
Quadros de golpe e animação: `SkillEffect.pda` SkillInfo (+68 quadros, +72 até 4 quadros de golpe, efeitos +132/+140).
- golpe: dano normal × (1 + valor/100) em cada quadro de golpe; se tem duração, atordoa.
- área: o mesmo em todos os monstros a 3,5 m.
- magia: valor + Int/2 com a dispersão mágica original, defesa conta metade.
- cura: valor + Espírito/2. Fortalecimento: +valor % de dano (ou de defesa, para escudos/barreiras) pela duração.
- masteries (passivas): +valor/2 % de dano com o tipo de arma.
- nível mínimo para aprender (projeto): camada 1 = 1, camada 2 = 10, +2 por nível da skill.

## Equipamento (2.7)
As colunas do `ITEM_S` têm nome dentro do PTGameD.exe (ITEM_NAME, QUANTITY, DistanceType, EquipLimitType,
EquipLimitValue, ContinuanceTime, CoolTimeType, Weight, Price, MaxDurability, AttackSpeed, AttackRange,
AttackStr, MinAttack, MaxAttack, MagicAttackStr, DefenceStr, BlockRate, CarriWeight, Earth, Water, Fire, Wind,
HPRecover, MPRecover, MaxAdd...). Offsets em `tools/build_items.py`. O que cada um faz no jogo:

| Campo | Efeito (PROJETO onde indicado) |
|---|---|
| Weight (+55) | peso; o limite é 60 + For×2 + Vit + nível×2 + carga dos cintos (PROJETO) |
| AttackStr (+70) | soma na taxa de acerto |
| MagicAttackStr (+76) | soma no dano das magias (cajados, amuletos) |
| DefenceStr (+78) | defesa |
| BlockRate (+80) | bloqueio (escudo) |
| CarriWeight (+82) | limite de peso (cintos). Antes era lido como "HP" |
| Earth/Water/Fire/Wind (+84) | resistências (anéis), mostradas na janela |
| BonusType/MaxBonusValue (+138/+140) | 1 acerto, 2 velocidade de movimento %, 4 crítico % |
| +142 / +144 | absorção (armaduras / escudos): tira dano fixo de cada golpe |
| +160 | evasão % (amuletos), no máximo 50% |
| +170 / +172 | HP e MP adicionais (armaduras e robes) |
| +132 / +134 | eram lidos como "nível e força exigidos"; são faixas de bônus aleatório (MaxAdd...). Não bloqueiam mais |
| EquipLimitType/Value (+46/+48) | exigência do original (tipo 1..5 + valor). Ainda não aplicada: os itens iniciais pedem mais do que o personagem inicial tem, então o servidor original devia somar algo que não sabemos |

## Regras do Priston Tale (3.6)
O LaxeLore foi feito sobre o motor do Priston Tale ("modified Priston Tale engine"), da mesma Triglow. O código-fonte do
Priston Tale (cliente e servidor) está publicado no GitHub (`sungam3d/priston-tale-web`, pasta `[project]/src`). Dele vieram
as regras que não dependem da escala de números (o LaxeLore de 2008 usa outra escala de dano, defesa e HP, então as
fórmulas de atributo do Priston Tale não servem direto). Nada do código foi copiado: só as regras e as tabelas.

| Regra | Fonte no Priston Tale | Onde está aqui |
|---|---|---|
| Tabela de acerto ((acerto − defesa) × 1,4 para o jogador, × 2 para o monstro; 30–95%) | `sinbaram/sinTable.h`, `sinGetAccuracy`, `sinGetMonsterAccuracy` | `Formulas.HitChance` |
| Diferença de nível no acerto (−0,28%/nível do jogador, −0,5%/nível do monstro) | idem | `Formulas.HitChance` |
| Crítico + (meu nível − nível do alvo) × 0,25%, no máximo 70%; dano ×1,5 | `sinGetCritical` | `Formulas.CritChance` |
| Bloqueio + (meu nível − nível do atacante) × 0,25% | `sinGetBlockRating` | `Formulas.BlockChance` |
| Refino: falha 0% até o +4, depois 5/10/15/20/30/35%; na falha perde 1 ou 2 níveis e, do +8 em diante, pode se desfazer | `sinTrade.cpp` (`AgingOkPercent`, `AgingItemFaildNum`) | `Rules/Intensify` |
| Venda = 1/5 do valor puro; valor puro = preço × d/D + resto × 0,25; conserto = (preço − valor puro) / 8 | `sinInvenTory.cpp` (`GetInvenItemPrice`) | `Character.SellPrice`, `Simulation.RepairCost` |
| EXP de grupo (2: 65% cada, 3: 50%, 4: 45%, 5: 40%, 6: 37%) e perda por diferença de nível (≤10: 100%, ≤20: 85%, ≤30: 70%, mais: 55%) | `SrcServer/PartySever.cpp`, `srGetTotalExp` | grupo (servidor) |
