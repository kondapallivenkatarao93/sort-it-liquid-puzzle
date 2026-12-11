using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SortIt.Data;
using SortIt.Generator;
using SortIt.Puzzle;
using SortIt.Solver;
using UnityEditor;
using UnityEngine;

namespace SortIt.Tests.EditMode
{
    public sealed class GeneratorStressAndDifficultyTests
    {
        [Test]
        public void Generator_ReverseGeneration_SupportsConfigurableColorsEmptyTubesAndCapacity()
        {
            var batchGen = new BatchLevelGenerator();

            int[] colorCounts = { 2, 3, 4, 5, 6, 7, 8 };
            foreach (int colors in colorCounts)
            {
                var req = BatchLevelGenerator.BuildRequestForTier(
                    colors <= 3 ? DifficultyTier.Tutorial :
                    colors == 4 ? DifficultyTier.Easy :
                    colors == 5 ? DifficultyTier.Medium :
                    colors == 6 ? DifficultyTier.Hard : DifficultyTier.Expert,
                    levelNumber: colors,
                    seed: 42000 + colors * 97,
                    tubeCapacity: 4,
                    emptyTubeCount: 2,
                    enforceTier: false,
                    maxAttempts: 50);
                req.ColorCount = colors;

                LevelGenerationResult res = batchGen.GenerateWithMetrics(req, null, out _, out _, out _);
                Assert.IsTrue(res.Success, $"Failed for ColorCount={colors}: {res.FailureReason}");
                Assert.IsTrue(BatchLevelGenerator.VerifyLevelStructureAndSolution(
                    res.StartingState,
                    res.SolverResult,
                    req.ColorCount,
                    req.EmptyTubeCount,
                    req.TubeCapacity,
                    runIndependentSolver: true,
                    req.SolverOptions,
                    out _,
                    out string err), $"Verification failed for ColorCount={colors}: {err}");
            }

            // Variable tube capacities (3, 5) and variable empty tube counts (1, 3)
            var configs = new[]
            {
                (colors: 4, empty: 1, cap: 4, scramble: 16, minSol: 4, maxSol: 24),
                (colors: 4, empty: 3, cap: 4, scramble: 18, minSol: 4, maxSol: 22),
                (colors: 4, empty: 2, cap: 3, scramble: 14, minSol: 4, maxSol: 20),
                (colors: 5, empty: 2, cap: 5, scramble: 26, minSol: 8, maxSol: 36)
            };

            for (int i = 0; i < configs.Length; i++)
            {
                var cfg = configs[i];
                var req = new LevelGenerationRequest
                {
                    LevelNumber = 100 + i,
                    ColorCount = cfg.colors,
                    EmptyTubeCount = cfg.empty,
                    TubeCapacity = cfg.cap,
                    ScrambleSteps = cfg.scramble,
                    MinSolutionLength = cfg.minSol,
                    MaxSolutionLength = cfg.maxSol,
                    Seed = 81000 + i * 333,
                    MaxAttempts = 60,
                    SolverOptions = new SolverOptions
                    {
                        Algorithm = cfg.colors <= 4 ? SolverAlgorithm.Auto : SolverAlgorithm.AStar,
                        MaxVisitedStates = 80000,
                        TimeoutMilliseconds = 2000,
                        UseCanonicalDeduplication = true
                    }
                };

                LevelGenerationResult res = batchGen.GenerateWithMetrics(req, null, out _, out _, out _);
                Assert.IsTrue(res.Success, $"Failed config ({cfg.colors}c, {cfg.empty}e, cap={cfg.cap}): {res.FailureReason}");
                Assert.IsTrue(BatchLevelGenerator.VerifyLevelStructureAndSolution(
                    res.StartingState,
                    res.SolverResult,
                    req.ColorCount,
                    req.EmptyTubeCount,
                    req.TubeCapacity,
                    runIndependentSolver: true,
                    req.SolverOptions,
                    out _,
                    out string err), $"Verification failed ({cfg.colors}c, {cfg.empty}e, cap={cfg.cap}): {err}");
            }
        }

        [Test]
        public void Generator_DeterministicSeeds_AndDuplicateAndInvalidRejection()
        {
            var gen = new LevelGenerator();
            var reqA = BatchLevelGenerator.BuildRequestForTier(DifficultyTier.Easy, 10, 99123);
            var reqB = BatchLevelGenerator.BuildRequestForTier(DifficultyTier.Easy, 10, 99123);
            var reqC = BatchLevelGenerator.BuildRequestForTier(DifficultyTier.Easy, 10, 55443);

            LevelGenerationResult resA = gen.Generate(reqA);
            LevelGenerationResult resB = gen.Generate(reqB);
            LevelGenerationResult resC = gen.Generate(reqC);

            Assert.IsTrue(resA.Success);
            Assert.IsTrue(resB.Success);
            Assert.IsTrue(resC.Success);
            Assert.AreEqual(resA.StartingState.ComputeCanonicalKey(), resB.StartingState.ComputeCanonicalKey());
            Assert.AreEqual(resA.SolverResult.SolutionLength, resB.SolverResult.SolutionLength);
            Assert.AreNotEqual(resA.StartingState.ComputeCanonicalKey(), resC.StartingState.ComputeCanonicalKey());

            // Duplicate rejection against canonical set
            var seen = new HashSet<string>(StringComparer.Ordinal) { resA.StartingState.ComputeCanonicalKey() };
            reqA.MaxAttempts = 1;
            LevelGenerationResult dupAttempt = gen.Generate(reqA, seen);
            Assert.IsFalse(dupAttempt.Success);
            Assert.Greater(dupAttempt.RejectedDuplicate, 0);

            // Invalid configuration throws ArgumentOutOfRangeException cleanly
            var badReq = new LevelGenerationRequest
            {
                ColorCount = 12, // exceeding max 8
                EmptyTubeCount = 0,
                TubeCapacity = 1
            };
            Assert.Throws<ArgumentOutOfRangeException>(() => gen.Generate(badReq));

            // Impossible move length window rejects candidates cleanly without false positives
            var impossibleRangeReq = new LevelGenerationRequest
            {
                ColorCount = 2,
                EmptyTubeCount = 2,
                TubeCapacity = 4,
                ScrambleSteps = 8,
                MinSolutionLength = 30,
                MaxSolutionLength = 40,
                MaxAttempts = 5,
                Seed = 10203
            };
            LevelGenerationResult rejectedRes = gen.Generate(impossibleRangeReq);
            Assert.IsFalse(rejectedRes.Success);
            Assert.Greater(rejectedRes.RejectedOutOfDifficultyRange + rejectedRes.RejectedTrivial + rejectedRes.RejectedAlreadySolved, 0);
        }

        [Test]
        public void DifficultyEvaluator_RespondsToSolverStatisticsAndStructure_NotColorCountAlone()
        {
            var gen = new LevelGenerator();

            var shallowReq = new LevelGenerationRequest
            {
                LevelNumber = 1,
                ColorCount = 4,
                EmptyTubeCount = 2,
                TubeCapacity = 4,
                ScrambleSteps = 6,
                MinSolutionLength = 2,
                MaxSolutionLength = 6,
                Seed = 31111,
                MaxAttempts = 80
            };

            var deepReq = new LevelGenerationRequest
            {
                LevelNumber = 2,
                ColorCount = 4,
                EmptyTubeCount = 2,
                TubeCapacity = 4,
                ScrambleSteps = 26,
                MinSolutionLength = 11,
                MaxSolutionLength = 18,
                Seed = 42222,
                MaxAttempts = 80
            };

            LevelGenerationResult shallowRes = gen.Generate(shallowReq);
            LevelGenerationResult deepRes = gen.Generate(deepReq);

            Assert.IsTrue(shallowRes.Success, $"Shallow gen failed: {shallowRes.FailureReason}");
            Assert.IsTrue(deepRes.Success, $"Deep gen failed: {deepRes.FailureReason}");
            Assert.AreEqual(4, shallowRes.Difficulty.ColorCount);
            Assert.AreEqual(4, deepRes.Difficulty.ColorCount);
            Assert.Greater(deepRes.Difficulty.OptimalMoves, shallowRes.Difficulty.OptimalMoves);
            Assert.Greater(
                deepRes.Difficulty.DifficultyScore,
                shallowRes.Difficulty.DifficultyScore + 8f,
                $"Expected deep puzzle score ({deepRes.Difficulty.DifficultyScore:F1}) significantly higher than shallow ({shallowRes.Difficulty.DifficultyScore:F1}) at identical color count=4.");
            Assert.Greater(
                (int)deepRes.Difficulty.EstimatedTier,
                (int)shallowRes.Difficulty.EstimatedTier,
                $"Expected higher estimated tier for deep 4-color puzzle ({deepRes.Difficulty.EstimatedTier}) vs shallow ({shallowRes.Difficulty.EstimatedTier}).");

            // Check partially filled tube sensitivity by comparing full-tube start vs partial-tube mid state
            List<PuzzleMove> moves = PuzzleRules.GetLegalMoves(deepRes.StartingState);
            Assert.IsNotEmpty(moves);
            PuzzleState partialState = PuzzleRules.ApplyMove(deepRes.StartingState, moves[0]);
            DifficultyEvaluation fullEval = DifficultyEvaluator.Evaluate(deepRes.StartingState, deepRes.SolverResult);
            DifficultyEvaluation partialEval = DifficultyEvaluator.Evaluate(partialState, deepRes.SolverResult);
            Assert.GreaterOrEqual(partialEval.DifficultyScore, fullEval.DifficultyScore - 0.01f);

            // Check Beginner display alias on DifficultyTier.Tutorial
            Assert.AreEqual("Beginner", DifficultyEvaluation.GetTierDisplayName(DifficultyTier.Tutorial));
            Assert.AreEqual("Expert", DifficultyEvaluation.GetTierDisplayName(DifficultyTier.Expert));
        }

        [Test]
        public void BatchGenerator_AsyncExecutionAndCancellation_WorksOffMainThread()
        {
            var batchGen = new BatchLevelGenerator();
            var quickConfig = new BatchGenerationConfig
            {
                Mode = BatchGenerationMode.BalancedAllTiers,
                LevelCount = 30,
                BaseSeed = 60606,
                DeduplicateCanonicalStates = true,
                VerifyIndependentSolver = true,
                MaxAttemptsPerLevel = 45
            };

            Task<BatchGenerationReport> task = batchGen.GenerateBatchAsync(quickConfig);
            Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(30)), "Async 30-level generation timed out.");
            BatchGenerationReport report = task.Result;
            Assert.AreEqual(30, report.TotalRequested);
            Assert.AreEqual(30, report.SuccessCount);
            Assert.AreEqual(30, report.VerifiedCount);

            // Cancellation check on large batch
            using (var cts = new CancellationTokenSource())
            {
                var cancelConfig = new BatchGenerationConfig
                {
                    Mode = BatchGenerationMode.BalancedAllTiers,
                    LevelCount = 500,
                    BaseSeed = 70707
                };
                var cancelTask = batchGen.GenerateBatchAsync(cancelConfig, cts.Token);
                cts.Cancel();
                Assert.IsTrue(cancelTask.Wait(TimeSpan.FromSeconds(10)));
                Assert.Less(cancelTask.Result.Items.Count, 500);
            }
        }

        [Test]
        public void StressTest_1000LevelsAcrossAllDifficultyTiers_VerifiedSolubleAndConserved()
        {
            var batchGen = new BatchLevelGenerator();
            var config = new BatchGenerationConfig
            {
                Mode = BatchGenerationMode.BalancedAllTiers,
                LevelCount = 1000,
                BaseSeed = 135791,
                StartLevelNumber = 1,
                MaxAttemptsPerLevel = 60,
                DeduplicateCanonicalStates = true,
                EnforceTargetDifficultyTier = false,
                VerifyIndependentSolver = true,
                EmptyTubeCount = 2,
                TubeCapacity = 4,
                SolverMaxStates = 80000,
                SolverTimeoutMilliseconds = 2000
            };

            BatchGenerationReport report = batchGen.GenerateBatch(config);

            TestContext.WriteLine($"[1000-LEVEL STRESS REPORT]");
            TestContext.WriteLine($"Requested: {report.TotalRequested} | Succeeded: {report.SuccessCount} ({report.SuccessRatePercent:F2}%) | Verified: {report.VerifiedCount}/{report.SuccessCount} | Failed: {report.FailureCount}");
            TestContext.WriteLine($"Total Attempts: {report.TotalAttempts} | Total Rejections: {report.TotalRejections}");
            TestContext.WriteLine($"Rejections -> AlreadySolved={report.RejectedAlreadySolved}, Trivial={report.RejectedTrivial}, Invalid={report.RejectedInvalid}, Duplicate={report.RejectedDuplicate}, OutOfRange={report.RejectedOutOfDifficultyRange}, UnsolvableOrTimeout={report.RejectedUnsolvableOrTimeout}, TierMismatch={report.RejectedTierMismatch}");
            TestContext.WriteLine($"Total Wall Time: {report.TotalElapsedMilliseconds:F1} ms");
            TestContext.WriteLine($"Generation Time -> Avg: {report.AverageGenerationMilliseconds:F3} ms | Max: {report.MaxGenerationMilliseconds:F3} ms");
            TestContext.WriteLine($"Solver Time -> Avg: {report.AverageSolverMilliseconds:F3} ms | Max: {report.MaxSolverMilliseconds:F3} ms");
            TestContext.WriteLine($"Solution Moves -> Min: {report.MinSolutionLength} | Avg: {report.AverageSolutionLength:F2} | Max: {report.MaxSolutionLength}");
            TestContext.WriteLine($"Search Telemetry -> Avg Nodes: {report.AverageStatesExplored:F1} | Avg Branching Factor: {report.AverageBranchingFactor:F2}");

            foreach (var kvp in report.TierStats)
            {
                TierBatchStats ts = kvp.Value;
                TestContext.WriteLine($"  Tier {DifficultyEvaluation.GetTierDisplayName(ts.Tier),-9}: {ts.Succeeded}/{ts.Requested} | avgScore={ts.AverageScore:F1} | avgMoves={ts.AverageMoves:F1} | avgSolverMs={ts.AverageSolverMs:F3}");
            }

            if (report.FailureMessages.Count > 0)
            {
                for (int i = 0; i < Math.Min(10, report.FailureMessages.Count); i++)
                    TestContext.WriteLine($"  Failure sample: {report.FailureMessages[i]}");
            }

            Assert.AreEqual(1000, report.TotalRequested);
            Assert.AreEqual(1000, report.SuccessCount, "All 1,000 procedural levels should generate cleanly.");
            Assert.AreEqual(1000, report.VerifiedCount, "All 1,000 generated levels must pass conservation, capacity, unsolved start, and independent solver verification.");
            Assert.AreEqual(0, report.FailureCount);

            var canonicalKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < report.Items.Count; i++)
            {
                BatchGenerationItemResult item = report.Items[i];
                Assert.IsTrue(item.VerificationPassed, $"Level #{item.LevelNumber} failed verification: {item.VerificationError}");
                Assert.IsNotNull(item.StartingState);
                Assert.IsFalse(PuzzleRules.IsSolved(item.StartingState));
                Assert.IsTrue(canonicalKeys.Add(item.StartingState.ComputeCanonicalKey()), $"Duplicate canonical board at index {i}.");

                // Validate color bands match design tiers
                switch (item.RequestedTier)
                {
                    case DifficultyTier.Tutorial:
                        Assert.IsTrue(item.ColorCount >= 2 && item.ColorCount <= 3);
                        break;
                    case DifficultyTier.Easy:
                        Assert.IsTrue(item.ColorCount >= 3 && item.ColorCount <= 4);
                        break;
                    case DifficultyTier.Medium:
                        Assert.IsTrue(item.ColorCount >= 4 && item.ColorCount <= 5);
                        break;
                    case DifficultyTier.Hard:
                        Assert.IsTrue(item.ColorCount >= 5 && item.ColorCount <= 6);
                        break;
                    case DifficultyTier.Expert:
                        Assert.IsTrue(item.ColorCount >= 6 && item.ColorCount <= 8);
                        break;
                }
            }
        }

        [Test]
        public void SampleCollection_SerializedScriptableObjectsAndJson_AreValidAndSolvable()
        {
            const string dbPath = "Assets/Data/Levels/Samples/SampleLevelDatabase.asset";
            LevelDatabase db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(dbPath);
            Assert.IsNotNull(db, $"Expected exported sample database at '{dbPath}'.");
            Assert.GreaterOrEqual(db.Count, 20, "Expected at least 20 validated sample ScriptableObject levels.");

            for (int i = 0; i < db.Levels.Count; i++)
            {
                LevelData lvl = db.Levels[i];
                Assert.IsNotNull(lvl);
                Assert.IsTrue(lvl.Validate(out string err), $"Sample level {lvl.name} failed validation: {err}");

                string jsonPath = Path.GetFullPath($"Assets/Data/Levels/Samples/Json/Sample_{lvl.LevelNumber:D3}.json");
                Assert.IsTrue(File.Exists(jsonPath), $"Expected sample JSON at '{jsonPath}'.");
                string json = File.ReadAllText(jsonPath);
                Assert.IsTrue(LevelData.TryFromJson(json, out LevelDataDto dto, out string dtoErr), $"JSON parse/validate error at {jsonPath}: {dtoErr}");
                Assert.AreEqual(lvl.LevelNumber, dto.levelNumber);

                PuzzleState state = lvl.CreateStartingState();
                Assert.IsFalse(PuzzleRules.IsSolved(state));

                SolverResult solved = new PuzzleSolver().Solve(state, new SolverOptions
                {
                    Algorithm = lvl.NumberOfColors <= 4 ? SolverAlgorithm.Auto : SolverAlgorithm.AStar,
                    MaxVisitedStates = 80000,
                    TimeoutMilliseconds = 2000,
                    UseCanonicalDeduplication = true
                });

                Assert.IsTrue(solved.IsSolvable, $"Sample level {lvl.name} could not be solved by PuzzleSolver.");
                Assert.IsTrue(BatchLevelGenerator.VerifyLevelStructureAndSolution(
                    state,
                    solved,
                    lvl.NumberOfColors,
                    dto.emptyTubes,
                    lvl.TubeCapacity,
                    runIndependentSolver: false,
                    null,
                    out _,
                    out string verifyErr), $"Sample level {lvl.name} failed verification: {verifyErr}");
            }
        }
    }
}
