using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using SortIt.Data;
using SortIt.Puzzle;
using SortIt.Solver;

namespace SortIt.Generator
{
    /// <summary>
    /// Runs calibrated, deterministic single and batch puzzle generation with independent solver
    /// verification, multi-factor tier enforcement, timing telemetry, and non-blocking async execution.
    /// Safe to execute off the Unity main thread (pure C#, no UnityEngine object API calls).
    /// </summary>
    public sealed class BatchLevelGenerator
    {
        private readonly LevelGenerator _generator = new LevelGenerator();

        public static LevelGenerationRequest BuildRequestForTier(
            DifficultyTier tier,
            int levelNumber,
            int seed,
            int tubeCapacity = 4,
            int emptyTubeCount = 2,
            bool enforceTier = false,
            int maxAttempts = 45,
            int solverMaxStates = 60000,
            int solverTimeoutMs = 1500)
        {
            // Keep progression bands aligned with design guidelines while letting DifficultyEvaluator
            // classify true multi-factor difficulty from solver stats and structural complexity.
            int colorCount;
            int scrambleSteps;
            int minMoves;
            int maxMoves;

            switch (tier)
            {
                case DifficultyTier.Tutorial:
                    colorCount = (levelNumber % 2 == 0) ? 2 : 3;
                    scrambleSteps = colorCount == 2 ? 9 : 13;
                    minMoves = colorCount == 2 ? 3 : 5;
                    maxMoves = 14;
                    break;
                case DifficultyTier.Easy:
                    colorCount = (levelNumber % 2 == 0) ? 3 : 4;
                    scrambleSteps = colorCount == 3 ? 16 : 19;
                    minMoves = 7;
                    maxMoves = 22;
                    break;
                case DifficultyTier.Medium:
                    colorCount = (levelNumber % 2 == 0) ? 4 : 5;
                    scrambleSteps = colorCount == 4 ? 24 : 26;
                    minMoves = 10;
                    maxMoves = 30;
                    break;
                case DifficultyTier.Hard:
                    colorCount = (levelNumber % 2 == 0) ? 5 : 6;
                    scrambleSteps = colorCount == 5 ? 30 : 34;
                    minMoves = 13;
                    maxMoves = 38;
                    break;
                default: // Expert
                    int pick = levelNumber % 3;
                    colorCount = pick == 0 ? 6 : (pick == 1 ? 7 : 8);
                    scrambleSteps = 34 + pick * 4;
                    minMoves = 16;
                    maxMoves = 54;
                    break;
            }

            if (tubeCapacity != 4)
            {
                float ratio = Math.Max(0.6f, tubeCapacity / 4f);
                scrambleSteps = Math.Max(colorCount + 2, (int)Math.Round(scrambleSteps * ratio));
                maxMoves = Math.Max(minMoves + 8, (int)Math.Round(maxMoves * ratio));
            }

            return new LevelGenerationRequest
            {
                LevelNumber = Math.Max(1, levelNumber),
                ColorCount = colorCount,
                EmptyTubeCount = Math.Max(1, emptyTubeCount),
                TubeCapacity = Math.Max(2, tubeCapacity),
                ScrambleSteps = scrambleSteps,
                MinSolutionLength = minMoves,
                MaxSolutionLength = maxMoves,
                TargetDifficulty = tier,
                Seed = seed,
                MaxAttempts = Math.Max(1, maxAttempts),
                EnforceTargetDifficultyTier = enforceTier,
                SolverOptions = new SolverOptions
                {
                    Algorithm = colorCount <= 4 ? SolverAlgorithm.Auto : SolverAlgorithm.AStar,
                    MaxVisitedStates = Math.Max(5000, solverMaxStates),
                    TimeoutMilliseconds = Math.Max(200, solverTimeoutMs),
                    UseCanonicalDeduplication = true
                }
            };
        }

        public LevelGenerationResult GenerateWithMetrics(
            LevelGenerationRequest request,
            HashSet<string> existingCanonicalKeys,
            out double generationMilliseconds,
            out double solverMilliseconds,
            out int rejectedTierMismatch)
        {
            generationMilliseconds = 0;
            solverMilliseconds = 0;
            rejectedTierMismatch = 0;

            if (request == null)
                return null;

            Stopwatch sw = Stopwatch.StartNew();

            if (!request.EnforceTargetDifficultyTier &&
                request.MinDifficultyScore <= 0f &&
                request.MaxDifficultyScore >= 100f)
            {
                LevelGenerationResult direct = _generator.Generate(request, existingCanonicalKeys);
                sw.Stop();
                generationMilliseconds = sw.Elapsed.TotalMilliseconds;
                solverMilliseconds = direct.SolverResult != null
                    ? direct.SolverResult.Statistics.ElapsedMilliseconds
                    : 0.0;
                return direct;
            }

            int totalAttempts = Math.Max(1, request.MaxAttempts);
            int usedAttempts = 0;
            int rejSolved = 0;
            int rejTrivial = 0;
            int rejInvalid = 0;
            int rejDup = 0;
            int rejRange = 0;
            int rejUnsolvable = 0;
            double totalSolverMs = 0.0;

            // Step through deterministic single-attempt seeds while preserving canonical uniqueness
            // only once a tier-matched puzzle actually succeeds.
            HashSet<string> scratchSeen = existingCanonicalKeys != null
                ? new HashSet<string>(existingCanonicalKeys, StringComparer.Ordinal)
                : null;

            LevelGenerationResult bestFallback = null;
            float bestDistance = float.MaxValue;

            for (int i = 0; i < totalAttempts; i++)
            {
                usedAttempts++;
                var singleReq = new LevelGenerationRequest
                {
                    LevelNumber = request.LevelNumber,
                    ColorCount = request.ColorCount,
                    EmptyTubeCount = request.EmptyTubeCount,
                    TubeCapacity = request.TubeCapacity,
                    ScrambleSteps = request.ScrambleSteps,
                    MinSolutionLength = request.MinSolutionLength,
                    MaxSolutionLength = request.MaxSolutionLength,
                    TargetDifficulty = request.TargetDifficulty,
                    Seed = unchecked(request.Seed + i * 7919),
                    MaxAttempts = 1,
                    SolverOptions = request.SolverOptions
                };

                LevelGenerationResult candidate = _generator.Generate(singleReq, scratchSeen);
                rejSolved += candidate.RejectedAlreadySolved;
                rejTrivial += candidate.RejectedTrivial;
                rejInvalid += candidate.RejectedInvalid;
                rejDup += candidate.RejectedDuplicate;
                rejRange += candidate.RejectedOutOfDifficultyRange;
                rejUnsolvable += candidate.RejectedUnsolvableOrTimeout;
                if (candidate.SolverResult != null)
                    totalSolverMs += candidate.SolverResult.Statistics.ElapsedMilliseconds;

                if (!candidate.Success || candidate.Difficulty == null)
                    continue;

                float score = candidate.Difficulty.DifficultyScore;
                bool scoreOk = score >= request.MinDifficultyScore && score <= request.MaxDifficultyScore;
                bool tierOk = !request.EnforceTargetDifficultyTier ||
                              candidate.Difficulty.EstimatedTier == request.TargetDifficulty;

                if (scoreOk && tierOk)
                {
                    if (existingCanonicalKeys != null && candidate.StartingState != null)
                        existingCanonicalKeys.Add(candidate.StartingState.ComputeCanonicalKey());

                    sw.Stop();
                    generationMilliseconds = sw.Elapsed.TotalMilliseconds;
                    solverMilliseconds = candidate.SolverResult != null
                        ? candidate.SolverResult.Statistics.ElapsedMilliseconds
                        : totalSolverMs;
                    return candidate;
                }

                rejectedTierMismatch++;
                float targetMidScore = GetTierMidScore(request.TargetDifficulty);
                float dist = Math.Abs(score - targetMidScore);
                if (dist < bestDistance)
                {
                    bestDistance = dist;
                    bestFallback = candidate;
                }
            }

            sw.Stop();
            generationMilliseconds = sw.Elapsed.TotalMilliseconds;
            solverMilliseconds = totalSolverMs;

            if (bestFallback != null && !request.EnforceTargetDifficultyTier)
            {
                if (existingCanonicalKeys != null && bestFallback.StartingState != null)
                    existingCanonicalKeys.Add(bestFallback.StartingState.ComputeCanonicalKey());
                return bestFallback;
            }

            return new LevelGenerationResult(
                success: false,
                failureReason: $"Failed to match tier/score constraints within {usedAttempts} attempts (tierMismatches={rejectedTierMismatch}).",
                levelDto: null,
                startingState: null,
                solverResult: null,
                difficulty: null,
                attemptsUsed: usedAttempts,
                rejectedAlreadySolved: rejSolved,
                rejectedTrivial: rejTrivial,
                rejectedInvalid: rejInvalid,
                rejectedDuplicate: rejDup,
                rejectedOutOfDifficultyRange: rejRange,
                rejectedUnsolvableOrTimeout: rejUnsolvable);
        }

        public static bool VerifyLevelStructureAndSolution(
            PuzzleState startingState,
            SolverResult primarySolverResult,
            int expectedColorCount,
            int expectedEmptyTubes,
            int expectedCapacity,
            bool runIndependentSolver,
            SolverOptions solverOptions,
            out double independentSolverMs,
            out string error)
        {
            independentSolverMs = 0.0;
            error = null;

            if (startingState == null)
            {
                error = "Starting state is null.";
                return false;
            }

            if (PuzzleRules.IsSolved(startingState))
            {
                error = "Starting state is already solved.";
                return false;
            }

            int expectedTubeCount = expectedColorCount + expectedEmptyTubes;
            if (startingState.Tubes.Count != expectedTubeCount)
            {
                error = $"Tube count mismatch: expected {expectedTubeCount}, got {startingState.Tubes.Count}.";
                return false;
            }

            var startColorCounts = new int[9];
            int startTotalUnits = 0;
            int observedEmpty = 0;
            for (int t = 0; t < startingState.Tubes.Count; t++)
            {
                TubeData tube = startingState.Tubes[t];
                if (tube.Capacity != expectedCapacity)
                {
                    error = $"Tube {t} capacity {tube.Capacity} != expected {expectedCapacity}.";
                    return false;
                }

                if (tube.FillCount < 0 || tube.FillCount > tube.Capacity)
                {
                    error = $"Tube {t} fill count {tube.FillCount} out of bounds [0, {tube.Capacity}].";
                    return false;
                }

                int avail = PuzzleRules.GetAvailableCapacity(tube);
                if (avail < 0 || avail > tube.Capacity)
                {
                    error = $"Tube {t} has invalid available capacity {avail}.";
                    return false;
                }

                for (int u = 0; u < tube.FillCount; u++)
                {
                    LiquidColor unitColor = tube.GetUnitAt(u);
                    int ci = (int)unitColor;
                    if (ci < 1 || ci > 8)
                    {
                        error = $"Tube {t} unit {u} has invalid color {unitColor}.";
                        return false;
                    }
                    startColorCounts[ci]++;
                    startTotalUnits++;
                }

                if (PuzzleRules.GetTopColor(tube) == LiquidColor.None)
                    observedEmpty++;
            }

            if (startTotalUnits != expectedColorCount * expectedCapacity)
            {
                error = $"Starting total units {startTotalUnits} != expected {expectedColorCount * expectedCapacity}.";
                return false;
            }

            int distinctStartColors = 0;
            for (int c = 1; c < startColorCounts.Length; c++)
            {
                if (startColorCounts[c] == 0) continue;
                distinctStartColors++;
                if (startColorCounts[c] != expectedCapacity)
                {
                    error = $"Color {(LiquidColor)c} has {startColorCounts[c]} units in starting state (expected {expectedCapacity}).";
                    return false;
                }
            }

            if (distinctStartColors != expectedColorCount)
            {
                error = $"Distinct color count {distinctStartColors} != expected {expectedColorCount}.";
                return false;
            }

            if (observedEmpty != expectedEmptyTubes)
            {
                error = $"Empty tube count {observedEmpty} != expected {expectedEmptyTubes}.";
                return false;
            }

            SolverResult verifyResult = primarySolverResult;
            if (runIndependentSolver)
            {
                PuzzleState verifyCopy = startingState.Clone();
                string beforeKey = verifyCopy.ComputeCanonicalKey();
                SolverOptions opts = solverOptions ?? new SolverOptions
                {
                    Algorithm = expectedColorCount <= 4 ? SolverAlgorithm.Auto : SolverAlgorithm.AStar,
                    MaxVisitedStates = 80000,
                    TimeoutMilliseconds = 2000,
                    UseCanonicalDeduplication = true
                };

                verifyResult = new PuzzleSolver().Solve(verifyCopy, opts);
                independentSolverMs = verifyResult.Statistics.ElapsedMilliseconds;

                if (verifyCopy.ComputeCanonicalKey() != beforeKey)
                {
                    error = "Solver mutated caller's starting state.";
                    return false;
                }
            }

            if (verifyResult == null || !verifyResult.IsSolvable || verifyResult.SolutionMoves == null || verifyResult.SolutionMoves.Count == 0)
            {
                error = $"Independent solver failed to solve puzzle (status={verifyResult?.Status}).";
                return false;
            }

            // Replay every move step-by-step via PuzzleRules and prove final state solves & conserves all colors.
            PuzzleState sim = startingState.Clone();
            for (int i = 0; i < verifyResult.SolutionMoves.Count; i++)
            {
                PuzzleMove move = verifyResult.SolutionMoves[i];
                if (move.SourceIndex < 0 || move.SourceIndex >= sim.Tubes.Count ||
                    move.DestinationIndex < 0 || move.DestinationIndex >= sim.Tubes.Count)
                {
                    error = $"Solution move {i} has out-of-range tube index.";
                    return false;
                }

                TubeData src = sim.Tubes[move.SourceIndex];
                TubeData dst = sim.Tubes[move.DestinationIndex];
                if (!PuzzleRules.CanPour(src, dst))
                {
                    error = $"Solution move {i} ({move}) is illegal under PuzzleRules.";
                    return false;
                }

                int calcAmount = PuzzleRules.CalculatePourAmount(src, dst);
                if (move.Amount > 0 && move.Amount != calcAmount)
                {
                    error = $"Solution move {i} amount {move.Amount} != calculated {calcAmount}.";
                    return false;
                }

                sim = PuzzleRules.ApplyMove(sim, move);

                for (int t = 0; t < sim.Tubes.Count; t++)
                {
                    if (PuzzleRules.GetAvailableCapacity(sim.Tubes[t]) < 0)
                    {
                        error = $"Tube {t} exceeded capacity at move {i}.";
                        return false;
                    }
                }
            }

            if (!PuzzleRules.IsSolved(sim))
            {
                error = "Replaying solver solution did not reach a solved state.";
                return false;
            }

            // Since PuzzleRules.ApplyMove strictly transfers existing units without creating/destroying them,
            // checking full monochrome tubes in the solved state guarantees exact color conservation.
            var colorTubeCounts = new int[9];
            int fullMonochromeTubes = 0;
            int finalEmptyTubes = 0;

            for (int t = 0; t < sim.Tubes.Count; t++)
            {
                TubeData tube = sim.Tubes[t];
                LiquidColor top = PuzzleRules.GetTopColor(tube);
                if (top == LiquidColor.None)
                {
                    finalEmptyTubes++;
                    continue;
                }

                int avail = PuzzleRules.GetAvailableCapacity(tube);
                int contig = PuzzleRules.GetTopContiguousColorCount(tube);
                if (avail != 0 || contig != expectedCapacity)
                {
                    error = $"Solved tube {t} not cleanly full monochrome (avail={avail}, contig={contig}, cap={expectedCapacity}).";
                    return false;
                }

                int colorIdx = (int)top;
                if (colorIdx < 1 || colorIdx > 8)
                {
                    error = $"Invalid color id {colorIdx} in solved tube {t}.";
                    return false;
                }

                colorTubeCounts[colorIdx]++;
                fullMonochromeTubes++;
            }

            if (fullMonochromeTubes != expectedColorCount || finalEmptyTubes != expectedEmptyTubes)
            {
                error = $"Color conservation mismatch: fullTubes={fullMonochromeTubes}/{expectedColorCount}, emptyTubes={finalEmptyTubes}/{expectedEmptyTubes}.";
                return false;
            }

            for (int c = 1; c < colorTubeCounts.Length; c++)
            {
                if (colorTubeCounts[c] > 1)
                {
                    error = $"Duplicate solved color {c} across multiple tubes.";
                    return false;
                }
            }

            return true;
        }

        public BatchGenerationReport GenerateBatch(
            BatchGenerationConfig config,
            CancellationToken cancellationToken = default,
            IProgress<BatchGenerationProgress> progress = null)
        {
            if (config == null)
                config = new BatchGenerationConfig();

            int requested = Math.Max(1, config.LevelCount);
            var report = new BatchGenerationReport
            {
                TotalRequested = requested,
                MinSolutionLength = int.MaxValue,
                MaxSolutionLength = 0
            };

            var seenKeys = config.DeduplicateCanonicalStates
                ? new HashSet<string>(StringComparer.Ordinal)
                : null;

            DifficultyTier[] allTiers =
            {
                DifficultyTier.Tutorial,
                DifficultyTier.Easy,
                DifficultyTier.Medium,
                DifficultyTier.Hard,
                DifficultyTier.Expert
            };

            for (int i = 0; i < allTiers.Length; i++)
            {
                report.TierStats[allTiers[i]] = new TierBatchStats { Tier = allTiers[i] };
            }

            double sumGenMs = 0.0;
            double sumSolverMs = 0.0;
            long sumSolLen = 0;
            long sumStatesExplored = 0;
            double sumBranching = 0.0;

            Stopwatch totalSw = Stopwatch.StartNew();

            for (int i = 0; i < requested; i++)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    report.WasCancelled = true;
                    break;
                }

                int levelNumber = config.StartLevelNumber + i;
                int levelSeed = unchecked(config.BaseSeed + i * 7919 + levelNumber * 131);

                DifficultyTier targetTier = config.Mode == BatchGenerationMode.BalancedAllTiers
                    ? allTiers[i % allTiers.Length]
                    : config.TargetDifficulty;

                LevelGenerationRequest req;
                if (config.Mode == BatchGenerationMode.BalancedAllTiers)
                {
                    req = BuildRequestForTier(
                        targetTier,
                        levelNumber,
                        levelSeed,
                        config.TubeCapacity,
                        config.EmptyTubeCount,
                        config.EnforceTargetDifficultyTier,
                        config.MaxAttemptsPerLevel,
                        config.SolverMaxStates,
                        config.SolverTimeoutMilliseconds);
                }
                else
                {
                    req = new LevelGenerationRequest
                    {
                        LevelNumber = levelNumber,
                        ColorCount = Math.Max(1, Math.Min(8, config.ColorCount)),
                        EmptyTubeCount = Math.Max(1, config.EmptyTubeCount),
                        TubeCapacity = Math.Max(2, config.TubeCapacity),
                        ScrambleSteps = Math.Max(1, config.ScrambleSteps),
                        MinSolutionLength = Math.Max(1, config.MinSolutionLength),
                        MaxSolutionLength = Math.Max(config.MinSolutionLength, config.MaxSolutionLength),
                        TargetDifficulty = config.TargetDifficulty,
                        Seed = levelSeed,
                        MaxAttempts = Math.Max(1, config.MaxAttemptsPerLevel),
                        EnforceTargetDifficultyTier = config.EnforceTargetDifficultyTier,
                        MinDifficultyScore = config.MinDifficultyScore,
                        MaxDifficultyScore = config.MaxDifficultyScore,
                        SolverOptions = new SolverOptions
                        {
                            Algorithm = config.ColorCount <= 4 ? SolverAlgorithm.Auto : SolverAlgorithm.AStar,
                            MaxVisitedStates = Math.Max(5000, config.SolverMaxStates),
                            TimeoutMilliseconds = Math.Max(200, config.SolverTimeoutMilliseconds),
                            UseCanonicalDeduplication = true
                        }
                    };
                }

                TierBatchStats tierBucket = report.TierStats[req.TargetDifficulty];
                tierBucket.Requested++;

                LevelGenerationResult res = GenerateWithMetrics(
                    req,
                    seenKeys,
                    out double genMs,
                    out double solverMs,
                    out int tierMismatchCount);

                report.TotalAttempts += res.AttemptsUsed;
                report.RejectedAlreadySolved += res.RejectedAlreadySolved;
                report.RejectedTrivial += res.RejectedTrivial;
                report.RejectedInvalid += res.RejectedInvalid;
                report.RejectedDuplicate += res.RejectedDuplicate;
                report.RejectedOutOfDifficultyRange += res.RejectedOutOfDifficultyRange;
                report.RejectedUnsolvableOrTimeout += res.RejectedUnsolvableOrTimeout;
                report.RejectedTierMismatch += tierMismatchCount;

                if (!res.Success)
                {
                    report.FailureCount++;
                    if (report.FailureMessages.Count < 30)
                        report.FailureMessages.Add($"#{levelNumber} (seed={levelSeed}, tier={DifficultyEvaluation.GetTierDisplayName(req.TargetDifficulty)}): {res.FailureReason}");
                }
                else
                {
                    report.SuccessCount++;

                    bool verified = VerifyLevelStructureAndSolution(
                        res.StartingState,
                        res.SolverResult,
                        req.ColorCount,
                        req.EmptyTubeCount,
                        req.TubeCapacity,
                        config.VerifyIndependentSolver,
                        req.SolverOptions,
                        out double verifySolverMs,
                        out string verifyErr);

                    if (verified)
                        report.VerifiedCount++;
                    else if (report.FailureMessages.Count < 30)
                        report.FailureMessages.Add($"#{levelNumber} verification error: {verifyErr}");

                    double recordedSolverMs = config.VerifyIndependentSolver && verifySolverMs > 0
                        ? verifySolverMs
                        : solverMs;

                    int partialCount = CountPartiallyFilledTubes(res.StartingState);
                    int solLen = res.SolverResult.SolutionLength;
                    int statesExplored = res.SolverResult.Statistics.StatesExplored;
                    double avgBranch = res.SolverResult.Statistics.AverageBranchingFactor;
                    DifficultyTier estTier = res.Difficulty != null ? res.Difficulty.EstimatedTier : req.TargetDifficulty;
                    float diffScore = res.Difficulty != null ? res.Difficulty.DifficultyScore : 0f;

                    sumGenMs += genMs;
                    sumSolverMs += recordedSolverMs;
                    sumSolLen += solLen;
                    sumStatesExplored += statesExplored;
                    sumBranching += avgBranch;

                    if (genMs > report.MaxGenerationMilliseconds)
                        report.MaxGenerationMilliseconds = genMs;
                    if (recordedSolverMs > report.MaxSolverMilliseconds)
                        report.MaxSolverMilliseconds = recordedSolverMs;
                    if (solLen < report.MinSolutionLength)
                        report.MinSolutionLength = solLen;
                    if (solLen > report.MaxSolutionLength)
                        report.MaxSolutionLength = solLen;

                    tierBucket.Succeeded++;
                    tierBucket.AverageScore += diffScore;
                    tierBucket.AverageMoves += solLen;
                    tierBucket.AverageSolverMs += recordedSolverMs;

                    report.Items.Add(new BatchGenerationItemResult
                    {
                        Index = i,
                        LevelNumber = levelNumber,
                        Seed = levelSeed,
                        RequestedTier = req.TargetDifficulty,
                        EstimatedTier = estTier,
                        DifficultyScore = diffScore,
                        ColorCount = req.ColorCount,
                        EmptyTubeCount = req.EmptyTubeCount,
                        TubeCapacity = req.TubeCapacity,
                        OptimalMoves = solLen,
                        StatesExplored = statesExplored,
                        AverageBranchingFactor = avgBranch,
                        GenerationMilliseconds = genMs,
                        SolverMilliseconds = solverMs,
                        VerificationSolverMilliseconds = verifySolverMs,
                        PartiallyFilledTubes = partialCount,
                        LevelDto = res.LevelDto,
                        StartingState = res.StartingState,
                        SolverResult = res.SolverResult,
                        Difficulty = res.Difficulty,
                        VerificationPassed = verified,
                        VerificationError = verifyErr
                    });
                }

                if (progress != null && ((i + 1) % 5 == 0 || i + 1 == requested))
                {
                    progress.Report(new BatchGenerationProgress
                    {
                        ProcessedCount = i + 1,
                        TotalRequested = requested,
                        SuccessCount = report.SuccessCount,
                        FailedCount = report.FailureCount,
                        VerifiedCount = report.VerifiedCount,
                        ElapsedMilliseconds = totalSw.Elapsed.TotalMilliseconds,
                        LastStatusText = $"Processed {i + 1}/{requested} ({DifficultyEvaluation.GetTierDisplayName(req.TargetDifficulty)})"
                    });
                }
            }

            totalSw.Stop();
            report.TotalElapsedMilliseconds = totalSw.Elapsed.TotalMilliseconds;

            if (report.SuccessCount > 0)
            {
                report.AverageGenerationMilliseconds = sumGenMs / report.SuccessCount;
                report.AverageSolverMilliseconds = sumSolverMs / report.SuccessCount;
                report.AverageSolutionLength = (double)sumSolLen / report.SuccessCount;
                report.AverageStatesExplored = (double)sumStatesExplored / report.SuccessCount;
                report.AverageBranchingFactor = sumBranching / report.SuccessCount;
            }
            else
            {
                report.MinSolutionLength = 0;
            }

            foreach (var kvp in report.TierStats)
            {
                TierBatchStats stats = kvp.Value;
                if (stats.Succeeded > 0)
                {
                    stats.AverageScore /= stats.Succeeded;
                    stats.AverageMoves /= stats.Succeeded;
                    stats.AverageSolverMs /= stats.Succeeded;
                }
            }

            return report;
        }

        public Task<BatchGenerationReport> GenerateBatchAsync(
            BatchGenerationConfig config,
            CancellationToken cancellationToken = default,
            IProgress<BatchGenerationProgress> progress = null)
        {
            return Task.Run(() => GenerateBatch(config, cancellationToken, progress));
        }

        private static int CountPartiallyFilledTubes(PuzzleState state)
        {
            if (state == null) return 0;
            int count = 0;
            for (int i = 0; i < state.Tubes.Count; i++)
            {
                TubeData tube = state.Tubes[i];
                if (PuzzleRules.GetTopColor(tube) != LiquidColor.None &&
                    PuzzleRules.GetAvailableCapacity(tube) > 0)
                {
                    count++;
                }
            }
            return count;
        }

        private static float GetTierMidScore(DifficultyTier tier)
        {
            switch (tier)
            {
                case DifficultyTier.Tutorial: return 32f;
                case DifficultyTier.Easy: return 50f;
                case DifficultyTier.Medium: return 62f;
                case DifficultyTier.Hard: return 72f;
                default: return 85f;
            }
        }
    }
}
