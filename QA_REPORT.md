# QA Report — Sort It! Liquid Puzzle

**Engine & Pipeline:** Unity `6000.4.8f1` LTS · Universal Render Pipeline (`UniversalRP` / `Renderer2D`)  
**Target Platforms:** WebGL (primary, deployed in `docs/`) · Android Portrait compatible  
**Report Date:** December 11, 2026  

---

## 1. Automated Test Summary

All tests were executed in Unity Test Runner after the final code changes, with **0 Unity Console errors** and **0 compiler warnings**.

| Suite | Assembly | Executed | Passed | Failed | Skipped | Duration | Run ID |
|---|---|---:|---:|---:|---:|---:|---|
| **EditMode** | `SortIt.Tests.EditMode` | 34 | **34** | 0 | 0 | 3.01 s | `f36edc96ddb942beb7714486fd7e0391` |
| **PlayMode** | `SortIt.Tests.PlayMode` | 3 | **3** | 0 | 0 | 7.21 s | `a498795993fa4800b13427401575f285` |
| **Total** | — | **37** | **37** | **0** | **0** | **10.22 s** | — |

### Coverage Breakdown
- **Puzzle Engine Audit Suite (`PuzzleEngineAuditTests`, 7 tests):** representation bottom-to-top ordering & clone isolation, empty/full/match/mismatch/partial/multi-contiguous moves, duplicate monochrome full-tube rejection, mixed-capacity & invalid color enum & mismatched move descriptor rejection, 60-step random legal-play color conservation invariant, large-capacity (`Capacity = 16`) lossless hashing & canonical permutation equivalence, and multi-algorithm optimality agreement (`BFS(Canon)`, `BFS(Exact)`, `A*(W=1)`, `IDA*(W=1)`, `SolveAsync`) across permuted & multi-empty-tube boards.
- **Rule Engine (`PuzzleRulesTests`, 12 tests):** empty source/destination, full destination, matching vs mismatched top colors, partial capacity limits, multi-unit contiguous pours, state immutability on invalid pours, canonical permutation-invariant state hashing, solved state invariant, legal move generation, and JSON round-trip validation.
- **Solver & Generator (`SolverAndGeneratorTests`, 7 tests):** BFS (`<= 4` colors), A* (`h = TotalRuns - DistinctColors`), IDA*, dead-end / single-slot deadlock / unsolvable detection, cancellation token & node limit enforcement, deterministic seed reproducibility, bounded `UndoManager` snapshot rollback, and **105 generated levels** verified across all 5 progression bands.
- **Mesh & Geometry (`LiquidMeshGeneratorTests`, 2 tests):** strict containment inside U-tube walls and rounded semicircular bottom plus triangle-area conservation across tilt angles `-78°`, `-45°`, `0°`, `+45°`, `+78°`, plus empty-slice handling.
- **Progression & Session Logic (`SaveAndLevelManagerTests`, `GameSessionEditModeTests`, 6 tests):** atomic JSON save & reload, corrupted JSON/outdated schema sanitization, UTC daily reward cooldown & streak tracking, loading all authored levels `1..60` + procedural overflow level `65`, selection/deselection, and consistent Add-a-Tube preservation across Undo and removal on Restart.
- **End-to-End PlayMode Flows (`GameplayFlowPlayModeTests`, 3 tests):**
  - `MainMenu_ToLevelSelect_ToGameplay_NavigationAndUIWork`: daily reward claim, scene transition to `LevelSelect`, 60-tile grid unlock verification (`Level 1` unlocked, `Level 2` locked).
  - `Gameplay_PourLocksInput_RapidClicksIgnored_RestartInterruptsSafely`: real screen-space tap hit-testing (`TrySelectAtScreenPosition`), input locking during DOTween pour sequence, rejection of 6 rapid clicks during active pour with single move increment, and mid-pour Restart cancellation restoring zero tilt, rest rotation, unlocked input, and `0` moves.
  - `Gameplay_AddTube_Undo_SolveToWin_UnlocksNextLevel`: dynamic Add-a-Tube, Undo preserving the added tube, executing full `PuzzleSolver` path through `PourController`, win detection activating `LevelCompletePopupController`, and sequential unlocking of `Level 2`.

---

## 2. Solver & Procedural Generator Performance

Measured during `SolverAndGeneratorTests.LevelGenerator_GeneratesAndVerifies100LevelsAcrossAllDifficulties` and `LevelAssetGenerator`:

- **Generated & Solver-Verified Levels Tested:** **105 unique levels** across 5 difficulty tiers (`Tutorial`, `Easy`, `Medium`, `Hard`, `Expert`)
- **Total Suite Verification Time (105 levels):** `1.20 s`
- **Average Solver Time:** **4.81 ms** (observed `2.27 ms`–`4.81 ms` across runs)
- **Maximum Observed Solver Time:** **31.90 ms** (observed `31.90 ms`–`68.77 ms` across runs)
- **4-Color 14-Move Audit Benchmark (`PuzzleEngineAuditTests`):**
  - `BFS (Canonical)`: `1,010` states explored (`27.10 ms`), optimal length `14`
  - `BFS (Exact)`: `5,308` states explored (`244.28 ms`), optimal length `14` (canonical pruning cuts explored states by `5.25x` and runtime by `9.0x`)
  - `A* (W=1.0)`: `50` states explored (`13.26 ms`), optimal length `14`
  - `IDA* (W=1.0)`: `64` states explored (`41.29 ms`), optimal length `14`
- **Validation Checks Enforced Per Level:** structural capacity bounds, balanced color counts (`capacity` per color), non-trivial / non-solved start state, canonical duplicate rejection, independent forward `PuzzleSolver` verification, and deterministic seed replay.
- **Authored Catalog:** 60 pre-verified levels exported as ScriptableObjects (`Assets/Data/Levels/Level_001.asset`..`Level_060.asset`), JSON (`Assets/Data/Levels/Json/Level_001.json`..`Level_060.json`), and `Assets/StreamingAssets/levels_manifest.json`. Levels `61+` generate deterministically on demand via `LevelManager`.

---

## 3. WebGL Build & Browser Verification

- **Output Path:** `docs/` (`docs/index.html`, `docs/Build/`, `docs/TemplateData/`, `docs/StreamingAssets/`, `docs/.nojekyll`)
- **Compression & Hosting Config:** `Gzip` with `DecompressionFallback = true` (static GitHub Pages compatible without custom `.br`/`.gz` HTTP response headers), `Strip Engine Code = On`, `Managed Stripping = Low` (with `Assets/link.xml`), `Exception Support = ExplicitlyThrownExceptionsOnly`, `Initial Memory = 64 MB`, `Max Memory = 1024 MB`, `Memory Growth = Geometric`, `Data Caching = On`, `Wasm Code Optimization = RuntimeSpeed`, `Template = PROJECT:SortItResponsive`.
- **Bundle Footprint (`docs/`):**
  - `docs/Build/docs.data.unityweb`: `5,837,243` bytes (`5.57 MB`)
  - `docs/Build/docs.wasm.unityweb`: `12,825,246` bytes (`12.23 MB`)
  - `docs/Build/docs.framework.js.unityweb`: `90,882` bytes
  - `docs/Build/docs.loader.js`: `47,866` bytes
  - `docs/StreamingAssets/levels_manifest.json`: `5,455` bytes
- **Runtime Frame Timing (Editor PlayMode `Gameplay` scene):** CPU frame time `5.04 ms`, main thread `1.95 ms`, GPU `0.52 ms`, sync interval `60`.
- **Live Browser Verification (`http://127.0.0.1:8765/` via Headless Google Chrome):**
  - Initial boot & Wasm decompression completed in `17.47 s` under software SwiftShader WebGL (`11.56 s` in mobile viewport pass).
  - Responsive centered 9:16 mobile cabinet rendered cleanly (`419x744` inside `960x840` desktop viewport; fullscreen toggle positioned cleanly outside the game frame).
  - Verified `0` uncaught JS/Wasm exceptions, `0` console errors, `0` failed HTTP/network requests.
  - Verified end-to-end click interaction: `PLAY LEVEL 1` navigation -> Gameplay scene load -> tube selection lift & glow -> colored pour transfer -> move counter increment (`MOVES 0 / 5` -> `MOVES 1 / 5`) -> `UNDO` activation.

---

## 4. Known Issues & Notes

1. **Software WebGL Upscaling Warning:** Under software headless SwiftShader ANGLE (`chrome --use-angle=swiftshader`), URP logs 1 non-fatal warning: `Shader 'Hidden/Universal Render Pipeline/Edge Adaptive Spatial Upsampling' is not supported (in 'Blit FSR Upscaling')`. Gameplay rendering and shaders execute cleanly without visual defects.
2. **Browser Audio Unlock Policy:** Browsers block autoplay before the first user gesture; `AudioManager` automatically unlocks WebAudio playback on the first tap or button click.
3. **Editor Verification Artifacts:** Development verification screenshots created during inspection exist in `Assets/Screenshots/` (`phase4_5_*`, `portrait_*`, `scene_*`); they are unused at runtime and can be removed anytime without affecting builds.
4. **Post-Build Puzzle Engine Audit Patches:** `TubeData`, `PuzzleState`, `PuzzleRules`, and `PuzzleSolver` received lossless large-capacity hashing, uniform capacity validation, duplicate monochrome `IsSolved` guard, explicit `PuzzleMove` metadata validation, and GHI-safe IDA* transposition fixes after the `docs/` WebGL build was exported; re-running `WebGL` build updates `docs/` with those edge-case hardening patches.
