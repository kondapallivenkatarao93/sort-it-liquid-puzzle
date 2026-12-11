using System.Collections.Generic;
using SortIt.Data;
using SortIt.Generator;
using SortIt.Puzzle;
using SortIt.Save;
using SortIt.Solver;
using UnityEngine;

namespace SortIt.Core
{
    /// <summary>
    /// Coordinates level lookup, JSON fallback loading, deterministic procedural overflow levels (51+),
    /// level validation, and progression persistence via SaveManager.
    /// </summary>
    public sealed class LevelManager
    {
        private readonly LevelDatabase _database;
        private readonly LevelConfig _config;
        private readonly LiquidPaletteConfig _palette;
        private readonly SaveManager _saveManager;
        private readonly LevelGenerator _generator;
        private readonly Dictionary<int, LevelData> _runtimeGeneratedCache = new Dictionary<int, LevelData>();

        public LevelDatabase Database => _database;
        public LevelConfig Config => _config;
        public LiquidPaletteConfig Palette => _palette;
        public SaveManager Save => _saveManager;
        public int ActiveLevelNumber { get; private set; } = 1;

        public LevelManager(
            LevelDatabase database,
            LevelConfig config,
            LiquidPaletteConfig palette,
            SaveManager saveManager)
        {
            _database = database;
            _config = config;
            _palette = palette;
            _saveManager = saveManager ?? new SaveManager();
            _generator = new LevelGenerator();
            ActiveLevelNumber = Mathf.Max(1, _saveManager.Data.currentLevelNumber);
        }

        public int MaxAuthoredLevelCount => _database != null && _database.Count > 0 ? _database.Count : 60;

        public LevelData GetOrGenerateLevel(int levelNumber)
        {
            int safeLevel = Mathf.Max(1, levelNumber);

            if (_database != null)
            {
                LevelData authored = _database.GetLevel(safeLevel);
                if (authored != null && authored.Validate(out _))
                    return authored;

                IReadOnlyList<TextAsset> jsonAssets = _database.JsonLevels;
                if (jsonAssets != null)
                {
                    for (int i = 0; i < jsonAssets.Count; i++)
                    {
                        TextAsset ta = jsonAssets[i];
                        if (ta == null || string.IsNullOrEmpty(ta.text))
                            continue;
                        if (LevelData.TryFromJson(ta.text, out LevelDataDto dto, out _) && dto.levelNumber == safeLevel)
                        {
                            LevelData runtimeFromJson = ScriptableObject.CreateInstance<LevelData>();
                            runtimeFromJson.ApplyDto(dto);
                            _runtimeGeneratedCache[safeLevel] = runtimeFromJson;
                            return runtimeFromJson;
                        }
                    }
                }
            }

            if (_runtimeGeneratedCache.TryGetValue(safeLevel, out LevelData cached) && cached != null)
                return cached;

            LevelGenerationRequest req = _config != null
                ? LevelGenerator.BuildRequestForLevel(safeLevel, _config, baseSeed: 10000 + safeLevel * 7919)
                : new LevelGenerationRequest
                {
                    LevelNumber = safeLevel,
                    ColorCount = Mathf.Clamp(2 + safeLevel / 10, 2, 8),
                    EmptyTubeCount = 2,
                    TubeCapacity = 4,
                    ScrambleSteps = 18,
                    MinSolutionLength = 4,
                    MaxSolutionLength = 48,
                    TargetDifficulty = DifficultyTier.Medium,
                    Seed = 10000 + safeLevel * 7919,
                    MaxAttempts = 60
                };

            LevelGenerationResult gen = _generator.Generate(req);
            if (!gen.Success)
            {
                var fallbackReq = new LevelGenerationRequest
                {
                    LevelNumber = safeLevel,
                    ColorCount = Mathf.Clamp(req.ColorCount, 2, 6),
                    EmptyTubeCount = Mathf.Max(2, req.EmptyTubeCount),
                    TubeCapacity = 4,
                    ScrambleSteps = 18,
                    MinSolutionLength = 4,
                    MaxSolutionLength = 64,
                    Seed = 90000 + safeLevel * 101,
                    MaxAttempts = 30,
                    TargetDifficulty = req.TargetDifficulty
                };
                gen = _generator.Generate(fallbackReq);
            }

            LevelData generated = ScriptableObject.CreateInstance<LevelData>();
            if (gen.Success)
            {
                generated.Initialize(
                    safeLevel,
                    gen.LevelDto.numberOfColors,
                    gen.LevelDto.tubeCapacity,
                    gen.LevelDto.emptyTubes,
                    gen.Difficulty.EstimatedTier,
                    gen.LevelDto.targetMoves,
                    gen.LevelDto.optimalMoves,
                    gen.LevelDto.seed,
                    gen.Difficulty.DifficultyScore,
                    gen.StartingState,
                    gen.SolverResult?.SolutionMoves);
            }

            _runtimeGeneratedCache[safeLevel] = generated;
            return generated;
        }

        public bool TryLoadLevel(int levelNumber, out LevelData levelData, out PuzzleState state, out string error)
        {
            levelData = GetOrGenerateLevel(levelNumber);
            if (levelData == null)
            {
                state = null;
                error = $"Failed to obtain Level {levelNumber}.";
                return false;
            }

            if (!levelData.Validate(out error))
            {
                state = null;
                return false;
            }

            state = levelData.CreateStartingState();
            if (!PuzzleRules.ValidateState(state, out error))
            {
                state = null;
                return false;
            }

            ActiveLevelNumber = levelNumber;
            _saveManager.SetCurrentLevel(levelNumber);
            return true;
        }

        public int CalculateRewardCoins(int stars)
        {
            if (_config != null)
                return _config.CalculateCoinReward(stars);
            return 25 + Mathf.Clamp(stars, 1, 3) * 15;
        }

        public int CalculateStars(int movesUsed, int targetMoves)
        {
            if (_config != null)
                return _config.CalculateStars(movesUsed, targetMoves);

            if (movesUsed <= targetMoves) return 3;
            if (movesUsed <= Mathf.CeilToInt(targetMoves * 1.35f)) return 2;
            return 1;
        }
    }
}
