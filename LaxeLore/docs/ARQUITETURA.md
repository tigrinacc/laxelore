# Arquitetura do LaxeLore (rumo à Unity)

```
assets/ (glTF)  data/ (JSON)          <- gerados pelo LaxeLore_Toolkit a partir do jogo original
        │               │
        ▼               ▼
  ┌──────────────────────────────┐
  │ core/  LaxeLore.Core (C#)    │   netstandard2.1, C# 9, zero dependências
  │  Data/   GameDb, Json         │   lê os JSON por uma interface IFileSource
  │  Rules/  Formulas             │   fórmulas (originais + de projeto)
  │  Model/  Character            │   ficha, inventário, skills, loja, salvar
  │  World/  TerrainGrid, Simulation  movimento, A*, IA, combate, skills, NPCs
  └──────────────┬───────────────┘
        comandos │ ▲ eventos (SimEvent) + estado das entidades
                 ▼ │
  ┌──────────────────────────────┐   ┌──────────────────────────┐
  │ Cliente Godot (scripts/*.cs) │   │ Futuro: cliente Unity    │
  │ desenha, anima, toca efeitos │   │ mesmo core/, outra "casca"│
  └──────────────────────────────┘   └──────────────────────────┘
                 │
           Futuro: servidor dedicado (console .NET) rodando a mesma Simulation
```

## Regras para manter a portabilidade
1. **Nada de `using Godot` em `core/`.** O núcleo compila sozinho (`dotnet build core`).
2. Toda regra de jogo (dano, EXP, drop, loja, skill, IA) mora no núcleo. O cliente não decide nada: manda `Cmd*` e reage a `SimEvent`.
3. Animação é nome do `.kf` + velocidade + contador (`Entity.Anim/AnimSpeed/AnimSerial`). Godot e Unity tocam pelo nome.
4. Arquivos: só glTF, PNG e JSON.

## Para levar à Unity
- Copiar `core/src` para `Assets/LaxeLore/Core` (ou gerar a DLL com `dotnet build core -c Release`).
- Implementar `IFileSource` (StreamingAssets/Resources).
- Importar os `.glb` com o pacote glTFast.
- Reescrever só a casca: `WorldView`, `CharacterView`, `Hud`, `MainMenu`, `CameraRig` e o reprodutor de efeitos (`effect_player.gd`).
