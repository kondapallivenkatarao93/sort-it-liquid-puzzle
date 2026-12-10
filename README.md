# 🧪 Sort It! Liquid Puzzle

**A colour-sorting liquid puzzle built in Unity with AI-assisted development.**

▶️ **[Play in your browser](https://kondapallivenkatarao93.github.io/sort-it-liquid-puzzle/)** · 🎬 Gameplay video: *coming soon*

> 🛠️ Status: in development

![Gameplay GIF](docs/media/gameplay.gif)

## 🎮 Gameplay
Tap a tube to pick up its top colour, then tap another tube to pour. You can only pour onto the same colour or into an empty tube with space. Sort every tube into a single colour to clear the level.

**Core loop:** pick → pour → plan ahead → clear the level → unlock harder levels.

## ✨ Features
- Tap-to-pour controls for mobile and desktop
- Smooth pour animation with tilting tubes and a liquid shader
- Level generator that only creates solvable puzzles (checked by a solver)
- Undo, restart and "add extra tube" helpers
- Level select with saved progress and star ratings
- Builds for WebGL (browser) and Android

## 🧰 Tech
| | |
|---|---|
| Engine | Unity 6 (URP 2D) |
| Language | C# |
| Platforms | WebGL, Android |
| Architecture | *e.g. LevelData (ScriptableObject/JSON), LevelGenerator, PuzzleSolver, TubeController, PourAnimator, UndoStack, ProgressManager* |

## 🤖 AI Dev Log
How this game was built with AI tools: what I did, what the AI did, and how long it took.

| Feature | What I did | What AI did | Tools | Time |
|---|---|---|---|---|
| Project setup | | | | |
| Tube & liquid data model | | | | |
| Pour rules & input | | | | |
| Pour animation & liquid shader | | | | |
| Level generator & solver | | | | |
| Undo / restart / extra tube | | | | |
| UI, level select & progress | | | | |
| Art & sound | | | | |
| WebGL build & optimisation | | | | |
| **Total** | | | | |

### Workflow
*Describe your flow: how you broke tasks down for the AI, how you reviewed and fixed generated code, and what you changed by hand.*

## 📈 Challenges solved
- *e.g. Guaranteed every generated level is solvable by …*
- *e.g. Made the liquid pour look smooth on low-end phones by …*

## 🚀 Run it locally
1. Clone the repo (with [Git LFS](https://git-lfs.com/) installed).
2. Open the folder in Unity Hub using the Unity version in `ProjectSettings/ProjectVersion.txt`.
3. Open `Assets/Scenes/Main.unity` and press Play.

## 👤 Author
**Venkata Rao Kondapalli**, Lead Unity / XR Developer
[LinkedIn](https://www.linkedin.com/in/venkata-rao-kondapalli-xr/) · [Portfolio](https://venkataraokondapalli.site/) · [Showreel](https://www.youtube.com/watch?v=7GNfRNjVZsM) · [Stack Tower Rush](https://github.com/kondapallivenkatarao93/stack-tower-rush)
