# LaxeLore — documentação completa do projeto

Remake do **LaxeLore** (MMORPG coreano derivado do *Priston Tale*) em **Godot 4.4 .NET**, com núcleo em C# separado da interface, servidor online próprio e um kit de ferramentas que converte o cliente original. Este documento junta tudo o que existe no projeto: classes, progressão do nível 1 ao 100, mundo, monstros, itens, sistemas, online, comandos de GM, visual e ferramentas — sempre separando o que é do jogo original do que nós criamos.

## Legenda de origem

| Marca | Significado |
|---|---|
| 🟦 ORIGINAL | veio do LaxeLore original: cliente coreano de dez/2008 (v1.0.337, "LaxeLore-Big") ou o instalador de 2007. Modelos, texturas, tabelas, textos, sons, mapas, interface |
| 🟧 NOSSO | criado no projeto (marcado PROJETO no código): regras que o cliente não tinha (o servidor original não existe), conteúdo acima do nível 40, sistemas novos, visual novo |
| 🟪 MISTO | arte ou dados do original com regras nossas (ex.: variantes de item que o cliente trazia sem nome, nível nem preço; monstros com atributos estimados) |

O cliente original **não tem servidor**: drops, fórmulas de dano, regras de missão, IA dos monstros e tudo o que o servidor decidia foram recriados (docs/FORMULAS.md). O jogo de 2008 terminava no nível 40; do 40 ao 100 é conteúdo nosso.

## Resumo: original × nosso

| Área | Original | Nosso | Números |
|---|---|---|---|
| Classes | 8 classes, 5 estágios (nomes de 2007/2008), evolução nos níveis 20/40/60/80 (tabela Promotion) | cores e peças de armadura por classe, Blade Runner com duas garras | 8 classes × 5 estágios = 40 |
| Skills | 86 de 2008 (SkillBase) + as de 2007 dos estágios 3–5 | barra de combate (2008, regras nossas), Basic Combination e Pet Control funcionando | 268 skills de classe |
| Mundo | 6 mapas de 2008 (terreno, objetos, céu, luz, minimapa, música), 172 NPCs, 4 portos | 8 zonas de nível alto (40–100) em terrenos sem uso do cliente, rotas de navio novas, luzes à noite, grama viva, clima | 15 mapas/zonas |
| Monstros | 146 tipos com modelo e animação; 38 com atributos do cliente | 80 elites (40–100); 108 com atributos estimados pelo nível | 226 definições |
| Itens | 1689 itens do cliente (nomes traduzidos) | 785 itens novos (linhas do 40 ao 100, elixires, pergaminhos, cristais, gemas, armas inéditas) | 2702 itens; 228 variantes de arte original com status nossos |
| Missões | 178 missões de 2008 (Quest, QuestContent, NPCDialog), textos traduzidos | 9 missões de coleta (Rachel) + exame de evolução ligado às classes sem exame | 187 missões |
| Interface | janelas do GameUI.UID de 2008 (todas as que o jogo usa) | dicas, tooltips, raridades, combinação, ajustes de layout |  |
| Servidor/online | — | servidor .NET inteiro: mapas compartilhados, grupo, troca, clã, amigos, chat, duelo, PK |  |
| Regras | tabelas (EXP, refino, criação, conjuntos) | fórmulas de combate, drops, desgaste, chances de refino, curva de EXP, balanceamento | data/balance.json |

## Classes

🟦 ORIGINAL As 8 classes e os 5 estágios. Evolução: 1ª no nível 20 (exame do mestre da classe em Mioden), depois 40, 60 e 80. 🟧 NOSSO Fighter, Blade Runner, Ranger, Magician e Priest usam as skills de 2008 nos estágios 1–2 e as de 2007 do 3º ao 5º; Mechanician, Knight e Atalanta ficam com as de 2007 + as passivas de 2008 (o cliente de 2008 não tem skills novas para elas).

| Classe | Estágios (1º → 5º) | Tribo | FOR/VIT/AGI/ESP/SAÚ inicial | Skills |
|---|---|---|---|---|
| Fighter | Fighter → Mercenary → Berserker → Warrior → Warlord | Tempskron | 13/11/11/10/10 | 26 de 2008 + 11 de 2007 |
| Mechanician | Mechanician → Defender → Engineer → Meister → Guardian | Tempskron | 11/13/11/10/10 | 15 de 2008 + 18 de 2007 |
| Blade Runner | Blade Runner → Slasher → Phantom → Shadow Blade → Joker | Tempskron | 12/11/12/10/10 | 23 de 2008 + 11 de 2007 |
| Ranger | Ranger → Bard → Conjurer → Sniper → Troubadour | Tempskron | 11/11/13/10/10 | 23 de 2008 + 11 de 2007 |
| Knight | Knight → Templar → Paladin → Royal Guard → Champion | Morion | 12/12/11/10/10 | 15 de 2008 + 18 de 2007 |
| Atalanta | Atalanta → Amazon → Shifter → Dryad → Valkyrie | Morion | 12/11/12/10/10 | 13 de 2008 + 18 de 2007 |
| Magician | Magician → Mage → Enchanter → Sage → Arcane Walker | Morion | 10/10/12/12/11 | 22 de 2008 + 11 de 2007 |
| Priest | Priest → High Priest → Bishop → Cardinal → Disciple | Morion | 10/12/10/11/12 | 22 de 2008 + 11 de 2007 |

![As 8 classes no começo e no último estágio](img/doc/classes.jpg)

### Fighter

| Skill | Estágio | Tipo | Origem | Nível exigido | Nível máx. |
|---|---|---|---|---|---|
| Physical Training | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Defense Training | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Body Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| Mind Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| HP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| MP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Gravity Reduce | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Air Walk | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Sword Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Axe Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Blunt Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Shield Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Smash | 1 | melee | 🟦 ORIGINAL (2008) | 1 | 10 |
| Double Crash | 1 | melee | 🟦 ORIGINAL (2008) | 2 | 10 |
| Stun Mace | 1 | melee | 🟦 ORIGINAL (2008) | 3 | 10 |
| Bloody Shock | 1 | melee | 🟦 ORIGINAL (2008) | 4 | 10 |
| Solid Armor | 1 | buff | 🟦 ORIGINAL (2008) | 5 | 10 |
| Weapon Training | 2 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Dual Regeneration | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Two-hand Sword Expert | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Dual Sword Expert | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Body Check | 2 | melee | 🟦 ORIGINAL (2008) | 20 | 10 |
| Triple Slash | 2 | melee | 🟦 ORIGINAL (2008) | 21 | 10 |
| Battle Cry | 2 | buff | 🟦 ORIGINAL (2008) | 22 | 10 |
| Encouragement | 2 | buff | 🟦 ORIGINAL (2008) | 22 | 10 |
| Rage Burn | 2 | buff | 🟦 ORIGINAL (2008) | 25 | 10 |
| Berserk | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Raving | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Blood Rage | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Scare | 3 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Sand Splash | 4 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Shock | 4 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Crash Armor | 4 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Crash Weapon | 4 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Giant Swing | 5 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Dread Power | 5 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Massacre | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |

### Mechanician

| Skill | Estágio | Tipo | Origem | Nível exigido | Nível máx. |
|---|---|---|---|---|---|
| Break | 1 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Guard Form | 1 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Grenade | 1 | throw_area | 🟦 ORIGINAL (2007) | 0 | 10 |
| Physical Training | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Defense Training | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Body Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| Mind Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| HP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| MP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Gravity Reduce | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Air Walk | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Sword Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Axe Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Blunt Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Shield Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Flash | 2 | throw_area | 🟦 ORIGINAL (2007) | 0 | 10 |
| Shield Punch | 2 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Physical Armor | 2 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Jet | 2 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Weapon Training | 2 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Dual Regeneration | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Two-hand Sword Expert | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Gas | 3 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Napalm | 3 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Nitrogen | 3 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Tear | 3 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Spiral | 4 | melee_area | 🟦 ORIGINAL (2007) | 0 | 10 |
| Homing Missile | 4 | other | 🟦 ORIGINAL (2007) | 0 | 10 |
| Iron Body | 4 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Mechanic Dummy | 5 | other | 🟦 ORIGINAL (2007) | 0 | 10 |
| Laser | 5 | melee_area | 🟦 ORIGINAL (2007) | 0 | 10 |
| Iron Wall | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Shared Pain | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |

### Blade Runner

| Skill | Estágio | Tipo | Origem | Nível exigido | Nível máx. |
|---|---|---|---|---|---|
| Physical Training | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Battle Training | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Body Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| Mind Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| HP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| MP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Gravity Reduce | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Air Walk | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Scythe Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Claw Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Critical Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Dark Strike | 1 | melee | 🟦 ORIGINAL (2008) | 1 | 10 |
| Backstep | 1 | melee | 🟦 ORIGINAL (2008) | 2 | 10 |
| Dust Blind | 1 | debuff | 🟦 ORIGINAL (2008) | 3 | 10 |
| Avoidance Expert | 1 | buff | 🟦 ORIGINAL (2008) | 4 | 10 |
| Shadow Hide | 1 | buff | 🟦 ORIGINAL (2008) | 5 | 10 |
| Weapon Training | 2 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Dual Regeneration | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Poison Blade | 2 | melee | 🟦 ORIGINAL (2008) | 20 | 10 |
| Bloody Blade | 2 | melee | 🟦 ORIGINAL (2008) | 21 | 10 |
| Tornado | 2 | melee | 🟦 ORIGINAL (2008) | 22 | 10 |
| Sand Storm | 2 | debuff | 🟦 ORIGINAL (2008) | 22 | 10 |
| Quick Move | 2 | buff | 🟦 ORIGINAL (2008) | 25 | 10 |
| Stealth | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Sprint | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Evasion | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Curse | 3 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Clover King | 4 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Spade Ace | 4 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Heart Queen | 4 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Diamond Jack | 4 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Full House | 5 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Bakara | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Joker | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |

### Ranger

| Skill | Estágio | Tipo | Origem | Nível exigido | Nível máx. |
|---|---|---|---|---|---|
| Physical Training | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Battle Training | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Body Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| Mind Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| HP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| MP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Gravity Reduce | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Air Walk | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Axe Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Bow Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Hawk Eye | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Aimed Shot | 1 | ranged | 🟦 ORIGINAL (2008) | 1 | 10 |
| Pierce Shot | 1 | ranged | 🟦 ORIGINAL (2008) | 2 | 10 |
| Fatal Shot | 1 | ranged | 🟦 ORIGINAL (2008) | 3 | 10 |
| Oblivion | 1 | debuff | 🟦 ORIGINAL (2008) | 4 | 10 |
| Defect Aiming | 1 | buff | 🟦 ORIGINAL (2008) | 5 | 10 |
| Weapon Training | 2 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Dual Regeneration | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Flame Shot | 2 | ranged | 🟦 ORIGINAL (2008) | 20 | 10 |
| Arrow Shower | 2 | ranged | 🟦 ORIGINAL (2008) | 21 | 10 |
| Wind Arrow | 2 | buff | 🟦 ORIGINAL (2008) | 22 | 10 |
| Battle Song | 2 | buff | 🟦 ORIGINAL (2008) | 22 | 10 |
| Mountain Aria | 2 | buff | 🟦 ORIGINAL (2008) | 25 | 10 |
| Clocking | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Gatling Shot | 3 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Piercing Shot | 3 | melee_area | 🟦 ORIGINAL (2007) | 0 | 10 |
| Quick Load | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Sky Hawk | 4 | other | 🟦 ORIGINAL (2007) | 0 | 10 |
| Howling Wolf | 4 | other | 🟦 ORIGINAL (2007) | 0 | 10 |
| Roaring Reo | 4 | other | 🟦 ORIGINAL (2007) | 0 | 10 |
| Pure Pegasus | 4 | other | 🟦 ORIGINAL (2007) | 0 | 10 |
| Arrow Shower | 5 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| War Symphony | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Calling Friends | 5 | other | 🟦 ORIGINAL (2007) | 0 | 10 |

### Knight

| Skill | Estágio | Tipo | Origem | Nível exigido | Nível máx. |
|---|---|---|---|---|---|
| Holly Shield | 1 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Aura Bird | 1 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Shine | 1 | melee_area | 🟦 ORIGINAL (2007) | 0 | 10 |
| Physical Training | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Defense Training | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Body Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| Mind Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| HP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| MP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Gravity Reduce | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Air Walk | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Sword Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Axe Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Blunt Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Shield Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Lesser Heal | 2 | target | 🟦 ORIGINAL (2007) | 0 | 10 |
| Sacrifice | 2 | target | 🟦 ORIGINAL (2007) | 0 | 10 |
| Holly Suspension | 2 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Lesser Striking | 2 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Weapon Training | 2 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Dual Regeneration | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Two-hand Sword Expert | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Healing Aura | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Meditation | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Holly Aura | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Thorns Aura | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Shining Cross | 4 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Sacred Weapon | 4 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Blade Barrier | 4 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Purification | 4 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Aura Blade | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Holly Armor | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Sacred Avatar | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |

### Atalanta

| Skill | Estágio | Tipo | Origem | Nível exigido | Nível máx. |
|---|---|---|---|---|---|
| Javelin Mastery | 1 | passive | 🟦 ORIGINAL (2007) | 0 | 10 |
| Blast Shot | 1 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Spike Body | 1 | target | 🟦 ORIGINAL (2007) | 0 | 10 |
| Physical Training | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Defense Training | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Body Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| Mind Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| HP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| MP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Gravity Reduce | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Air Walk | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Claw Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Javelin Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Shield Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Flying Shield | 2 | melee_area | 🟦 ORIGINAL (2007) | 0 | 10 |
| Spiral Shot | 2 | melee_area | 🟦 ORIGINAL (2007) | 0 | 10 |
| Chain Shot | 2 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Entangle | 2 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Weapon Training | 2 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Dual Regeneration | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Hawk Form | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Wolf Form | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Leo Form | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Pegasus Form | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Sleeping Pollen | 4 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Charming Fog | 4 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Poison Swamp | 4 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Curse Of Earth | 4 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Summon Valkyrie | 5 | other | 🟦 ORIGINAL (2007) | 0 | 10 |
| Javelin Shower | 5 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Lighting Road | 5 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |

### Magician

| Skill | Estágio | Tipo | Origem | Nível exigido | Nível máx. |
|---|---|---|---|---|---|
| Magical Training | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Battle Training | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Body Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| Mind Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| HP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| MP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Gravity Reduce | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Air Walk | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Sword Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Staff Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Magic Bolt | 1 | magic | 🟦 ORIGINAL (2008) | 1 | 10 |
| Fire Ball | 1 | magic | 🟦 ORIGINAL (2008) | 2 | 10 |
| Ice Arrow | 1 | magic | 🟦 ORIGINAL (2008) | 3 | 10 |
| Frozen Armor | 1 | buff | 🟦 ORIGINAL (2008) | 4 | 10 |
| Magic Power Enhance | 1 | buff | 🟦 ORIGINAL (2008) | 5 | 10 |
| Spell Training | 2 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Dual Regeneration | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Magic Arrow | 2 | magic | 🟦 ORIGINAL (2008) | 20 | 10 |
| Lightning Shock | 2 | magic | 🟦 ORIGINAL (2008) | 21 | 10 |
| Nightmare | 2 | magic | 🟦 ORIGINAL (2008) | 22 | 10 |
| Flame Shield | 2 | buff | 🟦 ORIGINAL (2008) | 22 | 10 |
| Bloody Mana | 2 | buff | 🟦 ORIGINAL (2008) | 25 | 10 |
| Vampiric Touch | 3 | melee | 🟦 ORIGINAL (2007) | 0 | 10 |
| Blaze Weapon | 3 | target | 🟦 ORIGINAL (2007) | 0 | 10 |
| Frost Weapon | 3 | target | 🟦 ORIGINAL (2007) | 0 | 10 |
| Lightnning Weapon | 3 | target | 🟦 ORIGINAL (2007) | 0 | 10 |
| Mana Shield | 4 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Meteor Swarm | 4 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Blizzard | 4 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Lightning Nova | 4 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Hellfire | 5 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Hurricane | 5 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Chaos Blade | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |

### Priest

| Skill | Estágio | Tipo | Origem | Nível exigido | Nível máx. |
|---|---|---|---|---|---|
| Magical Training | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Battle Training | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Body Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| Mind Training | 1 | passive | 🟦 ORIGINAL (2008) | 2 | 10 |
| HP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| MP Regeneration | 1 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Gravity Reduce | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Air Walk | 1 | passive | 🟦 ORIGINAL (2008) | 1 | 10 |
| Blunt Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Staff Mastery | 1 | passive | 🟦 ORIGINAL (2008) | 3 | 10 |
| Shining Force | 1 | magic | 🟦 ORIGINAL (2008) | 2 | 10 |
| Holy Bolt | 1 | magic | 🟦 ORIGINAL (2008) | 1 | 10 |
| Heal | 1 | heal | 🟦 ORIGINAL (2008) | 3 | 10 |
| Bless Power | 1 | buff | 🟦 ORIGINAL (2008) | 4 | 10 |
| Bless Guard | 1 | buff | 🟦 ORIGINAL (2008) | 5 | 10 |
| Spell Training | 2 | passive | 🟦 ORIGINAL (2008) | 5 | 10 |
| Dual Regeneration | 2 | passive | 🟦 ORIGINAL (2008) | 11 | 10 |
| Cure | 2 | heal | 🟦 ORIGINAL (2008) | 20 | 10 |
| Recovery | 2 | heal | 🟦 ORIGINAL (2008) | 21 | 10 |
| Resurrection | 2 | heal | 🟦 ORIGINAL (2008) | 22 | 10 |
| Grand Heal | 2 | heal | 🟦 ORIGINAL (2008) | 22 | 10 |
| Virtue Life | 2 | buff | 🟦 ORIGINAL (2008) | 25 | 10 |
| Turn Undead | 3 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Grand Recovery | 3 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Salvation | 3 | target | 🟦 ORIGINAL (2007) | 0 | 10 |
| Bless | 3 | target | 🟦 ORIGINAL (2007) | 0 | 10 |
| Striking | 4 | target | 🟦 ORIGINAL (2007) | 0 | 10 |
| Judgment | 4 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Holly Influence | 4 | magic | 🟦 ORIGINAL (2007) | 0 | 10 |
| Divine Shield | 4 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Sacred Land | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Saint's Bless | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |
| Jihad | 5 | self_buff | 🟦 ORIGINAL (2007) | 0 | 10 |

## Progressão do nível 1 ao 100

🟧 NOSSO Curva de EXP: a tabela USEREXPERIENCE de 2008 (🟦 ORIGINAL) com um multiplicador por nível (data/balance.json, ×3 no começo até ×130 no 100). Fazendo as missões, são cerca de 6.300 monstros do 1 ao 100. O comando de GM /taxaexp multiplica por cima.

| Níveis | Estágio | Onde caçar | Armaduras da faixa | Missões | Origem do conteúdo |
|---|---|---|---|---|---|
| 1–10 | 1º | Ilha dos Espíritos; Floresta Canção do Vento; Ilha dos Espíritos Malignos; Floresta Canção da Tempestade | Armadura Leve de Ferro, Armadura Leve do Aprendiz, Armadura Pesada de Ferro, Armadura Pesada do Aprendiz, Armadura do Aprendiz, Robe do Aprendiz… | 146 | 🟦 ORIGINAL |
| 11–20 | 1º | Ilha dos Espíritos; Floresta Canção do Vento; Floresta Canção do Crepúsculo; Ilha dos Espíritos Malignos; Floresta Canção da Tempestade | Armadura Leve de Couro Fino, Armadura Leve de Couro Grosso, Armadura Pesada de Couro Fino, Armadura Pesada de Couro Grosso, Armadura do Espírito, Armadura do Guerreiro Verde… | 33 | 🟦 ORIGINAL |
| 21–30 | 2º | Ilha dos Espíritos; Floresta Canção do Vento; Floresta Canção do Crepúsculo; Ilha dos Espíritos Malignos; Floresta Canção da Tempestade | Armadura Leve da Rajada, Armadura Leve do Redemoinho, Armadura Pesada da Rajada, Armadura Pesada do Redemoinho, Armadura do Dragão, Armadura do Vento… | 4 | 🟦 ORIGINAL |
| 31–40 | 2º | Ilha dos Espíritos; Floresta Canção do Vento; Floresta Canção do Crepúsculo; Floresta Canção da Tempestade; Ilha dos Espíritos Malignos (Infernal) (zona 40+) | Armadura Leve do Falcão Feroz, Armadura Leve do Vento Furioso, Armadura Pesada do Falcão Feroz, Armadura Pesada do Vento, Armadura da Terra, Armadura do Deus do Vento… | 4 | 🟦 ORIGINAL |
| 41–50 | 3º | Ilha dos Espíritos Malignos (Infernal) (zona 40+) | Armadura Celeste, Armadura Leve Celeste, Armadura Leve Rúnica, Armadura Pesada Celeste, Armadura Pesada Rúnica, Armadura Pesada Rúnica Real… | 0 | 🟧 NOSSO |
| 51–60 | 3º | Ilha dos Espíritos Malignos (Infernal) (zona 40+); Floresta Canção da Tempestade (Furiosa) (zona 55+) | Armadura Dracônica, Armadura Lendária, Armadura Leve Dracônica, Armadura Leve Lendária, Armadura Pesada Dracônica, Armadura Pesada Dracônica Real… | 0 | 🟧 NOSSO |
| 61–70 | 4º | Floresta Canção da Tempestade (Furiosa) (zona 55+); Catacumbas — 1º subsolo (zona 70+) | Armadura Abissal, Armadura Ancestral, Armadura Leve Abissal, Armadura Leve Ancestral, Armadura Pesada Abissal, Armadura Pesada Abissal Real… | 0 | 🟧 NOSSO |
| 71–80 | 4º | Catacumbas — 1º subsolo (zona 70+); Catacumbas — 2º subsolo (zona 78+) | Armadura Divina, Armadura Leve Divina, Armadura Leve Sagrada, Armadura Pesada Divina, Armadura Pesada Sagrada, Armadura Pesada Sagrada Real… | 0 | 🟧 NOSSO |
| 81–90 | 5º | Catacumbas — 2º subsolo (zona 78+); Passagem dos Espíritos (zona 86+); Caverna Secreta dos Espíritos (zona 90+) | Armadura Eterna, Armadura Leve Eterna, Armadura Leve Primordial, Armadura Pesada Eterna, Armadura Pesada Eterna Real, Armadura Pesada Primordial… | 0 | 🟧 NOSSO |
| 91–100 | 5º | Caverna Secreta dos Espíritos (zona 90+); Passagem dos Espíritos Malignos (zona 94+); Caverna Secreta dos Espíritos Malignos (zona 97+) | Armadura Imortal, Armadura Leve Imortal, Armadura Leve Suprema, Armadura Pesada Imortal, Armadura Pesada Suprema, Armadura Pesada Suprema Real… | 0 | 🟧 NOSSO |

EXP por nível (necessária para o próximo nível e o multiplicador dos monstros):

| Nível | EXP | × | Nível | EXP | × | Nível | EXP | × |
|---|---|---|---|---|---|---|---|---|
| 1 | 160 | 3 | 34 | 1.296.294 | 38 | 67 | 6.299.450 | 96 |
| 2 | 288 | 3 | 35 | 1.420.562 | 40 | 68 | 6.676.598 | 97 |
| 3 | 504 | 3 | 36 | 1.548.855 | 42 | 69 | 7.070.820 | 98 |
| 4 | 891 | 4 | 37 | 1.686.300 | 44 | 70 | 7.310.586 | 100 |
| 5 | 1.369 | 4 | 38 | 1.827.864 | 46 | 71 | 7.552.376 | 101 |
| 6 | 2.142 | 4 | 39 | 1.979.480 | 48 | 72 | 7.796.190 | 102 |
| 7 | 3.408 | 4 | 40 | 2.029.776 | 50 | 73 | 8.042.028 | 103 |
| 8 | 5.346 | 5 | 41 | 2.080.168 | 52 | 74 | 8.281.278 | 104 |
| 9 | 8.280 | 5 | 42 | 2.142.762 | 54 | 75 | 8.564.520 | 105 |
| 10 | 9.966 | 5 | 43 | 2.211.535 | 56 | 76 | 8.833.275 | 106 |
| 11 | 12.118 | 6 | 44 | 2.280.440 | 58 | 77 | 9.106.572 | 107 |
| 12 | 14.560 | 7 | 45 | 2.429.694 | 60 | 78 | 9.354.864 | 108 |
| 13 | 17.400 | 8 | 46 | 2.592.499 | 62 | 79 | 9.597.258 | 109 |
| 14 | 20.680 | 9 | 47 | 2.769.250 | 64 | 80 | 9.774.640 | 110 |
| 15 | 25.806 | 10 | 48 | 2.954.359 | 66 | 81 | 9.954.285 | 111 |
| 16 | 31.610 | 11 | 49 | 3.155.123 | 68 | 82 | 10.155.460 | 112 |
| 17 | 38.628 | 12 | 50 | 3.339.822 | 70 | 83 | 10.378.465 | 113 |
| 18 | 46.986 | 13 | 51 | 3.530.730 | 72 | 84 | 10.623.600 | 114 |
| 19 | 57.070 | 14 | 52 | 3.728.000 | 73 | 85 | 11.054.559 | 115 |
| 20 | 72.760 | 15 | 53 | 3.931.785 | 74 | 86 | 11.509.041 | 116 |
| 21 | 92.584 | 17 | 54 | 4.142.238 | 76 | 87 | 11.998.773 | 117 |
| 22 | 118.455 | 18 | 55 | 4.270.200 | 78 | 88 | 12.525.315 | 118 |
| 23 | 151.164 | 20 | 56 | 4.390.615 | 79 | 89 | 13.068.884 | 119 |
| 24 | 195.030 | 22 | 57 | 4.511.240 | 80 | 90 | 13.386.382 | 120 |
| 25 | 224.900 | 23 | 58 | 4.616.505 | 82 | 91 | 13.704.474 | 121 |
| 26 | 261.690 | 25 | 59 | 4.714.160 | 84 | 92 | 14.023.160 | 122 |
| 27 | 303.589 | 27 | 60 | 4.823.280 | 85 | 93 | 14.342.440 | 123 |
| 28 | 351.190 | 28 | 61 | 4.933.863 | 86 | 94 | 14.650.983 | 124 |
| 29 | 407.242 | 30 | 62 | 5.053.212 | 88 | 95 | 15.232.126 | 125 |
| 30 | 515.958 | 32 | 63 | 5.189.391 | 90 | 96 | 15.819.496 | 126 |
| 31 | 651.882 | 33 | 64 | 5.334.648 | 91 | 97 | 16.387.349 | 127 |
| 32 | 821.500 | 35 | 65 | 5.634.125 | 92 | 98 | 16.959.729 | 128 |
| 33 | 1.033.066 | 37 | 66 | 5.955.113 | 94 | 99 | 17.523.708 | 129 |

## Mundo: mapas e zonas

| Mapa | Id | Nível dos monstros | Entrada | Monstros | NPCs | Origem |
|---|---|---|---|---|---|---|
| Ilha dos Espíritos | 40001 | 1–34 | livre | 872 | 16 | 🟦 ORIGINAL |
| Floresta Canção do Vento | 40002 | 9–35 | livre | 726 | 17 | 🟦 ORIGINAL |
| Floresta Canção do Crepúsculo | 40003 | 14–39 | livre | 1089 | 16 | 🟦 ORIGINAL |
| Mioden | 40006 | — | livre | 48 | 106 | 🟦 ORIGINAL |
| Ilha dos Espíritos Malignos | 50001 | 5–23 | livre | 559 | 20 | 🟦 ORIGINAL |
| Floresta Canção da Tempestade | 50002 | 9–34 | livre | 1572 | 13 | 🟦 ORIGINAL |
| Ilha dos Espíritos Malignos (Infernal) | 60001 | 40–55 | 40+ | 559 | 1 | 🟧 NOSSO |
| Floresta Canção da Tempestade (Furiosa) | 60002 | 55–70 | 55+ | 1572 | 1 | 🟧 NOSSO |
| Catacumbas — 1º subsolo | 40004 | 70–78 | 70+ | 99 | 1 | 🟧 NOSSO |
| Catacumbas — 2º subsolo | 40005 | 78–86 | 78+ | 109 | 1 | 🟧 NOSSO |
| Passagem dos Espíritos | 40009 | 86–90 | 86+ | 36 | 1 | 🟧 NOSSO |
| Caverna Secreta dos Espíritos | 40010 | 90–94 | 90+ | 39 | 1 | 🟧 NOSSO |
| Passagem dos Espíritos Malignos | 50003 | 94–97 | 94+ | 36 | 1 | 🟧 NOSSO |
| Caverna Secreta dos Espíritos Malignos | 50004 | 97–100 | 97+ | 34 | 1 | 🟧 NOSSO |
| Passagem Canção do Vento | 40011 | 11–21 | livre | 51 | 0 | 🟦 ORIGINAL (só GM) |

🟧 NOSSO As zonas de nível alto usam terrenos do cliente que não tinham monstros nem entrada (Catacumbas, Passagens e Cavernas) e versões "infernais" dos mapas de 2008. Entrada pelo navio (nível exigido) ou pelo Guardião dos Abismos em Mioden.

![40001_Ilha_dos_Espiritos](img/doc/mapa_40001_Ilha_dos_Espiritos.jpg)

![40002_Floresta_Cancao_do_Vento](img/doc/mapa_40002_Floresta_Cancao_do_Vento.jpg)

![40003_Floresta_Cancao_do_Crepusculo](img/doc/mapa_40003_Floresta_Cancao_do_Crepusculo.jpg)

![40004_Catacumbas_1o_subsolo](img/doc/mapa_40004_Catacumbas_1o_subsolo.jpg)

![40005_Catacumbas_2o_subsolo](img/doc/mapa_40005_Catacumbas_2o_subsolo.jpg)

![40006_Mioden](img/doc/mapa_40006_Mioden.jpg)

![40009_Passagem_dos_Espiritos](img/doc/mapa_40009_Passagem_dos_Espiritos.jpg)

![40010_Caverna_Secreta_dos_Espiritos](img/doc/mapa_40010_Caverna_Secreta_dos_Espiritos.jpg)

![50001_Ilha_dos_Espiritos_Malignos](img/doc/mapa_50001_Ilha_dos_Espiritos_Malignos.jpg)

![50002_Floresta_Cancao_da_Tempestade](img/doc/mapa_50002_Floresta_Cancao_da_Tempestade.jpg)

![50003_Passagem_dos_Espiritos_Malignos](img/doc/mapa_50003_Passagem_dos_Espiritos_Malignos.jpg)

![50004_Caverna_Secreta_dos_Espiritos_Malignos](img/doc/mapa_50004_Caverna_Secreta_dos_Espiritos_Malignos.jpg)

![60001_Ilha_dos_Espiritos_Malignos_Infernal](img/doc/mapa_60001_Ilha_dos_Espiritos_Malignos_Infernal.jpg)

![60002_Floresta_Cancao_da_Tempestade_Furiosa](img/doc/mapa_60002_Floresta_Cancao_da_Tempestade_Furiosa.jpg)

## Monstros

🟦 ORIGINAL modelo, animação, nível, escala, falas e sons. Atributos: 38 do cliente inglês de ago/2008 (🟦 ORIGINAL), 108 estimados pelo nível (🟪 MISTO). 🟧 NOSSO 80 elites (vida ×0,8, dano ×(1 + nível/10)) para o 40–100 e os chefes com vida/dano ajustáveis.

![Miniaturas dos monstros](img/doc/monstros.jpg)

| Monstro | Nível | Vida | Dano | Defesa | EXP base | Onde | Origem |
|---|---|---|---|---|---|---|---|
| Bring | 1 | 34 | 3-4 | 2 | 16 | Ilha dos Espíritos | 🟪 MISTO |
| Bring | 2 | 44 | 4-5 | 3 | 17 | Ilha dos Espíritos | 🟪 MISTO |
| Puring | 2 | 44 | 4-5 | 3 | 17 | Ilha dos Espíritos | 🟪 MISTO |
| Puring | 3 | 54 | 5-6 | 4 | 19 | Ilha dos Espíritos | 🟪 MISTO |
| Dix | 3 | 54 | 5-6 | 4 | 19 | Ilha dos Espíritos | 🟪 MISTO |
| Dix | 3 | 54 | 5-6 | 4 | 19 | Ilha dos Espíritos | 🟪 MISTO |
| Dixie | 4 | 66 | 6-7 | 6 | 21 | Ilha dos Espíritos | 🟪 MISTO |
| Bring Sombrio | 5 | 58 | 5-6 | 6 | 24 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Dixie | 5 | 76 | 7-8 | 7 | 24 | Ilha dos Espíritos | 🟪 MISTO |
| Bring Sombrio | 6 | 86 | 8-9 | 8 | 28 |  | 🟪 MISTO |
| Príncipe Bring | 6 | 86 | 8-9 | 8 | 28 | Ilha dos Espíritos | 🟪 MISTO |
| Puring Sombrio | 6 | 66 | 5-6 | 7 | 28 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Devorador de Madeira | 6 | 86 | 8-9 | 8 | 28 | Ilha dos Espíritos | 🟪 MISTO |
| Puring Sombrio | 7 | 96 | 9-10 | 10 | 31 |  | 🟪 MISTO |
| Dix Sombrio | 7 | 70 | 6-7 | 9 | 31 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Devorador de Madeira | 7 | 96 | 9-10 | 10 | 31 | Ilha dos Espíritos | 🟪 MISTO |
| Rafflesia | 7 | 96 | 9-10 | 10 | 31 | Ilha dos Espíritos | 🟪 MISTO |
| Dix Sombrio | 8 | 108 | 10-11 | 11 | 35 |  | 🟪 MISTO |
| Dixie Sombria | 8 | 78 | 6-7 | 10 | 35 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Rafflesia | 8 | 108 | 10-11 | 11 | 35 | Ilha dos Espíritos | 🟪 MISTO |
| Dixie Sombria | 9 | 118 | 10-12 | 12 | 45 |  | 🟪 MISTO |
| Devorador de Cadáveres | 9 | 102 | 8-9 | 11 | 45 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Minig Prateado | 9 | 118 | 10-12 | 12 | 45 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Devorador de Cadáveres | 10 | 128 | 11-12 | 14 | 46 |  | 🟪 MISTO |
| Rafflesia Sombria | 10 | 116 | 9-10 | 13 | 46 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Minig | 10 | 170 | 14-15 | 15 | 46 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟦 ORIGINAL |
| Minig Prateado | 10 | 148 | 17-18 | 15 | 46 | Floresta Canção do Vento | 🟦 ORIGINAL |
| Rafflesia Sombria | 11 | 140 | 12-13 | 15 | 56 |  | 🟪 MISTO |
| Cogumelo Venenoso Sombrio | 11 | 140 | 12-13 | 15 | 56 | Ilha dos Espíritos Malignos | 🟪 MISTO |
| Minig | 11 | 164 | 9-10 | 13 | 56 | Floresta Canção do Vento | 🟦 ORIGINAL |
| Goblin-urso Guerreiro | 11 | 140 | 12-13 | 15 | 56 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Goblin-urso Bárbaro | 11 | 218 | 18-19 | 19 | 56 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟦 ORIGINAL |
| Cogumelo Nojento Sombrio | 12 | 150 | 13-14 | 16 | 61 | Ilha dos Espíritos Malignos | 🟪 MISTO |
| Cogumelo Venenoso Sombrio | 12 | 150 | 13-14 | 16 | 61 |  | 🟪 MISTO |
| Goblin-urso Vidente | 12 | 182 | 13-14 | 24 | 61 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Goblin-urso Guerreiro | 12 | 150 | 13-14 | 16 | 61 | Floresta Canção do Vento, Passagem Canção do Vento | 🟪 MISTO |
| Goblin-urso Bárbaro | 12 | 186 | 13-14 | 15 | 61 | Floresta Canção do Vento, Passagem Canção do Vento | 🟪 MISTO |
| Cogumelo Nojento Sombrio | 13 | 160 | 14-15 | 18 | 71 |  | 🟪 MISTO |
| Gibão Sombrio | 13 | 178 | 14-15 | 18 | 71 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Goblin-urso Vidente | 13 | 196 | 14-15 | 26 | 71 | Floresta Canção do Vento, Passagem Canção do Vento | 🟪 MISTO |
| Lobo Infernal | 14 | 126 | 10-11 | 16 | 83 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Gibão Sombrio | 14 | 172 | 15-16 | 19 | 83 |  | 🟪 MISTO |
| Dune Striker | 14 | 172 | 15-16 | 19 | 83 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Dune Stalker | 14 | 224 | 22-23 | 23 | 83 | Floresta Canção do Crepúsculo | 🟦 ORIGINAL |
| Dune Specter | 14 | 172 | 15-16 | 19 | 83 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Marid Arqueiro Vil | 14 | 164 | 15-16 | 24 | 83 | Floresta Canção do Vento | 🟪 MISTO |
| Marid Assassino Vil | 14 | 394 | 43-44 | 30 | 83 | Floresta Canção do Vento | 🟦 ORIGINAL |
| Tanisa (chefe) | 14 | 516 | 24-26 | 19 | 83 | Floresta Canção do Vento | 🟪 MISTO |
| Lobo Infernal | 15 | 166 | 16-17 | 26 | 97 |  | 🟪 MISTO |
| Slime Sombrio | 15 | 136 | 10-10 | 17 | 97 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Dune Holder | 15 | 224 | 16-17 | 19 | 97 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Dune Striker | 15 | 182 | 16-17 | 20 | 97 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Dune Stalker | 15 | 166 | 16-17 | 26 | 97 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Dune Specter | 15 | 182 | 16-17 | 20 | 97 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Marid Guerreiro Vil | 15 | 540 | 35-36 | 24 | 97 | Floresta Canção do Vento | 🟦 ORIGINAL |
| Marid Arqueiro Vil | 15 | 330 | 35-36 | 45 | 97 | Floresta Canção do Vento | 🟦 ORIGINAL |
| Marid Assassino Vil | 15 | 330 | 61-62 | 24 | 97 | Floresta Canção do Vento | 🟦 ORIGINAL |
| Sapo Gigante Sombrio | 16 | 134 | 11-12 | 18 | 105 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Slime Sombrio | 16 | 238 | 17-18 | 21 | 105 |  | 🟪 MISTO |
| Dune Holder | 16 | 238 | 17-18 | 21 | 105 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Bunnyrobo | 16 | 192 | 17-18 | 22 | 105 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Marid Guerreiro Vil | 16 | 192 | 17-18 | 22 | 105 | Floresta Canção do Vento | 🟪 MISTO |
| Cogumelo Venenoso | 17 | 204 | 17-18 | 23 | 114 | Ilha dos Espíritos | 🟪 MISTO |
| Sapo Gigante Sombrio | 17 | 186 | 17-18 | 29 | 114 |  | 🟪 MISTO |
| Tigre das Trevas | 17 | 186 | 16-17 | 22 | 114 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Bunnyrobo | 17 | 240 | 36-37 | 22 | 114 | Floresta Canção do Crepúsculo | 🟦 ORIGINAL |
| Cogumelo Nojento | 18 | 194 | 19-20 | 23 | 124 | Ilha dos Espíritos, Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Cogumelo Venenoso | 18 | 214 | 18-20 | 24 | 124 | Ilha dos Espíritos | 🟪 MISTO |
| Tigre das Trevas | 18 | 196 | 18-20 | 30 | 124 |  | 🟪 MISTO |
| Gorila Sombrio | 18 | 198 | 18-19 | 30 | 124 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Cogumelo Nojento | 19 | 224 | 19-20 | 26 | 135 | Ilha dos Espíritos | 🟪 MISTO |
| Gibão | 19 | 224 | 19-20 | 26 | 135 | Ilha dos Espíritos | 🟪 MISTO |
| Gorila Sombrio | 19 | 246 | 19-20 | 26 | 135 |  | 🟦 ORIGINAL |
| Marid Arqueiro Sombrio | 19 | 214 | 19-20 | 32 | 135 | Ilha dos Espíritos Malignos | 🟪 MISTO |
| Marid Assassino Sombrio | 19 | 206 | 19-20 | 32 | 135 | Ilha dos Espíritos Malignos | 🟪 MISTO |
| Gibão | 20 | 234 | 20-21 | 27 | 147 | Ilha dos Espíritos | 🟪 MISTO |
| Tigre da Selva | 20 | 214 | 20-21 | 34 | 147 | Ilha dos Espíritos | 🟪 MISTO |
| Marid Guerreiro Sombrio | 20 | 234 | 20-21 | 27 | 147 | Ilha dos Espíritos Malignos | 🟪 MISTO |
| Marid Bruxo Sombrio | 20 | 286 | 20-21 | 39 | 147 | Ilha dos Espíritos Malignos | 🟪 MISTO |
| Marid Arqueiro Sombrio | 20 | 226 | 20-21 | 34 | 147 |  | 🟪 MISTO |
| Marid Assassino Sombrio | 20 | 214 | 20-21 | 34 | 147 |  | 🟪 MISTO |
| Espírito do Vento de Pedra | 20 | 286 | 20-21 | 39 | 147 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Tigre da Selva | 21 | 224 | 21-22 | 35 | 153 | Ilha dos Espíritos | 🟪 MISTO |
| Marid Guerreiro Sombrio | 21 | 246 | 21-22 | 28 | 153 |  | 🟪 MISTO |
| Marid Bruxo Sombrio | 21 | 298 | 21-22 | 41 | 153 |  | 🟪 MISTO |
| Fantasma | 21 | 246 | 21-22 | 28 | 153 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Espírito do Vento de Pedra | 21 | 214 | 20-22 | 26 | 153 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟦 ORIGINAL |
| Fantasma | 22 | 288 | 22-23 | 30 | 160 | Floresta Canção do Vento | 🟦 ORIGINAL |
| Esqueleto Frade | 23 | 324 | 23-24 | 45 | 167 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Esqueleto Soldado | 23 | 206 | 16-17 | 31 | 167 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟦 ORIGINAL |
| Chefe de Guerra Marid Sombrio (chefe) | 23 | 2682 | 90-91 | 37 | 167 | Ilha dos Espíritos Malignos | 🟦 ORIGINAL |
| Esqueleto Cabalista | 24 | 336 | 24-25 | 47 | 174 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Esqueleto Frade | 24 | 336 | 24-25 | 47 | 174 | Floresta Canção do Vento | 🟪 MISTO |
| Esqueleto Soldado | 24 | 278 | 24-25 | 32 | 174 | Floresta Canção do Vento | 🟪 MISTO |
| Planta Espiritual | 24 | 278 | 24-25 | 32 | 174 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Sapo Gigante | 25 | 264 | 25-26 | 42 | 182 | Ilha dos Espíritos | 🟪 MISTO |
| Esqueleto Cabalista | 25 | 350 | 25-26 | 48 | 182 | Floresta Canção do Vento | 🟪 MISTO |
| Bordo Espiritual | 25 | 298 | 23-24 | 32 | 182 | Floresta Canção do Crepúsculo | 🟦 ORIGINAL |
| Planta Espiritual | 25 | 288 | 25-26 | 34 | 182 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Sapo Gigante | 26 | 274 | 25-26 | 43 | 190 | Ilha dos Espíritos | 🟪 MISTO |
| Lobo | 26 | 274 | 25-26 | 43 | 190 | Ilha dos Espíritos | 🟪 MISTO |
| Bordo Espiritual | 26 | 298 | 25-26 | 35 | 190 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Soldado Águia | 26 | 298 | 25-26 | 35 | 190 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Lobo | 27 | 284 | 26-27 | 45 | 199 | Ilha dos Espíritos | 🟪 MISTO |
| Gorila Feroz | 27 | 382 | 26-27 | 34 | 199 | Ilha dos Espíritos | 🟪 MISTO |
| Soldado Águia | 27 | 232 | 14-16 | 35 | 199 | Floresta Canção do Crepúsculo | 🟦 ORIGINAL |
| Líder Corrupto (chefe) | 27 | 1146 | 42-43 | 34 | 199 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Gorila Feroz | 28 | 232 | 15-16 | 35 | 208 | Ilha dos Espíritos | 🟦 ORIGINAL |
| Marid Arqueiro | 29 | 316 | 28-29 | 49 | 217 | Ilha dos Espíritos | 🟪 MISTO |
| Marid Assassino | 29 | 240 | 18-19 | 45 | 217 | Ilha dos Espíritos | 🟦 ORIGINAL |
| Marid Arqueiro | 30 | 326 | 29-30 | 50 | 227 | Ilha dos Espíritos | 🟪 MISTO |
| Marid Assassino | 30 | 214 | 14-15 | 32 | 227 | Ilha dos Espíritos | 🟦 ORIGINAL |
| Presa Branca (chefe) | 30 | 1260 | 46-48 | 38 | 227 | Ilha dos Espíritos | 🟪 MISTO |
| Slime | 31 | 434 | 30-31 | 40 | 240 | Floresta Canção do Vento | 🟪 MISTO |
| Marid Guerreiro | 31 | 352 | 30-31 | 42 | 240 | Ilha dos Espíritos | 🟪 MISTO |
| Marid Bruxo | 31 | 426 | 30-31 | 60 | 240 | Ilha dos Espíritos | 🟪 MISTO |
| Gremlin Ladrão | 31 | 322 | 30-31 | 51 | 240 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Gremlin Lutador | 31 | 278 | 23-24 | 41 | 240 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟦 ORIGINAL |
| Slime | 32 | 446 | 31-32 | 41 | 248 | Floresta Canção do Vento | 🟪 MISTO |
| Marid Guerreiro | 32 | 362 | 31-32 | 43 | 248 | Ilha dos Espíritos | 🟪 MISTO |
| Marid Bruxo | 32 | 438 | 31-32 | 61 | 248 | Ilha dos Espíritos | 🟪 MISTO |
| Gremlin Mago | 32 | 438 | 31-32 | 61 | 248 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Gremlin Ladrão | 32 | 332 | 31-32 | 53 | 248 | Floresta Canção do Vento | 🟪 MISTO |
| Gremlin Lutador | 32 | 362 | 31-32 | 43 | 248 | Floresta Canção do Vento | 🟪 MISTO |
| Gremlin Mago | 33 | 452 | 32-33 | 63 | 259 | Floresta Canção do Vento | 🟪 MISTO |
| Mimesis Lutador | 33 | 374 | 32-33 | 44 | 259 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Mimesis Caçador | 34 | 368 | 24-25 | 49 | 271 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟦 ORIGINAL |
| Mimesis Mago | 34 | 464 | 33-34 | 65 | 271 | Floresta Canção do Vento, Floresta Canção da Tempestade | 🟪 MISTO |
| Mimesis Lutador | 34 | 384 | 33-34 | 46 | 271 | Floresta Canção do Vento | 🟪 MISTO |
| Selvagem Berserker | 34 | 472 | 33-34 | 43 | 271 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Chefe de Guerra Marid (chefe) | 34 | 1416 | 53-54 | 43 | 271 | Ilha dos Espíritos | 🟪 MISTO |
| Mimesis Caçador | 35 | 378 | 33-34 | 59 | 284 | Floresta Canção do Vento | 🟪 MISTO |
| Mimesis Mago | 35 | 478 | 33-34 | 67 | 284 | Floresta Canção do Vento | 🟪 MISTO |
| Selvagem Guerreiro | 35 | 426 | 27-28 | 40 | 284 | Floresta Canção do Crepúsculo | 🟦 ORIGINAL |
| Selvagem Berserker | 35 | 486 | 33-34 | 45 | 284 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Selvagem Guerreiro | 36 | 404 | 34-35 | 48 | 297 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Crocodilo do Pântano | 37 | 512 | 35-36 | 47 | 311 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Selvagem Batedor | 37 | 398 | 35-36 | 62 | 311 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Crocodilo do Pântano | 38 | 340 | 30-31 | 45 | 330 | Floresta Canção do Crepúsculo | 🟦 ORIGINAL |
| Crocodilo Couraçado | 38 | 524 | 36-37 | 48 | 330 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Selvagem Ladino | 38 | 390 | 36-37 | 63 | 330 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Selvagem Batedor | 38 | 408 | 36-37 | 64 | 330 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Crocodilo Couraçado | 39 | 310 | 24-24 | 47 | 340 | Floresta Canção do Crepúsculo | 🟦 ORIGINAL |
| Selvagem Ladino | 39 | 400 | 37-38 | 64 | 340 | Floresta Canção do Crepúsculo | 🟪 MISTO |
| Bring Sombrio Infernal | 40 | 358 | 190-195 | 54 | 350 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Puring Sombrio Infernal | 41 | 366 | 199-204 | 55 | 374 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Dix Sombrio Infernal | 42 | 374 | 208-208 | 56 | 392 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Dixie Sombria Infernal | 42 | 374 | 208-208 | 56 | 392 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Devorador de Cadáveres Infernal | 43 | 384 | 217-223 | 58 | 411 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Rafflesia Sombria Infernal | 44 | 392 | 221-227 | 59 | 431 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Cogumelo Venenoso Sombrio Infernal | 45 | 400 | 231-236 | 60 | 452 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Cogumelo Nojento Sombrio Infernal | 46 | 410 | 241-246 | 62 | 474 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Gibão Sombrio Infernal | 47 | 418 | 251-256 | 63 | 497 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Lobo Infernal Infernal | 48 | 390 | 261-267 | 79 | 521 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Slime Sombrio Infernal | 48 | 525 | 261-267 | 61 | 521 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Sapo Gigante Sombrio Infernal | 49 | 398 | 271-277 | 80 | 546 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Tigre das Trevas Infernal | 50 | 406 | 282-288 | 82 | 572 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Cogumelo Nojento Infernal | 51 | 451 | 293-293 | 68 | 600 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Gorila Sombrio Infernal | 51 | 555 | 293-293 | 65 | 600 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Marid Arqueiro Sombrio Infernal | 52 | 440 | 298-304 | 87 | 629 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Marid Assassino Sombrio Infernal | 52 | 421 | 298-304 | 85 | 629 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Marid Guerreiro Sombrio Infernal | 52 | 459 | 298-304 | 70 | 629 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Marid Bruxo Sombrio Infernal | 52 | 557 | 298-304 | 99 | 629 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Chefe de Guerra Marid Sombrio Infernal | 55 | 597 | 332-338 | 70 | 715 | Ilha dos Espíritos Malignos (Infernal) | 🟧 NOSSO |
| Minig Prateado da Tempestade | 55 | 485 | 332-338 | 74 | 715 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Minig da Tempestade | 56 | 494 | 343-350 | 75 | 750 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Goblin-urso Guerreiro da Tempestade | 56 | 494 | 343-350 | 75 | 750 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Goblin-urso Bárbaro da Tempestade | 56 | 608 | 343-350 | 71 | 750 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Goblin-urso Vidente da Tempestade | 57 | 608 | 355-362 | 108 | 787 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Fantasma da Tempestade | 62 | 546 | 410-418 | 83 | 1002 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Espírito do Vento de Pedra da Tempestade | 62 | 659 | 410-418 | 117 | 1002 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Espírito do Vento de Pedra da Tempestade | 62 | 659 | 410-418 | 117 | 1002 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Esqueleto Frade da Tempestade | 63 | 669 | 423-431 | 119 | 1052 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Esqueleto Soldado da Tempestade | 63 | 554 | 423-431 | 84 | 1052 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Esqueleto Cabalista da Tempestade | 64 | 680 | 437-444 | 121 | 1104 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Líder Corrupto da Tempestade (chefe) | 66 | 2136 | 742-754 | 84 | 1216 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Gremlin Ladrão da Tempestade | 68 | 546 | 491-499 | 111 | 1339 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Gremlin Lutador da Tempestade | 68 | 595 | 491-499 | 91 | 1339 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Gremlin Mago da Tempestade | 69 | 731 | 506-506 | 130 | 1405 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Mimesis Lutador da Tempestade | 69 | 605 | 506-506 | 92 | 1405 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Mimesis Caçador da Tempestade | 70 | 587 | 512-520 | 116 | 1475 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Mimesis Mago da Tempestade | 70 | 741 | 512-520 | 132 | 1475 | Floresta Canção da Tempestade (Furiosa) | 🟧 NOSSO |
| Fantasma Ancestral | 70 | 613 | 512-520 | 94 | 1475 | Catacumbas — 1º subsolo | 🟧 NOSSO |
| Fantasma Ancestral | 71 | 621 | 526-535 | 95 | 1548 | Catacumbas — 1º subsolo | 🟧 NOSSO |
| Esqueleto Frade Ancestral | 73 | 771 | 556-564 | 138 | 1706 | Catacumbas — 1º subsolo | 🟧 NOSSO |
| Esqueleto Soldado Ancestral | 73 | 638 | 556-564 | 98 | 1706 | Catacumbas — 1º subsolo | 🟧 NOSSO |
| Esqueleto Cabalista Ancestral | 74 | 782 | 571-580 | 139 | 1791 | Catacumbas — 1º subsolo | 🟧 NOSSO |
| Esqueleto Frade Ancestral | 74 | 782 | 571-580 | 139 | 1791 | Catacumbas — 1º subsolo | 🟧 NOSSO |
| Esqueleto Soldado Ancestral | 74 | 646 | 571-580 | 99 | 1791 | Catacumbas — 1º subsolo | 🟧 NOSSO |
| Esqueleto Cabalista Ancestral | 75 | 792 | 586-595 | 141 | 1880 | Catacumbas — 1º subsolo | 🟧 NOSSO |
| Líder Corrupto Ancestral | 78 | 837 | 634-634 | 99 | 2175 | Catacumbas — 1º subsolo | 🟧 NOSSO |
| Esqueleto Frade Sepulcral | 78 | 822 | 634-634 | 147 | 2175 | Catacumbas — 2º subsolo | 🟧 NOSSO |
| Esqueleto Soldado Sepulcral | 78 | 680 | 634-634 | 104 | 2175 | Catacumbas — 2º subsolo | 🟧 NOSSO |
| Esqueleto Cabalista Sepulcral | 79 | 834 | 641-650 | 149 | 2283 | Catacumbas — 2º subsolo | 🟧 NOSSO |
| Mimesis Lutador Sepulcral | 85 | 741 | 741-750 | 114 | 3056 | Catacumbas — 2º subsolo | 🟧 NOSSO |
| Mimesis Caçador Sepulcral | 85 | 709 | 741-750 | 141 | 3056 | Catacumbas — 2º subsolo | 🟧 NOSSO |
| Mimesis Mago Sepulcral | 85 | 894 | 741-750 | 160 | 3056 | Catacumbas — 2º subsolo | 🟧 NOSSO |
| Mimesis Lutador Sepulcral | 85 | 741 | 741-750 | 114 | 3056 | Catacumbas — 2º subsolo | 🟧 NOSSO |
| Mimesis Caçador Sepulcral | 86 | 717 | 749-758 | 142 | 3208 | Catacumbas — 2º subsolo | 🟧 NOSSO |
| Mimesis Mago Sepulcral | 86 | 906 | 749-758 | 162 | 3208 | Catacumbas — 2º subsolo | 🟧 NOSSO |
| Espírito do Vento de Pedra Espectral | 86 | 906 | 749-758 | 162 | 3208 | Passagem dos Espíritos | 🟧 NOSSO |
| Espírito do Vento de Pedra Espectral | 87 | 915 | 766-776 | 164 | 3368 | Passagem dos Espíritos | 🟧 NOSSO |
| Planta Espiritual Espectral | 89 | 774 | 802-812 | 119 | 3712 | Passagem dos Espíritos | 🟧 NOSSO |
| Planta Espiritual Espectral | 90 | 782 | 820-830 | 120 | 3897 | Passagem dos Espíritos | 🟧 NOSSO |
| Bordo Espiritual Espectral | 90 | 782 | 820-830 | 120 | 3897 | Caverna Secreta dos Espíritos | 🟧 NOSSO |
| Bordo Espiritual Espectral | 91 | 792 | 838-848 | 122 | 4091 | Caverna Secreta dos Espíritos | 🟧 NOSSO |
| Slime Espectral | 93 | 994 | 876-886 | 118 | 4509 | Caverna Secreta dos Espíritos | 🟧 NOSSO |
| Gremlin Ladrão Espectral | 93 | 741 | 876-886 | 152 | 4509 | Caverna Secreta dos Espíritos | 🟧 NOSSO |
| Gremlin Lutador Espectral | 93 | 808 | 876-886 | 124 | 4509 | Caverna Secreta dos Espíritos | 🟧 NOSSO |
| Slime Espectral | 94 | 1003 | 894-905 | 119 | 4734 | Caverna Secreta dos Espíritos | 🟧 NOSSO |
| Gremlin Mago Espectral | 94 | 987 | 894-905 | 177 | 4734 | Caverna Secreta dos Espíritos | 🟧 NOSSO |
| Lobo Infernal Abissal | 94 | 749 | 894-905 | 153 | 4734 | Passagem dos Espíritos Malignos | 🟧 NOSSO |
| Lobo Infernal Abissal | 95 | 757 | 903-914 | 155 | 4970 | Passagem dos Espíritos Malignos | 🟧 NOSSO |
| Slime Sombrio Abissal | 95 | 1014 | 903-914 | 120 | 4970 | Passagem dos Espíritos Malignos | 🟧 NOSSO |
| Slime Sombrio Abissal | 95 | 1014 | 903-914 | 120 | 4970 | Passagem dos Espíritos Malignos | 🟧 NOSSO |
| Gorila Sombrio Abissal | 96 | 1026 | 922-933 | 122 | 5218 | Passagem dos Espíritos Malignos | 🟧 NOSSO |
| Gorila Sombrio Abissal | 97 | 1035 | 942-952 | 123 | 5478 | Passagem dos Espíritos Malignos | 🟧 NOSSO |
| Marid Arqueiro Sombrio Abissal | 97 | 806 | 942-952 | 160 | 5478 | Caverna Secreta dos Espíritos Malignos | 🟧 NOSSO |
| Marid Assassino Sombrio Abissal | 97 | 771 | 942-952 | 158 | 5478 | Caverna Secreta dos Espíritos Malignos | 🟧 NOSSO |
| Marid Guerreiro Sombrio Abissal | 98 | 851 | 961-972 | 131 | 5751 | Caverna Secreta dos Espíritos Malignos | 🟧 NOSSO |
| Marid Bruxo Sombrio Abissal | 98 | 1027 | 961-972 | 184 | 5751 | Caverna Secreta dos Espíritos Malignos | 🟧 NOSSO |
| Fantasma Abissal | 98 | 851 | 961-972 | 131 | 5751 | Caverna Secreta dos Espíritos Malignos | 🟧 NOSSO |
| Fantasma Abissal | 99 | 859 | 981-992 | 132 | 6038 | Caverna Secreta dos Espíritos Malignos | 🟧 NOSSO |
| Chefe de Guerra Marid Sombrio Abissal | 100 | 1067 | 1001-1012 | 127 | 6340 | Caverna Secreta dos Espíritos Malignos | 🟧 NOSSO |

## Itens

| Origem | Itens |
|---|---|
| 🟦 ORIGINAL | 1689 |
| 🟧 NOSSO | 785 |
| 🟪 MISTO | 228 |
| Total | 2702 |

- 🟦 ORIGINAL Até o nível 40 (armas) / 39 (armaduras) / 46 (anéis): os itens do cliente de 2008, com nome traduzido, ícone, modelo e status.
- 🟪 MISTO 228 variantes que o cliente trazia só com nome técnico (Sword1_5_04…): arte original, nível e status nossos — viraram a progressão do 40 ao 100.
- 🟧 NOSSO 692 itens de nível alto (12 degraus por linha até o 100) com visual próprio por degrau (modelo da família + ícone tingido), linha leve até o 100, elixires, pergaminhos, cristais de invocação, gemas de refino, itens de missão, Orbe da Memória Superior, Pergaminho de Expansão da Memória e as três armas inéditas do cliente que nenhum item usava (Lâmina do Crepúsculo, Machado Áureo, Escudo do Sol Nascente), hoje os últimos itens do jogo (nível 100).
- Lista completa, item por item: docs/ITENS.md. Equipamento por classe em ordem de nível: docs/EQUIPAMENTOS.md.

| Tipo | Itens | Níveis | 🟦 ORIGINAL | 🟪 MISTO | 🟧 NOSSO |
|---|---|---|---|---|---|
| Espada de uma mão | 91 | 0–96 | 35 | 8 | 48 |
| Arco | 89 | 0–96 | 33 | 8 | 48 |
| Garra | 89 | 0–96 | 33 | 8 | 48 |
| Lança/dardo | 89 | 0–96 | 33 | 8 | 48 |
| Machado de uma mão | 89 | 0–96 | 33 | 8 | 48 |
| Maça | 89 | 0–96 | 33 | 8 | 48 |
| Cajado | 89 | 0–96 | 33 | 8 | 48 |
| Machado de duas mãos | 89 | 6–100 | 32 | 8 | 49 |
| Espada de duas mãos | 89 | 6–100 | 32 | 8 | 49 |
| Foice | 88 | 6–100 | 32 | 8 | 48 |
| Martelo de duas mãos | 88 | 6–100 | 32 | 8 | 48 |
| Amuleto | 64 | 11–96 | 12 | 36 | 16 |
| Escudo | 54 | 0–100 | 33 | 8 | 13 |
| Manopla | 48 | 1–97 | 16 | 8 | 24 |
| Armadura | 48 | 1–99 | 16 | 8 | 24 |
| Sabatons | 48 | 1–98 | 16 | 8 | 24 |
| Anel | 48 | 11–96 | 8 | 24 | 16 |
| Luvas (robe) | 36 | 1–97 | 8 | 16 | 12 |
| Robe | 36 | 1–99 | 8 | 16 | 12 |
| Botas (robe) | 36 | 1–98 | 8 | 16 | 12 |
| Luvas leves | 20 | 1–97 | 8 | 0 | 12 |
| Cinto | 20 | 3–96 | 8 | 0 | 12 |
| Armadura leve | 20 | 1–99 | 8 | 0 | 12 |
| Botas leves | 20 | 1–98 | 8 | 0 | 12 |
| Tiara | 20 | 1–100 | 8 | 0 | 12 |
| Gema de refino | 12 | 0–0 | 0 | 0 | 12 |
| Cristal de invocação | 11 | 7–37 | 0 | 0 | 11 |
| Sheltom | 10 | 1–55 | 10 | 0 | 0 |
| Elixir | 8 | 0–0 | 0 | 0 | 8 |
| Pergaminho | 5 | 0–0 | 0 | 0 | 5 |

![aneis](img/itens/aneis.png)

![arcos](img/itens/arcos.png)

![armaduras leves](img/itens/armaduras_leves.png)

![armaduras pesadas e normais](img/itens/armaduras_pesadas_e_normais.png)

![botas leves](img/itens/botas_leves.png)

![botas robe](img/itens/botas_robe.png)

![cajados](img/itens/cajados.png)

![cintos](img/itens/cintos.png)

![colares](img/itens/colares.png)

![cristais de invocacao](img/itens/cristais_de_invocacao.png)

![elixires](img/itens/elixires.png)

![escudos](img/itens/escudos.png)

![espadas de duas maos](img/itens/espadas_de_duas_maos.png)

![espadas de uma mao](img/itens/espadas_de_uma_mao.png)

![foices](img/itens/foices.png)

![garras](img/itens/garras.png)

![gemas de refino](img/itens/gemas_de_refino.png)

![lancas dardos](img/itens/lancas_dardos.png)

![luvas leves](img/itens/luvas_leves.png)

![luvas robe](img/itens/luvas_robe.png)

![macas](img/itens/macas.png)

![machados de duas maos](img/itens/machados_de_duas_maos.png)

![machados de uma mao](img/itens/machados_de_uma_mao.png)

![manoplas](img/itens/manoplas.png)

![martelos de duas maos](img/itens/martelos_de_duas_maos.png)

![pergaminhos](img/itens/pergaminhos.png)

![robes](img/itens/robes.png)

![sabatons](img/itens/sabatons.png)

![sheltoms](img/itens/sheltoms.png)

![tiaras](img/itens/tiaras.png)

### Equipamento de cada classe (no personagem)

![armaduras atalanta man](img/armaduras/atalanta_man.jpg)

![armaduras atalanta woman](img/armaduras/atalanta_woman.jpg)

![armaduras bladerunner man](img/armaduras/bladerunner_man.jpg)

![armaduras bladerunner woman](img/armaduras/bladerunner_woman.jpg)

![armaduras fighter man](img/armaduras/fighter_man.jpg)

![armaduras fighter woman](img/armaduras/fighter_woman.jpg)

![armaduras knight man](img/armaduras/knight_man.jpg)

![armaduras knight woman](img/armaduras/knight_woman.jpg)

![armaduras magician man](img/armaduras/magician_man.jpg)

![armaduras magician woman](img/armaduras/magician_woman.jpg)

![armaduras mechanician man](img/armaduras/mechanician_man.jpg)

![armaduras mechanician woman](img/armaduras/mechanician_woman.jpg)

![armaduras priest man](img/armaduras/priest_man.jpg)

![armaduras priest woman](img/armaduras/priest_woman.jpg)

![armaduras ranger man](img/armaduras/ranger_man.jpg)

![armaduras ranger woman](img/armaduras/ranger_woman.jpg)

![armas atalanta man](img/armas/atalanta_man.jpg)

![armas atalanta woman](img/armas/atalanta_woman.jpg)

![armas bladerunner man](img/armas/bladerunner_man.jpg)

![armas bladerunner woman](img/armas/bladerunner_woman.jpg)

![armas fighter man](img/armas/fighter_man.jpg)

![armas fighter woman](img/armas/fighter_woman.jpg)

![armas knight man](img/armas/knight_man.jpg)

![armas knight woman](img/armas/knight_woman.jpg)

![armas magician man](img/armas/magician_man.jpg)

![armas magician woman](img/armas/magician_woman.jpg)

![armas mechanician man](img/armas/mechanician_man.jpg)

![armas mechanician woman](img/armas/mechanician_woman.jpg)

![armas priest man](img/armas/priest_man.jpg)

![armas priest woman](img/armas/priest_woman.jpg)

![armas ranger man](img/armas/ranger_man.jpg)

![armas ranger woman](img/armas/ranger_woman.jpg)

## Missões

🟦 ORIGINAL 178 missões de 2008 com textos traduzidos, quadro do NPC, diário (L), rastreador, ! e ? nos NPCs. 🟧 NOSSO regras das missões (o servidor não existe), 9 missões de coleta da Rachel e o exame da 1ª evolução para Knight, Mechanician e Atalanta.

| Id | Missão | Nível | Classe | Quem dá | EXP | Ouro | Origem |
|---|---|---|---|---|---|---|---|
| 10010 | Aula de Fighter | 0 | Fighter | Nia | 20 | 20 | 🟦 ORIGINAL |
| 10020 | Aula de Blade Runner | 0 | Blade Runner | Nia | 20 | 20 | 🟦 ORIGINAL |
| 10030 | Aula de Ranger | 0 | Ranger | Nia | 20 | 20 | 🟦 ORIGINAL |
| 10040 | Aula de Magician | 0 | Magician | Nia | 20 | 20 | 🟦 ORIGINAL |
| 10050 | Aula de Priest | 0 | Priest | Nia | 20 | 20 | 🟦 ORIGINAL |
| 10060 | Como lutar | 0 | todas | Nia | 20 | 20 | 🟦 ORIGINAL |
| 10070 | Como usar skills | 0 | todas | Nia | 20 | 20 | 🟦 ORIGINAL |
| 10080 | O teste de Nia | 0 | todas | Nia | 45 | 75 | 🟦 ORIGINAL |
| 10090 | Certificado de treinamento | 0 | todas | Nia | 20 | 40 | 🟦 ORIGINAL |
| 10100 | Conserto da armadura | 0 | todas | Reynold | 20 | 40 | 🟦 ORIGINAL |
| 10110 | Mensagem urgente | 0 | Fighter | Reynold | 20 | 40 | 🟦 ORIGINAL |
| 10120 | Mensagem urgente | 0 | Blade Runner | Reynold | 20 | 40 | 🟦 ORIGINAL |
| 10130 | Mensagem urgente | 0 | Ranger | Reynold | 20 | 40 | 🟦 ORIGINAL |
| 10140 | Mensagem urgente | 0 | Magician | Reynold | 20 | 40 | 🟦 ORIGINAL |
| 10150 | Mensagem urgente | 0 | Priest | Reynold | 20 | 40 | 🟦 ORIGINAL |
| 10160 | Para a Ilha dos Espíritos… | 0 | Fighter | Kirion | 20 | 40 | 🟦 ORIGINAL |
| 10170 | Para a Ilha dos Espíritos… | 0 | Blade Runner | Schieren | 20 | 40 | 🟦 ORIGINAL |
| 10180 | Para a Ilha dos Espíritos… | 0 | Ranger | Ashanti | 20 | 40 | 🟦 ORIGINAL |
| 10190 | Para a Ilha dos Espíritos… | 0 | Magician | Zicrion | 20 | 40 | 🟦 ORIGINAL |
| 10200 | Para a Ilha dos Espíritos… | 0 | Priest | Flora | 20 | 40 | 🟦 ORIGINAL |
| 10210 | Aprender skills de Fighter | 0 | Fighter | Kirion | 20 | 20 | 🟦 ORIGINAL |
| 10220 | Aprender skills de Blade Runner | 0 | Blade Runner | Schieren | 20 | 20 | 🟦 ORIGINAL |
| 10230 | Aprender skills de Ranger | 0 | Ranger | Ashanti | 20 | 20 | 🟦 ORIGINAL |
| 10240 | Aprender skills de Magician | 0 | Magician | Zicrion | 20 | 20 | 🟦 ORIGINAL |
| 10250 | Aprender skills de Priest | 0 | Priest | Flora | 20 | 20 | 🟦 ORIGINAL |
| 10260 | Um trabalho por Mioden | 0 | todas | Bilopher | 20 | 40 | 🟦 ORIGINAL |
| 10270 | A dor de quem perdeu o amor | 0 | todas | Marlene | 20 | 20 | 🟦 ORIGINAL |
| 10280 | Amor não correspondido | 0 | todas | Marlene | 20 | 40 | 🟦 ORIGINAL |
| 10290 | O que é preciso para se declarar.. | 0 | todas | Ben | 20 | 40 | 🟦 ORIGINAL |
| 10300 | Entrega do buquê | 0 | todas | Louise | 100 | 40 | 🟦 ORIGINAL |
| 10310 | Encontrar Lionel | 0 | Fighter | Kirion | 5 | 1 | 🟦 ORIGINAL |
| 10320 | Encontrar Lionel | 0 | Blade Runner | Schieren | 5 | 1 | 🟦 ORIGINAL |
| 10330 | Encontrar Lionel | 0 | Ranger | Ashanti | 5 | 1 | 🟦 ORIGINAL |
| 10340 | Encontrar Lionel | 0 | Magician | Zicrion | 5 | 1 | 🟦 ORIGINAL |
| 10350 | Encontrar Lionel | 0 | Priest | Flora | 5 | 1 | 🟦 ORIGINAL |
| 10360 | A amizade dos homens do mar | 0 | todas | Lionel | 60 | 50 | 🟦 ORIGINAL |
| 10370 | A técnica que os espíritos deixaram | 0 | todas | Bilopher | 30 | 40 | 🟦 ORIGINAL |
| 10380 | O ajudante Ryan desapareceu | 0 | todas | Christopher | 30 | 40 | 🟦 ORIGINAL |
| 10390 | A amiga de infância de Ryan | 0 | todas | Lionel | 150 | 100 | 🟦 ORIGINAL |
| 10400 | O paradeiro de Ryan | 0 | todas | Celine | 150 | 100 | 🟦 ORIGINAL |
| 10410 | Ryan foi para a Ilha dos Espíritos Malignos | 0 | todas | Thomas | 210 | 140 | 🟦 ORIGINAL |
| 10420 | A lição de Ryan | 0 | todas | Santos | 210 | 140 | 🟦 ORIGINAL |
| 10430 | A carta de Ryan | 0 | todas | Corpo de Ryan | 210 | 140 | 🟦 ORIGINAL |
| 10440 | Os guardas da Ilha dos Espíritos | 0 | todas | Spankle | 150 | 100 | 🟦 ORIGINAL |
| 10450 | Coleta de tinta | 0 | todas | Celine | 160 | 88 | 🟦 ORIGINAL |
| 10460 | A especialidade da Ilha dos Espíritos | 0 | todas | Celine | 150 | 100 | 🟦 ORIGINAL |
| 10470 | O botânico Elders | 0 | todas | Patricia | 150 | 100 | 🟦 ORIGINAL |
| 10480 | Os que bagunçam o caminho | 0 | todas | Gerald | 735 | 915 | 🟦 ORIGINAL |
| 10500 | O capitão da guarda da Ilha dos Espíritos, Schatten Yager | 0 | todas | Gerald | 150 | 100 | 🟦 ORIGINAL |
| 10520 | Materiais para a pesquisa | 0 | todas | Irene | 12814 | 10242 | 🟦 ORIGINAL |
| 10530 | Uma coisa lamentável | 0 | todas | Irene | 526 | 433 | 🟦 ORIGINAL |
| 10540 | Derrotar os lobos | 0 | todas | Rangi | 4704 | 4392 | 🟦 ORIGINAL |
| 10550 | O líder dos lobos (grupo) | 0 | todas | Rangi | 217 | 226 | 🟦 ORIGINAL |
| 10570 | Uma encomenda difícil | 0 | todas | Jessica | 13980 | 15000 | 🟦 ORIGINAL |
| 10580 | Gente esperando a mercadoria | 0 | todas | Jessica | 4660 | 5000 | 🟦 ORIGINAL |
| 10620 | Derrotar os Gorilas Ferozes | 0 | todas | Rangi | 4824 | 4632 | 🟦 ORIGINAL |
| 10630 | O chamado do capitão Schatten Yager | 0 | todas | Rangi | 2200 | 1500 | 🟦 ORIGINAL |
| 10640 | Reconhecimento | 0 | todas | Schatten Yager | 10176 | 10272 | 🟦 ORIGINAL |
| 10650 | Mais do que eu pensava.. | 0 | todas | Schatten Yager | 800 | 10000 | 🟦 ORIGINAL |
| 10660 | O herói da Ilha dos Espíritos (grupo) | 0 | todas | Schatten Yager | 800 | 10000 | 🟦 ORIGINAL |
| 10670 | Material para armas | 0 | todas | Jessica | 11760 | 10980 | 🟦 ORIGINAL |
| 10680 | O animal sagrado | 0 | todas | Jessica | 12060 | 11580 | 🟦 ORIGINAL |
| 10700 | Entrega do material de pesquisa | 0 | todas | Elders | 150 | 100 | 🟦 ORIGINAL |
| 10710 | Para a Floresta Canção do Vento.. | 0 | todas | Irene | 300 | 200 | 🟦 ORIGINAL |
| 10740 | Arranjar rochas | 0 | todas | Santos | 4178 | 3642 | 🟦 ORIGINAL |
| 10750 | Uma encomenda de uso desconhecido | 0 | todas | Santos | 7457 | 5685 | 🟦 ORIGINAL |
| 10760 | Uma encomenda de uso desconhecido (2) | 0 | todas | Santos | 8800 | 6228 | 🟦 ORIGINAL |
| 10770 | Coleta de sumo de cogumelo | 0 | todas | Kapur | 5028 | 3328 | 🟦 ORIGINAL |
| 10780 | A influência do mundo dos demônios | 0 | todas | Kapur | 100 | 200 | 🟦 ORIGINAL |
| 10790 | Material de purificação | 0 | todas | Kapur | 100 | 200 | 🟦 ORIGINAL |
| 10810 | Proteção da Ilha dos Espíritos Malignos (2) | 0 | todas | Kinski | 3336 | 2248 | 🟦 ORIGINAL |
| 10820 | Outra força | 0 | todas | Kinski | 3480 | 2368 | 🟦 ORIGINAL |
| 10830 | Criar a melhor armadura | 0 | todas | Gessel | 6771 | 4700 | 🟦 ORIGINAL |
| 10840 | Um material especial | 0 | todas | Gessel | 2121 | 1474 | 🟦 ORIGINAL |
| 10850 | Mau pressentimento | 0 | todas | Gessel | 100 | 200 | 🟦 ORIGINAL |
| 10860 | A grande estudiosa Irene | 0 | todas | Dirt | 150 | 250 | 🟦 ORIGINAL |
| 10870 | Livrar-se do objeto sinistro | 0 | todas | Irene | 150 | 250 | 🟦 ORIGINAL |
| 10900 | Derrotar a Presa Negra (grupo) | 0 | todas | Dirt | 474 | 329 | 🟦 ORIGINAL |
| 10920 | Amostra de Marid | 0 | todas | Carlos | 15480 | 11280 | 🟦 ORIGINAL |
| 10950 | A ameaça que resta | 0 | todas | Santos | 100 | 200 | 🟦 ORIGINAL |
| 10960 | A ameaça que resta (2) | 0 | todas | Kinski | 200 | 5010 | 🟦 ORIGINAL |
| 11020 | Proteja Mioden (3) | 0 | todas | Bart | 6744 | 4548 | 🟦 ORIGINAL |
| 11030 | O amor não correspondido do guarda | 0 | todas | Bart | 1000 | 670 | 🟦 ORIGINAL |
| 11040 | Presente de relíquia | 0 | todas | Ruínas do cemitério | 1000 | 670 | 🟦 ORIGINAL |
| 11050 | Um amor não correspondido feliz | 0 | todas | Irene | 1000 | 670 | 🟦 ORIGINAL |
| 11070 | A marmita do guarda | 0 | todas | Oliver | 300 | 200 | 🟦 ORIGINAL |
| 11080 | Entrega da marmita | 0 | todas | Louise | 300 | 200 | 🟦 ORIGINAL |
| 11100 | Ingrediente da poção | 0 | todas | Louise | 38700 | 28200 | 🟦 ORIGINAL |
| 11110 | Teste da poção | 0 | todas | Louise | 300 | 200 | 🟦 ORIGINAL |
| 11130 | Derrotar os Goblins-urso | 0 | todas | Nell | 5376 | 3616 | 🟦 ORIGINAL |
| 11150 | A escavação atrasada | 0 | todas | Rapaport | 1360 | 1136 | 🟦 ORIGINAL |
| 11160 | Outro problema | 0 | todas | Rapaport | 4368 | 3816 | 🟦 ORIGINAL |
| 11180 | O que falta fazer | 0 | todas | Rapaport | 1000 | 675 | 🟦 ORIGINAL |
| 11190 | O capitão da guarda Reynold | 0 | todas | Lopanov | 50 | 100 | 🟦 ORIGINAL |
| 11200 | Líder Corrupto (grupo) | 0 | todas | Reynold | 500 | 15000 | 🟦 ORIGINAL |
| 11210 | O Porto Esquecido | 0 | todas | Bart | 6288 | 4640 | 🟦 ORIGINAL |
| 11230 | Para repor o dinheiro perdido.. | 0 | todas | Olga | 10800 | 9360 | 🟦 ORIGINAL |
| 11270 | Devolver o diário | 0 | todas | Carroça | 100 | 300 | 🟦 ORIGINAL |
| 11290 | O guarda do cemitério (2) | 0 | todas | Blier | 400 | 5000 | 🟦 ORIGINAL |
| 11310 | Para a Floresta Canção do Crepúsculo | 0 | todas | Ben | 300 | 100 | 🟦 ORIGINAL |
| 11330 | Encontrar Tyrone | 0 | todas | Albert | 300 | 100 | 🟦 ORIGINAL |
| 11340 | Encontrar a chave do tesouro | 0 | todas | Tyrone | 13500 | 8000 | 🟦 ORIGINAL |
| 11360 | O demônio com orelhas de coelho | 0 | todas | Tom | 8460 | 5040 | 🟦 ORIGINAL |
| 11380 | A preocupação do capitão Spankle | 0 | todas | Irene | 800 | 400 | 🟦 ORIGINAL |
| 11400 | O macaco que joga pedras | 0 | todas | Lynette | 3792 | 3120 | 🟦 ORIGINAL |
| 11410 | Tigre que é tigre.. | 0 | todas | Lynette | 3912 | 3264 | 🟦 ORIGINAL |
| 11420 | Um vovô divertido.. | 0 | todas | Lynette | 1000 | 500 | 🟦 ORIGINAL |
| 11430 | Chamado de Mioden | 0 | todas | Moritz | 675 | 450 | 🟦 ORIGINAL |
| 11440 | Mandar notícias | 0 | todas | Olga | 1500 | 1000 | 🟦 ORIGINAL |
| 11450 | Uma namorada solitária | 0 | todas | Sierra | 1500 | 1000 | 🟦 ORIGINAL |
| 11460 | O paradeiro do arquiteto | 0 | todas | Moritz | 1500 | 1000 | 🟦 ORIGINAL |
| 11480 | Um material de construção especial (2) | 0 | todas | Richard | 11460 | 7380 | 🟦 ORIGINAL |
| 11490 | Material para a decoração | 0 | todas | Richard | 11760 | 7620 | 🟦 ORIGINAL |
| 11500 | O arquiteto teimoso | 0 | todas | Richard | 1500 | 1000 | 🟦 ORIGINAL |
| 11510 | Se contar a verdade.. | 0 | todas | Moritz | 1500 | 1000 | 🟦 ORIGINAL |
| 11520 | Agora.. a Associação dos Amigos dos Animais? | 0 | todas | Nia | 4704 | 3048 | 🟦 ORIGINAL |
| 11530 | Mesmo sem vontade.. | 0 | todas | Nia | 1500 | 1000 | 🟦 ORIGINAL |
| 11540 | Coleta de escamas de Marid Bruxo | 0 | todas | Elders | 9040 | 9520 | 🟦 ORIGINAL |
| 11550 | A missão do capitão | 0 | todas | Elders | 100 | 100 | 🟦 ORIGINAL |
| 11560 | A Vila Esquecida | 0 | todas | Schatten Yager | 1200 | 960 | 🟦 ORIGINAL |
| 11570 | O segredo da encomenda estranha | 0 | todas | Santos | 210 | 140 | 🟦 ORIGINAL |
| 11580 | Entrega de mercadoria | 0 | todas | Dashima | 300 | 200 | 🟦 ORIGINAL |
| 11590 | Proteja Mioden (2) | 0 | todas | Bart | 1920 | 1320 | 🟦 ORIGINAL |
| 11610 | Comida de gato | 0 | todas | Gaduel | 300 | 200 | 🟦 ORIGINAL |
| 11620 | Os peixes na barriga | 0 | todas | Gaduel | 84800 | 85600 | 🟦 ORIGINAL |
| 11630 | Decomposição de itens | 0 | todas | Lumian | 20 | 20 | 🟦 ORIGINAL |
| 11640 | Criação de itens | 0 | todas | Dashima | 20 | 20 | 🟦 ORIGINAL |
| 11650 | Sobre os abates seguidos.. | 0 | todas | Lynette | 150 | 100 | 🟦 ORIGINAL |
| 11660 | Sobre a barra de combate.. | 0 | todas | Lia | 150 | 100 | 🟦 ORIGINAL |
| 11670 | Usar uma skill de barra de combate | 0 | todas | Lia | 150 | 100 | 🟦 ORIGINAL |
| 11680 | O fragmento da esfera da memória | 0 | todas | Coco | 150 | 100 | 🟦 ORIGINAL |
| 11690 | Pergaminho de transformação | 0 | todas | Coco | 150 | 100 | 🟦 ORIGINAL |
| 11700 | Registrar um inimigo | 0 | todas | October | 150 | 100 | 🟦 ORIGINAL |
| 11710 | Um duelo justo | 0 | todas | Zipper | 150 | 100 | 🟦 ORIGINAL |
| 11720 | Acender uma fogueira | 0 | todas | Flavor | 300 | 300 | 🟦 ORIGINAL |
| 10490 | Coleta de antenas de Devorador de Madeira | 2 | todas | Gerald | 1500 | 1260 | 🟦 ORIGINAL |
| 10720 | O irmão de Dorothy | 3 | todas | Dorothy | 100 | 200 | 🟦 ORIGINAL |
| 10730 | Um lugar perigoso | 3 | todas | Santos | 2920 | 2870 | 🟦 ORIGINAL |
| 10510 | Plantas mutantes | 4 | todas | Elders | 4000 | 3200 | 🟦 ORIGINAL |
| 19010 | Correspondência extraviada | 4 | todas | Rachel | 95 | 160 | 🟧 NOSSO |
| 11010 | Proteja Mioden | 6 | todas | Bart | 1620 | 1200 | 🟦 ORIGINAL |
| 11060 | A marmita perdida | 7 | todas | Oliver | 9600 | 6600 | 🟦 ORIGINAL |
| 11090 | Uma nova poção | 8 | todas | Louise | 9166 | 6083 | 🟦 ORIGINAL |
| 11120 | As Catacumbas | 8 | todas | Oliver | 300 | 200 | 🟦 ORIGINAL |
| 11600 | O caminho para a praia | 8 | todas | Gaduel | 2784 | 1920 | 🟦 ORIGINAL |
| 10800 | Proteção da Ilha dos Espíritos Malignos | 10 | todas | Kinski | 3160 | 2096 | 🟦 ORIGINAL |
| 11320 | A vila devastada | 11 | todas | Albert | 6192 | 3648 | 🟦 ORIGINAL |
| 11350 | Investigação sobre a tribo Dune | 11 | todas | Tom | 7740 | 4560 | 🟦 ORIGINAL |
| 19020 | Ladrões da floresta | 11 | todas | Rachel | 530 | 440 | 🟧 NOSSO |
| 10890 | Estudiosos estão em toda parte | 13 | todas | Dirt | 651 | 442 | 🟦 ORIGINAL |
| 10910 | A bolsa do assistente | 13 | todas | Carlos | 1520 | 1033 | 🟦 ORIGINAL |
| 11370 | Derrotar os Bunnyrobos | 13 | todas | Moritz | 3384 | 2016 | 🟦 ORIGINAL |
| 11240 | Entrega de mercadoria | 14 | todas | Elda | 100 | 300 | 🟦 ORIGINAL |
| 11390 | O monstro com cara de cogumelo | 14 | todas | Lynette | 7176 | 5736 | 🟦 ORIGINAL |
| 19030 | Ordens dos Marid | 14 | todas | Rachel | 799 | 560 | 🟧 NOSSO |
| 10930 | Estado de alerta | 16 | todas | Kinski | 8208 | 5728 | 🟦 ORIGINAL |
| 10940 | Estado de alerta (2) | 16 | todas | Kinski | 8496 | 6032 | 🟦 ORIGINAL |
| 11250 | Os encrenqueiros das ruínas | 16 | todas | Donald | 9864 | 10454 | 🟦 ORIGINAL |
| 11260 | O diário perdido | 16 | todas | Swell | 100 | 300 | 🟦 ORIGINAL |
| 10590 | A loja dos assassinos | 17 | todas | Rachel | 100 | 60 | 🟦 ORIGINAL |
| 10600 | Sobre PK.. | 17 | todas | Jessica | 50 | 50 | 🟦 ORIGINAL |
| 10610 | A terra fria do norte | 17 | todas | Tarko | 6985 | 5828 | 🟦 ORIGINAL |
| 10880 | Canção de amor da Floresta Canção do Vento | 17 | todas | Irene | 1000 | 670 | 🟦 ORIGINAL |
| 11170 | Um presente especial | 17 | todas | Grigorel | 2282 | 1904 | 🟦 ORIGINAL |
| 11220 | A bolsa perdida | 17 | todas | Olga | 566 | 473 | 🟦 ORIGINAL |
| 11140 | Verificação no local | 18 | todas | Lopanov | 1000 | 670 | 🟦 ORIGINAL |
| 11280 | O guarda do cemitério | 18 | todas | Blier | 2720 | 2272 | 🟦 ORIGINAL |
| 11300 | O que a equipe de escavação deixou | 18 | todas | Blier | 100 | 300 | 🟦 ORIGINAL |
| 19040 | O olhar dos mortos | 20 | todas | Rachel | 1465 | 800 | 🟧 NOSSO |
| 20010 | Exame de promoção de Fighter | 20 | Fighter | Kirion | 4248 | 3016 | 🟦 ORIGINAL |
| 20020 | Mercenary!! | 20 | Fighter | Kirion | 540 | 5000 | 🟦 ORIGINAL |
| 20030 | Exame de promoção de Blade Runner | 20 | Blade Runner | Schieren | 4104 | 2864 | 🟦 ORIGINAL |
| 20040 | Slasher!! | 20 | Blade Runner | Schieren | 540 | 5000 | 🟦 ORIGINAL |
| 20050 | Exame de promoção de Ranger | 20 | Ranger | Ashanti | 4104 | 2864 | 🟦 ORIGINAL |
| 20060 | Bard!! | 20 | Ranger | Ashanti | 540 | 5000 | 🟦 ORIGINAL |
| 20070 | Exame de promoção de Magician | 20 | Magician | Zicrion | 4248 | 3016 | 🟦 ORIGINAL |
| 20080 | Mage!! | 20 | Magician | Zicrion | 540 | 5000 | 🟦 ORIGINAL |
| 20090 | Exame de promoção de Priest | 20 | Priest | Flora | 8352 | 5880 | 🟦 ORIGINAL |
| 20100 | High Priest!! | 20 | Priest | Flora | 540 | 5000 | 🟦 ORIGINAL |
| 11470 | Um material de construção especial | 21 | todas | Richard | 11160 | 7140 | 🟦 ORIGINAL |
| 10560 | Mercadorias para vender na cidade | 22 | todas | Rachel | 2000 | 1500 | 🟦 ORIGINAL |
| 19050 | Essência e saber | 23 | todas | Rachel | 1858 | 920 | 🟧 NOSSO |
| 10690 | Pesquisa sobre os demônios | 25 | todas | Elders | 9085 | 9171 | 🟦 ORIGINAL |
| 19060 | Travessuras dos Gremlins | 31 | todas | Rachel | 3087 | 1240 | 🟧 NOSSO |
| 19070 | Segredos dos Mimesis | 33 | todas | Rachel | 3433 | 1320 | 🟧 NOSSO |
| 19080 | Troféus selvagens | 34 | todas | Rachel | 3612 | 1360 | 🟧 NOSSO |
| 19090 | O pântano | 37 | todas | Rachel | 4170 | 1480 | 🟧 NOSSO |

## Sistemas

| Sistema | Arte/dados | Regras | Detalhe |
|---|---|---|---|
| Combate e skills | 🟦 ORIGINAL | 🟧 NOSSO | animações, efeitos e tabelas de skill do cliente; fórmulas de acerto, dano, crítico, bloqueio e alcance recriadas (docs/FORMULAS.md) |
| Barra de combate (lâmpadas) | 🟦 ORIGINAL | 🟧 NOSSO | interface e skills de barra de 2008; quanto enche e o que cada lâmpada faz |
| Evolução de classe | 🟦 ORIGINAL | 🟧 NOSSO | níveis 20/40/60/80 e exame da tabela Promotion; exame para as classes que não tinham |
| Refino (+1 a +11) | 🟦 ORIGINAL | 🟧 NOSSO | Intensify e IntensifyMaterail, janela e brilho de 2008; chance, custo e falha (perde 1 nível) |
| Gemas de refino | 🟪 MISTO | 🟧 NOSSO | ícones de 2008 sem item; aumentar chance / não perder nível |
| Raridades (comum a lendário) | — | 🟧 NOSSO | qualidade 0–99%, efeitos lendários, brilho no chão |
| Desgaste e conserto | 🟦 ORIGINAL | 🟧 NOSSO | durabilidade da tabela Item; ritmo do desgaste e preço |
| Conjuntos (SetItem) | 🟦 ORIGINAL | 🟧 NOSSO | 4 conjuntos com bônus por peças |
| Coleta e criação | 🟦 ORIGINAL | 🟧 NOSSO | 241 receitas (Crafting), pontos de coleta, janela de 2008; o que decompor devolve |
| Comidas, chás e sopas | 🟦 ORIGINAL | 🟧 NOSSO | itens de 2008; efeito de 10 min |
| Elixires, pergaminhos de EXP/ouro, cristais de invocação | 🟪 MISTO | 🟧 NOSSO | arte de 2008 sem item → itens funcionais |
| Memória de teleporte (V) | 🟦 ORIGINAL | 🟧 NOSSO | janela INTER_WARP_MEMORY_WINDOW e item Viagem da Memória; 3 a 9 lugares, expansão |
| Memorizar monstro + Transformação | 🟦 ORIGINAL | 🟧 NOSSO | aba INTER_DISGUISE, Orbe da Memória, Pergaminho de Transformação; monstros iguais não atacam, 10 min |
| Pet Control (mascote) | 🟦 ORIGINAL | 🟧 NOSSO | skill marcada "a implementar" no cliente; o monstro memorizado vira mascote |
| Basic Combination | 🟦 ORIGINAL | 🟧 NOSSO | skill "a implementar"; 19 receitas (3 iguais → 1 melhor) |
| Duelo e pontos PK | 🟦 ORIGINAL | 🟧 NOSSO | janelas INTER_PVP/INTER_PK; tempo, rodadas, aposta, treino, campo; 10 pontos = Orbe da Vida |
| Online (grupo, troca, clã, amigos, chat) | 🟦 ORIGINAL | 🟧 NOSSO | janelas de 2008 e tabela de EXP do grupo; servidor inteiro nosso |
| Conselheiro | 🟦 ORIGINAL | 🟧 NOSSO | 26 dicas da tabela Advise |
| Monstros falando | 🟦 ORIGINAL | 🟧 NOSSO | 572 falas da tabela Speech, balões |
| Zonas de nível alto, elites, chefes | — | 🟧 NOSSO | do 40 ao 100 |
| Modo GM | — | 🟧 NOSSO | /gm, CTRL corre 4×, ' voa, /taxaexp e ~40 comandos (docs/COMANDOS_GM.md) |
| Pulo, 2ª barra de atalhos, troca de arma (Y), teclas configuráveis | — | 🟧 NOSSO |  |

![Memória de teleporte](img/sistemas/memory_1_teleporte.jpg)

![Aba de transformação](img/sistemas/memory_2_aba_transformacao.jpg)

![Transformado](img/sistemas/memory_3_transformado.jpg)

![Mascote](img/sistemas/memory_4_mascote.jpg)

![Combinação](img/sistemas/memory_5_combinacao.jpg)

![Pedido de duelo](img/sistemas/memory_6_pedido_duelo.jpg)

![Resposta ao duelo](img/sistemas/memory_7_resposta_duelo.jpg)

![Orbe da Vida](img/sistemas/memory_8_orbe_da_vida.jpg)

### Combinação (Basic Combination)

| Receita | Nível da skill |
|---|---|
| 3 × Fragmento do Orbe da Memória → Orbe da Memória | 1 |
| 3 × Poção de HP (inferior) → Poção de HP (média) | 1 |
| 3 × Poção de MP (inferior) → Poção de MP (média) | 1 |
| 3 × Poção de HP Refinada (inferior) → Poção de HP Refinada (média) | 2 |
| 3 × Poção de MP Refinada (inferior) → Poção de MP Refinada (média) | 2 |
| 3 × Poção de HP (média) → Poção de HP (superior) | 3 |
| 3 × Poção de MP (média) → Poção de MP (superior) | 3 |
| 3 × Poção de HP Refinada (média) → Poção de HP Refinada (superior) | 4 |
| 3 × Poção de MP Refinada (média) → Poção de MP Refinada (superior) | 4 |
| 3 × Poção de Velocidade (inferior) → Poção de Velocidade (média) | 5 |
| 3 × Poção de Velocidade (média) → Poção de Velocidade (superior) | 6 |
| 3 × Poção de Assalto (inferior) → Poção de Assalto (média) | 5 |
| 3 × Poção de Assalto (média) → Poção de Assalto (superior) | 6 |
| 3 × Poção Coração de Leão (inferior) → Poção Coração de Leão (média) | 5 |
| 3 × Poção Coração de Leão (média) → Poção Coração de Leão (superior) | 6 |
| 3 × Poção Pele de Pedra (inferior) → Poção Pele de Pedra (média) | 5 |
| 3 × Poção Pele de Pedra (média) → Poção Pele de Pedra (superior) | 6 |
| 3 × Orbe da Vida Quebrado → Orbe da Vida | 8 |
| 5 × Orbe da Memória → Orbe da Memória Superior | 10 |

### Criação (Artesão)

| Grupo | Receitas |
|---|---|
| equipment | 202 |
| decompose | 3 |
| elements | 6 |
| materials | 19 |
| cooking | 11 |

## Visual

| O quê | Origem | Detalhe |
|---|---|---|
| Modelos, texturas, animações, efeitos, céu, terreno | 🟦 ORIGINAL | convertidos de .nif/.kf/.DDS para glTF |
| Cor da armadura por classe | 🟧 NOSSO | shaders/armor_class.gdshader + data/class_colors.json (as 8 classes), cruz no peito da última armadura do Knight |
| Peças de classe | 🟧 NOSSO | capa do Knight, véus da Priest, máscaras/casaco do Blade Runner, núcleo e gerador do Mechanician |
| Visual próprio por nível alto | 🟧 NOSSO | cada degrau do 40 ao 100 com modelo e ícone diferentes |
| Grama viva, luzes à noite, clima, dia e noite | 🟧 NOSSO |  |
| Dano flutuante, golpe recebido em vermelho | 🟧 NOSSO |  |

### Antes e depois das armaduras

Em cima, cada armadura como vem no cliente (🟦 ORIGINAL: textura original, sem cor de classe, sem peças de classe, sem o tom do nível); embaixo, a versão final do projeto (🟧 NOSSO). Do nível 40 em diante o modelo de cada degrau já é a escolha nossa (o cliente só tinha cópias do nível 39), então o "antes" ali mostra a textura sem retoque desse modelo.

![antes e depois atalanta man](img/antes_depois/atalanta_man.jpg)

![antes e depois atalanta woman](img/antes_depois/atalanta_woman.jpg)

![antes e depois bladerunner man](img/antes_depois/bladerunner_man.jpg)

![antes e depois bladerunner woman](img/antes_depois/bladerunner_woman.jpg)

![antes e depois fighter man](img/antes_depois/fighter_man.jpg)

![antes e depois fighter woman](img/antes_depois/fighter_woman.jpg)

![antes e depois knight man](img/antes_depois/knight_man.jpg)

![antes e depois knight woman](img/antes_depois/knight_woman.jpg)

![antes e depois magician man](img/antes_depois/magician_man.jpg)

![antes e depois magician woman](img/antes_depois/magician_woman.jpg)

![antes e depois mechanician man](img/antes_depois/mechanician_man.jpg)

![antes e depois mechanician woman](img/antes_depois/mechanician_woman.jpg)

![antes e depois priest man](img/antes_depois/priest_man.jpg)

![antes e depois priest woman](img/antes_depois/priest_woman.jpg)

![antes e depois ranger man](img/antes_depois/ranger_man.jpg)

![antes e depois ranger woman](img/antes_depois/ranger_woman.jpg)

### Skills em movimento

Todas as skills ativas de cada classe no último estágio (🟦 ORIGINAL animação e efeito do cliente; 🟧 NOSSO o efeito da barra de combate e as skills de 2007 nas classes de 2008).

#### 9. Brilho do refino

![Espada +3 — efeito 42510103](img/gifs/rf_1111208_03.gif)

![Espada +7 — efeito 42510107](img/gifs/rf_1111208_07.gif)

![Espada +11 — efeito 42510111](img/gifs/rf_1111208_11.gif)

![Machado e maça de uma mão +3 — efeito 42510503](img/gifs/rf_1112208_03.gif)

![Machado e maça de uma mão +7 — efeito 42510507](img/gifs/rf_1112208_07.gif)

![Machado e maça de uma mão +11 — efeito 42510511](img/gifs/rf_1112208_11.gif)

![Espadão (e foice, lança) +3 — efeito 42510203](img/gifs/rf_1121208_03.gif)

![Espadão (e foice, lança) +7 — efeito 42510207](img/gifs/rf_1121208_07.gif)

![Espadão (e foice, lança) +11 — efeito 42510211](img/gifs/rf_1121208_11.gif)

![Duas mãos e cajado +3 — efeito 42510603](img/gifs/rf_1122208_03.gif)

![Duas mãos e cajado +7 — efeito 42510607](img/gifs/rf_1122208_07.gif)

![Duas mãos e cajado +11 — efeito 42510611](img/gifs/rf_1122208_11.gif)

![Arco +3 — efeito 42510903](img/gifs/rf_1142208_03.gif)

![Arco +7 — efeito 42510907](img/gifs/rf_1142208_07.gif)

![Arco +11 — efeito 42510911](img/gifs/rf_1142208_11.gif)

#### 1. Fighter

![Smash — 1º estágio (2008)](img/gifs/sk_1_10200.gif)

![Double Crash — 1º estágio (2008)](img/gifs/sk_1_10201.gif)

![Stun Mace — 1º estágio (2008)](img/gifs/sk_1_10202.gif)

![Bloody Shock — 1º estágio (2008)](img/gifs/sk_1_10203.gif)

![Solid Armor — 1º estágio (2008)](img/gifs/sk_1_10204.gif)

![Body Check — 2º estágio (2008)](img/gifs/sk_1_10205.gif)

![Triple Slash — 2º estágio (2008)](img/gifs/sk_1_10206.gif)

![Battle Cry — 2º estágio (2008)](img/gifs/sk_1_10207.gif)

![Encouragement — 2º estágio (2008)](img/gifs/sk_1_10208.gif)

![Rage Burn — 2º estágio (2008)](img/gifs/sk_1_10209.gif)

![Berserk — 3º estágio (2007, mestre)](img/gifs/sk_1_131.gif)

![Raving — 3º estágio (2007, mestre)](img/gifs/sk_1_132.gif)

![Blood Rage — 3º estágio (2007, mestre)](img/gifs/sk_1_133.gif)

![Scare — 3º estágio (2007, mestre)](img/gifs/sk_1_134.gif)

![Sand Splash — 4º estágio (2007, mestre)](img/gifs/sk_1_141.gif)

![Shock — 4º estágio (2007, mestre)](img/gifs/sk_1_142.gif)

![Crash Armor — 4º estágio (2007, mestre)](img/gifs/sk_1_143.gif)

![Crash Weapon — 4º estágio (2007, mestre)](img/gifs/sk_1_144.gif)

![Giant Swing — 5º estágio (2007, mestre)](img/gifs/sk_1_151.gif)

![Dread Power — 5º estágio (2007, mestre)](img/gifs/sk_1_152.gif)

![Massacre — 5º estágio (2007, mestre)](img/gifs/sk_1_153.gif)

#### 2. Mechanician

![Break — 1º estágio (2007, mestre)](img/gifs/sk_2_211.gif)

![Guard Form — 1º estágio (2007, mestre)](img/gifs/sk_2_212.gif)

![Grenade — 1º estágio (2007, mestre)](img/gifs/sk_2_213.gif)

![Flash — 2º estágio (2007, mestre)](img/gifs/sk_2_221.gif)

![Shield Punch — 2º estágio (2007, mestre)](img/gifs/sk_2_222.gif)

![Physical Armor — 2º estágio (2007, mestre)](img/gifs/sk_2_223.gif)

![Jet — 2º estágio (2007, mestre)](img/gifs/sk_2_224.gif)

![Gas — 3º estágio (2007, mestre)](img/gifs/sk_2_231.gif)

![Napalm — 3º estágio (2007, mestre)](img/gifs/sk_2_232.gif)

![Nitrogen — 3º estágio (2007, mestre)](img/gifs/sk_2_233.gif)

![Tear — 3º estágio (2007, mestre)](img/gifs/sk_2_234.gif)

![Spiral — 4º estágio (2007, mestre)](img/gifs/sk_2_241.gif)

![Homing Missile — 4º estágio (2007, mestre)](img/gifs/sk_2_242.gif)

![Iron Body — 4º estágio (2007, mestre)](img/gifs/sk_2_243.gif)

![Mechanic Dummy — 5º estágio (2007, mestre)](img/gifs/sk_2_244.gif)

![Laser — 5º estágio (2007, mestre)](img/gifs/sk_2_251.gif)

![Iron Wall — 5º estágio (2007, mestre)](img/gifs/sk_2_252.gif)

![Shared Pain — 5º estágio (2007, mestre)](img/gifs/sk_2_253.gif)

#### 3. Blade Runner

![Dark Strike — 1º estágio (2008)](img/gifs/sk_3_10400.gif)

![Backstep — 1º estágio (2008)](img/gifs/sk_3_10401.gif)

![Dust Blind — 1º estágio (2008)](img/gifs/sk_3_10402.gif)

![Avoidance Expert — 1º estágio (2008)](img/gifs/sk_3_10403.gif)

![Shadow Hide — 1º estágio (2008)](img/gifs/sk_3_10404.gif)

![Poison Blade — 2º estágio (2008)](img/gifs/sk_3_10405.gif)

![Bloody Blade — 2º estágio (2008)](img/gifs/sk_3_10406.gif)

![Tornado — 2º estágio (2008)](img/gifs/sk_3_10407.gif)

![Sand Storm — 2º estágio (2008)](img/gifs/sk_3_10408.gif)

![Quick Move — 2º estágio (2008)](img/gifs/sk_3_10409.gif)

![Stealth — 3º estágio (2007, mestre)](img/gifs/sk_3_331.gif)

![Sprint — 3º estágio (2007, mestre)](img/gifs/sk_3_332.gif)

![Evasion — 3º estágio (2007, mestre)](img/gifs/sk_3_333.gif)

![Curse — 3º estágio (2007, mestre)](img/gifs/sk_3_334.gif)

![Clover King — 4º estágio (2007, mestre)](img/gifs/sk_3_341.gif)

![Spade Ace — 4º estágio (2007, mestre)](img/gifs/sk_3_342.gif)

![Heart Queen — 4º estágio (2007, mestre)](img/gifs/sk_3_343.gif)

![Diamond Jack — 4º estágio (2007, mestre)](img/gifs/sk_3_344.gif)

![Full House — 5º estágio (2007, mestre)](img/gifs/sk_3_351.gif)

![Bakara — 5º estágio (2007, mestre)](img/gifs/sk_3_352.gif)

![Joker — 5º estágio (2007, mestre)](img/gifs/sk_3_353.gif)

#### 4. Ranger

![Aimed Shot — 1º estágio (2008)](img/gifs/sk_4_10500.gif)

![Pierce Shot — 1º estágio (2008)](img/gifs/sk_4_10501.gif)

![Fatal Shot — 1º estágio (2008)](img/gifs/sk_4_10502.gif)

![Oblivion — 1º estágio (2008)](img/gifs/sk_4_10503.gif)

![Defect Aiming — 1º estágio (2008)](img/gifs/sk_4_10504.gif)

![Flame Shot — 2º estágio (2008)](img/gifs/sk_4_10505.gif)

![Arrow Shower — 2º estágio (2008)](img/gifs/sk_4_10506.gif)

![Wind Arrow — 2º estágio (2008)](img/gifs/sk_4_10507.gif)

![Battle Song — 2º estágio (2008)](img/gifs/sk_4_10508.gif)

![Mountain Aria — 2º estágio (2008)](img/gifs/sk_4_10509.gif)

![Clocking — 3º estágio (2007, mestre)](img/gifs/sk_4_431.gif)

![Gatling Shot — 3º estágio (2007, mestre)](img/gifs/sk_4_432.gif)

![Piercing Shot — 3º estágio (2007, mestre)](img/gifs/sk_4_433.gif)

![Quick Load — 3º estágio (2007, mestre)](img/gifs/sk_4_434.gif)

![Sky Hawk — 4º estágio (2007, mestre)](img/gifs/sk_4_441.gif)

![Howling Wolf — 4º estágio (2007, mestre)](img/gifs/sk_4_442.gif)

![Roaring Reo — 4º estágio (2007, mestre)](img/gifs/sk_4_443.gif)

![Pure Pegasus — 4º estágio (2007, mestre)](img/gifs/sk_4_444.gif)

![Arrow Shower — 5º estágio (2007, mestre)](img/gifs/sk_4_451.gif)

![War Symphony — 5º estágio (2007, mestre)](img/gifs/sk_4_452.gif)

![Calling Friends — 5º estágio (2007, mestre)](img/gifs/sk_4_453.gif)

#### 5. Knight

![Holly Shield — 1º estágio (2007, mestre)](img/gifs/sk_5_511.gif)

![Aura Bird — 1º estágio (2007, mestre)](img/gifs/sk_5_512.gif)

![Shine — 1º estágio (2007, mestre)](img/gifs/sk_5_513.gif)

![Lesser Heal — 2º estágio (2007, mestre)](img/gifs/sk_5_521.gif)

![Sacrifice — 2º estágio (2007, mestre)](img/gifs/sk_5_522.gif)

![Holly Suspension — 2º estágio (2007, mestre)](img/gifs/sk_5_523.gif)

![Lesser Striking — 2º estágio (2007, mestre)](img/gifs/sk_5_524.gif)

![Healing Aura — 3º estágio (2007, mestre)](img/gifs/sk_5_531.gif)

![Meditation — 3º estágio (2007, mestre)](img/gifs/sk_5_532.gif)

![Holly Aura — 3º estágio (2007, mestre)](img/gifs/sk_5_533.gif)

![Thorns Aura — 3º estágio (2007, mestre)](img/gifs/sk_5_534.gif)

![Shining Cross — 4º estágio (2007, mestre)](img/gifs/sk_5_541.gif)

![Sacred Weapon — 4º estágio (2007, mestre)](img/gifs/sk_5_542.gif)

![Blade Barrier — 4º estágio (2007, mestre)](img/gifs/sk_5_543.gif)

![Purification — 4º estágio (2007, mestre)](img/gifs/sk_5_544.gif)

![Aura Blade — 5º estágio (2007, mestre)](img/gifs/sk_5_551.gif)

![Holly Armor — 5º estágio (2007, mestre)](img/gifs/sk_5_552.gif)

![Sacred Avatar — 5º estágio (2007, mestre)](img/gifs/sk_5_553.gif)

#### 6. Atalanta

![Blast Shot — 1º estágio (2007, mestre)](img/gifs/sk_6_612.gif)

![Spike Body — 1º estágio (2007, mestre)](img/gifs/sk_6_613.gif)

![Flying Shield — 2º estágio (2007, mestre)](img/gifs/sk_6_621.gif)

![Spiral Shot — 2º estágio (2007, mestre)](img/gifs/sk_6_622.gif)

![Chain Shot — 2º estágio (2007, mestre)](img/gifs/sk_6_623.gif)

![Entangle — 2º estágio (2007, mestre)](img/gifs/sk_6_624.gif)

![Hawk Form — 3º estágio (2007, mestre)](img/gifs/sk_6_631.gif)

![Wolf Form — 3º estágio (2007, mestre)](img/gifs/sk_6_632.gif)

![Leo Form — 3º estágio (2007, mestre)](img/gifs/sk_6_633.gif)

![Pegasus Form — 3º estágio (2007, mestre)](img/gifs/sk_6_634.gif)

![Sleeping Pollen — 4º estágio (2007, mestre)](img/gifs/sk_6_641.gif)

![Charming Fog — 4º estágio (2007, mestre)](img/gifs/sk_6_642.gif)

![Poison Swamp — 4º estágio (2007, mestre)](img/gifs/sk_6_643.gif)

![Curse Of Earth — 4º estágio (2007, mestre)](img/gifs/sk_6_644.gif)

![Summon Valkyrie — 5º estágio (2007, mestre)](img/gifs/sk_6_651.gif)

![Javelin Shower — 5º estágio (2007, mestre)](img/gifs/sk_6_652.gif)

![Lighting Road — 5º estágio (2007, mestre)](img/gifs/sk_6_653.gif)

#### 7. Magician

![Magic Bolt — 1º estágio (2008)](img/gifs/sk_7_10800.gif)

![Fire Ball — 1º estágio (2008)](img/gifs/sk_7_10801.gif)

![Ice Arrow — 1º estágio (2008)](img/gifs/sk_7_10802.gif)

![Frozen Armor — 1º estágio (2008)](img/gifs/sk_7_10803.gif)

![Magic Power Enhance — 1º estágio (2008)](img/gifs/sk_7_10804.gif)

![Magic Arrow — 2º estágio (2008)](img/gifs/sk_7_10805.gif)

![Lightning Shock — 2º estágio (2008)](img/gifs/sk_7_10806.gif)

![Nightmare — 2º estágio (2008)](img/gifs/sk_7_10807.gif)

![Flame Shield — 2º estágio (2008)](img/gifs/sk_7_10808.gif)

![Bloody Mana — 2º estágio (2008)](img/gifs/sk_7_10809.gif)

![Vampiric Touch — 3º estágio (2007, mestre)](img/gifs/sk_7_731.gif)

![Blaze Weapon — 3º estágio (2007, mestre)](img/gifs/sk_7_732.gif)

![Frost Weapon — 3º estágio (2007, mestre)](img/gifs/sk_7_733.gif)

![Lightnning Weapon — 3º estágio (2007, mestre)](img/gifs/sk_7_734.gif)

![Mana Shield — 4º estágio (2007, mestre)](img/gifs/sk_7_741.gif)

![Meteor Swarm — 4º estágio (2007, mestre)](img/gifs/sk_7_742.gif)

![Blizzard — 4º estágio (2007, mestre)](img/gifs/sk_7_743.gif)

![Lightning Nova — 4º estágio (2007, mestre)](img/gifs/sk_7_744.gif)

![Hellfire — 5º estágio (2007, mestre)](img/gifs/sk_7_751.gif)

![Hurricane — 5º estágio (2007, mestre)](img/gifs/sk_7_752.gif)

![Chaos Blade — 5º estágio (2007, mestre)](img/gifs/sk_7_753.gif)

#### 8. Priest

![Shining Force — 1º estágio (2008)](img/gifs/sk_8_10900.gif)

![Holy Bolt — 1º estágio (2008)](img/gifs/sk_8_10901.gif)

![Heal — 1º estágio (2008)](img/gifs/sk_8_10902.gif)

![Bless Power — 1º estágio (2008)](img/gifs/sk_8_10903.gif)

![Bless Guard — 1º estágio (2008)](img/gifs/sk_8_10904.gif)

![Cure — 2º estágio (2008)](img/gifs/sk_8_10905.gif)

![Recovery — 2º estágio (2008)](img/gifs/sk_8_10906.gif)

![Resurrection — 2º estágio (2008)](img/gifs/sk_8_10907.gif)

![Grand Heal — 2º estágio (2008)](img/gifs/sk_8_10908.gif)

![Virtue Life — 2º estágio (2008)](img/gifs/sk_8_10909.gif)

![Turn Undead — 3º estágio (2007, mestre)](img/gifs/sk_8_831.gif)

![Grand Recovery — 3º estágio (2007, mestre)](img/gifs/sk_8_832.gif)

![Salvation — 3º estágio (2007, mestre)](img/gifs/sk_8_833.gif)

![Bless — 3º estágio (2007, mestre)](img/gifs/sk_8_834.gif)

![Striking — 4º estágio (2007, mestre)](img/gifs/sk_8_841.gif)

![Judgment — 4º estágio (2007, mestre)](img/gifs/sk_8_842.gif)

![Holly Influence — 4º estágio (2007, mestre)](img/gifs/sk_8_843.gif)

![Divine Shield — 4º estágio (2007, mestre)](img/gifs/sk_8_844.gif)

![Sacred Land — 5º estágio (2007, mestre)](img/gifs/sk_8_851.gif)

![Saint's Bless — 5º estágio (2007, mestre)](img/gifs/sk_8_852.gif)

![Jihad — 5º estágio (2007, mestre)](img/gifs/sk_8_853.gif)

![armaduras iniciais](img/novidades/armaduras_iniciais.jpg)

![atalanta nivel alto](img/novidades/atalanta_nivel_alto.jpg)

![blade runner detalhe](img/novidades/blade_runner_detalhe.jpg)

![blade runner mascaras](img/novidades/blade_runner_mascaras.jpg)

![blade runner pikeman](img/novidades/blade_runner_pikeman.jpg)

![dano flutuante](img/novidades/dano_flutuante.jpg)

![fighter aprendiz](img/novidades/fighter_aprendiz.jpg)

![golpe recebido](img/novidades/golpe_recebido.jpg)

![grama antes depois](img/novidades/grama_antes_depois.jpg)

![grama viva](img/novidades/grama_viva.jpg)

![icones homem mulher](img/novidades/icones_homem_mulher.jpg)

![knight](img/novidades/knight.jpg)

![knight capa correndo](img/novidades/knight_capa_correndo.jpg)

![knight cruz homem](img/novidades/knight_cruz_homem.jpg)

![knight cruz mulher](img/novidades/knight_cruz_mulher.jpg)

![luzes noite](img/novidades/luzes_noite.jpg)

![magician roupoes](img/novidades/magician_roupoes.jpg)

![priest todas](img/novidades/priest_todas.jpg)

![robe lendario elite](img/novidades/robe_lendario_elite.jpg)

## Estrutura técnica

| Parte | O que é |
|---|---|
| LaxeLore/core | LaxeLore.Core (C#, netstandard2.1): dados, fórmulas, personagem, simulação (movimento, A*, IA, combate, skills, missões, sistemas) |
| LaxeLore/scripts | cliente Godot: mundo, personagens, efeitos, interface de 2008 |
| LaxeLore/server | servidor online .NET |
| LaxeLore/data | tabelas em JSON (geradas do cliente + PROJETO) |
| LaxeLore/assets | modelos glTF, texturas, ícones, sons, mapas |
| LaxeLore_Toolkit/tools | conversores (nif2gltf, map2gltf, build_2008, build_items…) e geradores de conteúdo PROJETO |
| Testes | core/tests (regras + auditoria + progressão + tempo de caça), server/tests (online), tests/*.cs (cliente e capturas) |

Rodar: abrir LaxeLore/project.godot no Godot 4.4.1 .NET e F5. Servidor: `cd LaxeLore/server && dotnet run`. Atualizar pelo GitHub Desktop: Discard all changes → Fetch origin → Pull origin → F5.

## O que falta e limitações

- Online: o servidor confia no cliente (bom para jogar entre amigos); transformação, mascote e aliado invocado só aparecem para o próprio jogador.
- Savana Fértil e Savana Selvagem não vieram no cliente (só na tabela Map).
- 108 monstros com atributos estimados e todo o conteúdo do 40 ao 100 precisam de teste jogando para acertar o balanceamento.
- Armas repetidas do 40 ao 100 ainda só recoloridas (sem texturas próprias).
- Ranger, Atalanta e Magician sem peças de classe extras; meias bege nas armaduras leves simples da Ranger.
- Direitos autorais: modelos, texturas, sons e textos são do LaxeLore/Priston Tale (Triglow/Yedang). Servem para estudo e protótipo; para lançar é preciso trocar todos os assets e o nome (o código, os sistemas e as ferramentas são nossos).
