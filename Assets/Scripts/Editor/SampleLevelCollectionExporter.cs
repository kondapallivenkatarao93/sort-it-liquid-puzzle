using System;
using System.Collections.Generic;
using System.IO;
using SortIt.Data;
using SortIt.Generator;
using SortIt.Solver;
using UnityEditor;
using UnityEngine;

namespace SortIt.Editor
{
    public sealed class SampleExportSummary
    {
        public int RequestedCount;
        public int ExportedCount;
        public int ValidatedCount;
        public string OutputFolder;
        public string DatabaseAssetPath;
        public List<string> ExportedAssetPaths = new List<string>();
        public List<string> ValidationErrors = new List<string>();
    }

    /// <summary>
    /// Exports validated generated puzzles as standalone ScriptableObject assets and JSON snapshots
    /// without altering the authored Assets/Data/Levels/Level_001..060 progression.
    /// </summary>
    public static class SampleLevelCollectionExporter
    {
        public const string DefaultSampleFolder = "Assets/Data/Levels/Samples";

        [MenuItem("Sort It/Generator/Save Validated Sample Levels (25 Tiers)")]
        public static void ExportBalancedSamplesMenuItem()
        {
            SampleExportSummary summary = GenerateAndExportBalancedSamples();
            Debug.Log($"[SampleLevelCollectionExporter] Exported {summary.ExportedCount}/{summary.RequestedCount} validated ScriptableObject levels to '{summary.OutputFolder}' (validated={summary.ValidatedCount}, errors={summary.ValidationErrors.Count}).");
        }

        public static SampleExportSummary GenerateAndExportBalancedSamples(
            int countPerTier = 5,
            int baseSeed = 77777,
            int maxAttemptsPerLevel = 60,
            string folderPath = DefaultSampleFolder)
        {
            int perTier = Math.Max(1, countPerTier);
            DifficultyTier[] tiers =
            {
                DifficultyTier.Tutorial,
                DifficultyTier.Easy,
                DifficultyTier.Medium,
                DifficultyTier.Hard,
                DifficultyTier.Expert
            };

            var batchGen = new BatchLevelGenerator();
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            var selectedItems = new List<BatchGenerationItemResult>(tiers.Length * perTier);

            int sampleLevelIdx = 1;
            foreach (DifficultyTier tier in tiers)
            {
                int tierExported = 0;
                int offset = 0;
                while (tierExported < perTier && offset < perTier * 6)
                {
                    offset++;
                    int seed = unchecked(baseSeed + sampleLevelIdx * 7919 + offset * 3571);
                    LevelGenerationRequest req = BatchLevelGenerator.BuildRequestForTier(
                        tier,
                        sampleLevelIdx,
                        seed,
                        tubeCapacity: 4,
                        emptyTubeCount: 2,
                        enforceTier: false,
                        maxAttempts: maxAttemptsPerLevel,
                        solverMaxStates: 80000,
                        solverTimeoutMs: 2000);

                    LevelGenerationResult gen = batchGen.GenerateWithMetrics(
                        req,
                        seenKeys,
                        out double genMs,
                        out double solverMs,
                        out _);

                    if (!gen.Success)
                        continue;

                    if (!BatchLevelGenerator.VerifyLevelStructureAndSolution(
                        gen.StartingState,
                        gen.SolverResult,
                        req.ColorCount,
                        req.EmptyTubeCount,
                        req.TubeCapacity,
                        runIndependentSolver: true,
                        req.SolverOptions,
                        out double verifySolverMs,
                        out _))
                    {
                        continue;
                    }

                    selectedItems.Add(new BatchGenerationItemResult
                    {
                        Index = sampleLevelIdx - 1,
                        LevelNumber = sampleLevelIdx,
                        Seed = gen.LevelDto != null ? gen.LevelDto.seed : seed,
                        RequestedTier = tier,
                        EstimatedTier = gen.Difficulty != null ? gen.Difficulty.EstimatedTier : tier,
                        DifficultyScore = gen.Difficulty != null ? gen.Difficulty.DifficultyScore : 0f,
                        ColorCount = req.ColorCount,
                        EmptyTubeCount = req.EmptyTubeCount,
                        TubeCapacity = req.TubeCapacity,
                        OptimalMoves = gen.SolverResult.SolutionLength,
                        StatesExplored = gen.SolverResult.Statistics.StatesExplored,
                        AverageBranchingFactor = gen.SolverResult.Statistics.AverageBranchingFactor,
                        GenerationMilliseconds = genMs,
                        SolverMilliseconds = verifySolverMs > 0 ? verifySolverMs : solverMs,
                        LevelDto = gen.LevelDto,
                        StartingState = gen.StartingState,
                        SolverResult = gen.SolverResult,
                        Difficulty = gen.Difficulty,
                        VerificationPassed = true
                    });

                    sampleLevelIdx++;
                    tierExported++;
                }
            }

            return ExportItems(selectedItems, folderPath, selectedItems.Count);
        }

        public static SampleExportSummary ExportItems(
            IReadOnlyList<BatchGenerationItemResult> items,
            string folderPath = DefaultSampleFolder,
            int maxSamples = 25)
        {
            var summary = new SampleExportSummary
            {
                OutputFolder = folderPath
            };

            if (items == null || items.Count == 0)
                return summary;

            EnsureUnityFolder(folderPath);
            string jsonFolder = $"{folderPath}/Json";
            EnsureUnityFolder(jsonFolder);

            // Clean old Sample_*.asset files to prevent duplicate stale tier suffixes after recalibration.
            string[] existingGuids = AssetDatabase.FindAssets("Sample_", new[] { folderPath });
            for (int g = 0; g < existingGuids.Length; g++)
            {
                string existingPath = AssetDatabase.GUIDToAssetPath(existingGuids[g]);
                if (existingPath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) &&
                    !existingPath.EndsWith("SampleLevelDatabase.asset", StringComparison.OrdinalIgnoreCase))
                {
                    AssetDatabase.DeleteAsset(existingPath);
                }
            }

            var databaseLevels = new List<LevelData>();
            int limit = Math.Min(maxSamples > 0 ? maxSamples : items.Count, items.Count);
            summary.RequestedCount = limit;

            for (int i = 0; i < items.Count && summary.ExportedCount < limit; i++)
            {
                BatchGenerationItemResult item = items[i];
                if (item == null || item.StartingState == null || item.LevelDto == null || !item.VerificationPassed)
                    continue;

                int sampleNum = summary.ExportedCount + 1;
                string assetPath = $"{folderPath}/Sample_{sampleNum:D3}_{DifficultyEvaluation.GetTierDisplayName(item.EstimatedTier)}.asset";
                string jsonPath = $"{jsonFolder}/Sample_{sampleNum:D3}.json";

                LevelData existing = AssetDatabase.LoadAssetAtPath<LevelData>(assetPath);
                if (existing != null)
                    AssetDatabase.DeleteAsset(assetPath);

                LevelData asset = ScriptableObject.CreateInstance<LevelData>();
                asset.Initialize(
                    sampleNum,
                    item.ColorCount,
                    item.TubeCapacity,
                    item.EmptyTubeCount,
                    item.EstimatedTier,
                    item.LevelDto.targetMoves,
                    item.LevelDto.optimalMoves,
                    item.Seed,
                    item.DifficultyScore,
                    item.StartingState,
                    item.SolverResult != null ? item.SolverResult.SolutionMoves : null);

                if (asset.Validate(out string valErr))
                    summary.ValidatedCount++;
                else
                    summary.ValidationErrors.Add($"{assetPath}: {valErr}");

                AssetDatabase.CreateAsset(asset, assetPath);
                EditorUtility.SetDirty(asset);
                databaseLevels.Add(asset);
                summary.ExportedAssetPaths.Add(assetPath);

                string fullJsonPath = Path.GetFullPath(jsonPath);
                File.WriteAllText(fullJsonPath, asset.ToJson(true));
                summary.ExportedCount++;
            }

            string dbPath = $"{folderPath}/SampleLevelDatabase.asset";
            LevelDatabase db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(dbPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<LevelDatabase>();
                AssetDatabase.CreateAsset(db, dbPath);
            }
            db.SetLevels(databaseLevels);
            EditorUtility.SetDirty(db);
            summary.DatabaseAssetPath = dbPath;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return summary;
        }

        private static void EnsureUnityFolder(string folderPath)
        {
            string normalized = folderPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
                return;

            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
