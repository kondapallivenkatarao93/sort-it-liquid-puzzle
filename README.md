# 🧪 Sort It! – Liquid Puzzle

**A glossy 2D/3D-hybrid liquid-sorting puzzle game built with Unity 6 LTS (URP 2D), Shader Graph, DOTween, and an independent BFS/A*/IDA* solver & procedural level generator.**

▶️ **[Play in your browser](https://kondapallivenkatarao93.github.io/sort-it-liquid-puzzle/)** · 📄 **[QA Report](QA_REPORT.md)**

> ✅ **Status:** Feature-complete MVP built, tested (`30/30` EditMode + PlayMode automated tests passing), and deployed to [`docs/`](docs/) for GitHub Pages.

---

## 🎮 Gameplay

Tap a glass tube to lift and select its top liquid layer, then tap another tube to pour.

- **Pour rules:** You may only pour the contiguous top color group into an **empty tube** or onto a **matching top color** with available capacity (`max 4 units` per tube).
- **Win condition:** Every non-empty tube holds `4` units of a single color (empty tubes allowed).
- **Helpers:**
  - **Undo:** Bounded snapshot rollback restoring liquid states and move counts cleanly.
  - **Add +1 Tube:** Adds an extra empty tube for the current attempt (persists cleanly across Undo, resets on Restart).
  - **Hint & Solver Debug (`DBG`):** Computes optimal remaining moves asynchronously and highlights the recommended pour.
  - **Restart:** Safely cancels mid-flight pour animations and resets the attempt cleanly.

---

## ✨ Implemented Features

- **Data Model & Deterministic Rule Engine (`SortIt.Data`, `SortIt.Puzzle`):** Immutable/clonable `TubeData`, `PuzzleState` with 64-bit FNV-1a exact & canonical permutation-invariant hashing, `PuzzleMove`, `PuzzleSnapshot`, ScriptableObject + JSON `LevelData`, and shared deterministic `PuzzleRules`.
- **Independent Solver & Level Generator (`SortIt.Solver`, `SortIt.Generator`):**
  - `PuzzleSolver`: BFS (`<= 4` colors), A* (`h = TotalRuns - DistinctColors`), IDA*, visited-state pruning, cancellation tokens, node/timeout limits, and time-sliced WebGL async support.
  - `LevelGenerator`: Deterministic reverse-scramble generation from solved boards followed by structural validation, triviality/duplicate filtering, difficulty evaluation (`DifficultyEvaluator`), and independent `PuzzleSolver` verification.
  - Pre-generated `60` ScriptableObject & JSON levels across 5 progression bands (`Tutorial` through `Expert`), plus unlimited deterministic procedural generation for Levels `61+`.
- **Glass Tubes, Tilted Liquid Mesh & URP Shader Graph (`SortIt.Animation`, `Assets/ShaderGraph/`):**
  - Layered glass rendering (`Shadow`, `SelectionGlow`, `LiquidVisual`, translucent `GlassBody`, `GlassHighlights`, `TopRim`) using shared materials + `MaterialPropertyBlock`.
  - `LiquidMeshGenerator`: Area-conserving convex rounded-bottom clipping aligned dynamically to world gravity across `-78°..+78°` tilt angles.
  - `LiquidShader.shadergraph` + `LiquidShaderFunctions.hlsl`: Surface wave ripple, layer gradient & band separator, internal refraction glow, glossy streaks, and rising animated bubbles.
  - `PourController` & `LiquidStreamView`: Cancellable 14-step DOTween pour sequence with quadratic Bezier liquid stream, synchronized drain/fill, pooled splash/droplet VFX, input locking, and safe interruption.
- **UI, Audio, VFX & Persistence (`SortIt.Core`, `SortIt.Save`, `SortIt.UI`):**
  - 3 full interactive scenes: `MainMenu.unity`, `Gameplay.unity`, and `LevelSelect.unity` with `CanvasScaler`, `SafeAreaFitter`, Input System touch/mouse support, Pause/Settings/Level Complete modals, and daily reward streak.
  - Procedural 16-bit WAV SFX & seamless ambient music (`AudioManager`), pooled particle systems (`VFXManager`), and versioned JSON save persistence (`SaveManager`) with WebGL `PlayerPrefs`/IndexedDB mirror and corruption recovery.

---

## 🧰 Architecture & Project Layout

| Assembly | Purpose |
|---|---|
| `SortIt.Data` | Palette/level configs, `TubeData`, `PuzzleState`, `LevelData` (ScriptableObject + JSON DTOs) |
| `SortIt.Puzzle` | Deterministic `PuzzleRules` and bounded `UndoManager` |
| `SortIt.Solver` | `PuzzleSolver` (BFS/A*/IDA*) and `DifficultyEvaluator` |
| `SortIt.Generator` | Deterministic reverse `LevelGenerator` with independent solver verification |
| `SortIt.Save` | Versioned JSON `SaveManager` with safe sanitization and fallback |
| `SortIt.Core` | `GameSession`, `LevelManager`, `GameBootstrapper`, `GameplayContext`, `AudioManager`, `VFXManager`, `ObjectPool<T>` |
| `SortIt.Animation` | `LiquidMeshGenerator`, `LiquidMaterialController`, `LiquidController`, `LiquidStreamView`, `TubeController`, `TubeView`, `TubeSelectionController`, `TubeLayoutManager`, `PourController`, `TubeBoardPresenter` |
| `SortIt.UI` | `MainMenuController`, `GameplayHUDController`, `LevelSelectController`, `PausePopupController`, `LevelCompletePopupController`, `SettingsPopupController`, `SafeAreaFitter`, `SceneNavigator` |
| `SortIt.Editor` | `ArtAssetGenerator`, `AudioAssetGenerator`, `ShaderGraphAssetBuilder`, `LevelAssetGenerator`, `PrefabAndAudioBuilder`, `SceneBuilder` |

---

## 🚀 Setup & Running Locally

### Open in Unity
1. Install **Unity `6000.4.8f1`** (with **WebGL Build Support** and optionally Android Build Support).
2. Clone the repository (with [Git LFS](https://git-lfs.com/) if configured).
3. Open the project folder in Unity Hub.
4. Ensure scenes `MainMenu.unity`, `Gameplay.unity`, and `LevelSelect.unity` are listed in **Build Profiles / Build Settings** (already pre-configured, with `MainMenu.unity` as scene `0`).
5. Open `Assets/Scenes/MainMenu.unity` and press **Play**.

### Editor Regeneration Tools (`Sort It/` Menu)
- `Sort It / Build Liquid Shader Graph` — Rebuilds `LiquidShader.shadergraph` and liquid materials.
- `Sort It / Prefabs / Build Tube, Stream & VFX Prefabs` — Regenerates procedural art/audio and prefabs.
- `Sort It / Scenes / Build All Game Scenes` — Rebuilds `MainMenu`, `Gameplay`, and `LevelSelect`.

### Play the WebGL Build Locally
Because Unity compressed `.unityweb` bundles load via `fetch`, serve `docs/` over HTTP rather than `file://`:

```bash
python -m http.server 8765 --directory docs
```

Then open `http://127.0.0.1:8765/` in any desktop or mobile browser.

### Deploy to GitHub Pages
1. Push the repository including `docs/` (`Library/` and `Temp/` remain ignored by `.gitignore`).
2. In GitHub repository **Settings → Pages**, set **Source** to **Deploy from a branch**, select **`main` / `/docs`**, and save.

---

## ✅ Verification & Metrics Snapshot

See full breakdown in [QA_REPORT.md](QA_REPORT.md):
- **Automated Tests:** `30 / 30` passing (`27` EditMode + `3` PlayMode), `0` failed, `0` skipped.
- **Generator QA Sweep:** `105` unique procedural levels verified solvable (`4.42 ms` average solve time, `68.77 ms` max solve time).
- **WebGL Browser Check:** Verified cleanly in Headless Chrome (`0` console errors, `0` HTTP errors, interactive pour working).

---

## 👤 Author

**Venkata Rao Kondapalli**, Lead Unity / XR Developer  
[LinkedIn](https://www.linkedin.com/in/venkata-rao-kondapalli-xr/) · [Portfolio](https://venkataraokondapalli.site/) · [Showreel](https://www.youtube.com/watch?v=7GNfRNjVZsM) · [Stack Tower Rush](https://github.com/kondapallivenkatarao93/stack-tower-rush)
