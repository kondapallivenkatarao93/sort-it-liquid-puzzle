using System;
using System.Collections.Generic;
using SortIt.Data;
using SortIt.Puzzle;
using SortIt.Solver;

namespace SortIt.Generator
{
    /// <summary>
    /// Procedural level generator using deterministic reverse mixing from a solved state
    /// followed by structural validation, duplicate filtering, and independent solver verification.
    /// </summary>
    public sealed class LevelGenerator
    {
        private struct ReverseMove
        {
            public int FromIndex;
            public int ToIndex;
            public int Amount;
            public LiquidColor Color;
        }

        private readonly PuzzleSolver _solver;

        public LevelGenerator(PuzzleSolver solver = null)
        {
            _solver = solver ?? new PuzzleSolver();
        }

        public LevelGenerationResult Generate(LevelGenerationRequest request, HashSet<string> existingCanonicalKeys = null)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            ValidateRequest(request);

            int rejectedAlreadySolved = 0;
            int rejectedTrivial = 0;
            int rejectedInvalid = 0;
            int rejectedDuplicate = 0;
            int rejectedOutOfRange = 0;
            int rejectedUnsolvable = 0;

            var localSeen = new HashSet<string>();
            SolverOptions solverOpts = request.SolverOptions ?? new SolverOptions
            {
                Algorithm = SolverAlgorithm.Auto,
                MaxVisitedStates = 150000,
                TimeoutMilliseconds = 4000,
                HeuristicWeight = request.ColorCount >= 6 ? 1.35f : 1.0f,
                UseCanonicalDeduplication = true,
                BfsColorThreshold = 4
            };

            int attempts = Math.Max(1, request.MaxAttempts);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                int attemptSeed = unchecked(request.Seed + attempt * 7919 + request.LevelNumber * 104729);
                var rng = new Random(attemptSeed);

                PuzzleState candidate = CreateReverseMixedCandidate(
                    request.ColorCount,
                    request.EmptyTubeCount,
                    request.TubeCapacity,
                    request.ScrambleSteps,
                    rng);

                if (candidate == null || !PuzzleRules.ValidateState(candidate, out _))
                {
                    rejectedInvalid++;
                    continue;
                }

                if (PuzzleRules.IsSolved(candidate))
                {
                    rejectedAlreadySolved++;
                    continue;
                }

                if (IsTrivialBoard(candidate, request.ColorCount))
                {
                    rejectedTrivial++;
                    continue;
                }

                string canonicalKey = candidate.ComputeCanonicalKey();
                if (!localSeen.Add(canonicalKey) || (existingCanonicalKeys != null && existingCanonicalKeys.Contains(canonicalKey)))
                {
                    rejectedDuplicate++;
                    continue;
                }

                // Independent verification via PuzzleSolver
                SolverResult solverResult = _solver.Solve(candidate, solverOpts);
                if (!solverResult.IsSolvable)
                {
                    rejectedUnsolvable++;
                    continue;
                }

                int solLen = solverResult.SolutionLength;
                if (solLen < request.MinSolutionLength || solLen > request.MaxSolutionLength)
                {
                    rejectedOutOfRange++;
                    continue;
                }

                if (!VerifySolutionPlaysCleanly(candidate, solverResult.SolutionMoves))
                {
                    rejectedInvalid++;
                    continue;
                }

                DifficultyEvaluation eval = DifficultyEvaluator.Evaluate(candidate, solverResult);
                LevelDataDto dto = BuildLevelDto(request, attemptSeed, candidate, solverResult, eval);

                if (!LevelData.ValidateDto(dto, out _))
                {
                    rejectedInvalid++;
                    continue;
                }

                existingCanonicalKeys?.Add(canonicalKey);

                return new LevelGenerationResult(
                    true,
                    null,
                    dto,
                    candidate,
                    solverResult,
                    eval,
                    attempt + 1,
                    rejectedAlreadySolved,
                    rejectedTrivial,
                    rejectedInvalid,
                    rejectedDuplicate,
                    rejectedOutOfRange,
                    rejectedUnsolvable);
            }

            return new LevelGenerationResult(
                false,
                $"Failed to generate valid level within {attempts} attempts (solved={rejectedAlreadySolved}, trivial={rejectedTrivial}, invalid={rejectedInvalid}, dup={rejectedDuplicate}, range={rejectedOutOfRange}, unsolvable={rejectedUnsolvable}).",
                null,
                null,
                null,
                null,
                attempts,
                rejectedAlreadySolved,
                rejectedTrivial,
                rejectedInvalid,
                rejectedDuplicate,
                rejectedOutOfRange,
                rejectedUnsolvable);
        }

        public static LevelGenerationRequest BuildRequestForLevel(int levelNumber, LevelConfig config, int baseSeed = 10000)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            LevelConfig.ProgressionBand band = config.GetBandForLevel(levelNumber);
            var rng = new Random(unchecked(baseSeed + levelNumber * 31337));
            int colorCount = band.minColors == band.maxColors
                ? band.minColors
                : rng.Next(band.minColors, band.maxColors + 1);

            float bandSpan = Math.Max(1, band.maxLevel == int.MaxValue ? 50 : (band.maxLevel - band.minLevel + 1));
            float t = Math.Min(1f, Math.Max(0f, (levelNumber - band.minLevel) / bandSpan));
            int minSol = Math.Max(2, (int)Math.Round(band.minSolutionLength + t * 2f));
            int maxSol = Math.Max(minSol + 4, band.maxSolutionLength);

            return new LevelGenerationRequest
            {
                LevelNumber = levelNumber,
                ColorCount = colorCount,
                EmptyTubeCount = band.emptyTubes,
                TubeCapacity = config.DefaultTubeCapacity,
                ScrambleSteps = band.scrambleSteps + (int)Math.Round(t * 6f),
                MinSolutionLength = minSol,
                MaxSolutionLength = maxSol,
                TargetDifficulty = band.difficulty,
                Seed = unchecked(baseSeed + levelNumber * 1337),
                MaxAttempts = 80
            };
        }

        private static PuzzleState CreateReverseMixedCandidate(
            int colorCount,
            int emptyTubeCount,
            int tubeCapacity,
            int scrambleSteps,
            Random rng)
        {
            var availableColors = new List<LiquidColor>(8)
            {
                LiquidColor.CoralRed,
                LiquidColor.Orange,
                LiquidColor.GoldenYellow,
                LiquidColor.EmeraldGreen,
                LiquidColor.Cyan,
                LiquidColor.RoyalBlue,
                LiquidColor.Violet,
                LiquidColor.Pink
            };

            for (int i = availableColors.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (availableColors[i], availableColors[j]) = (availableColors[j], availableColors[i]);
            }

            int totalTubes = colorCount + emptyTubeCount;
            var tubes = new List<TubeData>(totalTubes);
            for (int i = 0; i < colorCount; i++)
            {
                var tube = new TubeData(i, tubeCapacity);
                tube.PushUnits(availableColors[i], tubeCapacity);
                tubes.Add(tube);
            }
            for (int i = 0; i < emptyTubeCount; i++)
            {
                tubes.Add(new TubeData(colorCount + i, tubeCapacity));
            }

            var state = new PuzzleState(tubes);

            // Designate indices [0 .. colorCount-1] as board tubes and [colorCount .. totalTubes-1] as monochrome donor buffers.
            // Phase A: Scatter 2..3 units from E distinct board tubes into the E buffer tubes so deep bottom layers get exposed.
            int buffersToSeed = Math.Min(emptyTubeCount, colorCount);
            var boardOrder = new List<int>(colorCount);
            for (int i = 0; i < colorCount; i++) boardOrder.Add(i);
            for (int i = boardOrder.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (boardOrder[i], boardOrder[j]) = (boardOrder[j], boardOrder[i]);
            }

            int minSeedPull = tubeCapacity >= 4 ? (scrambleSteps >= 12 ? 2 : 1) : 1;
            int maxSeedPull = Math.Max(1, tubeCapacity - 1);

            for (int b = 0; b < buffersToSeed; b++)
            {
                TubeData src = state.GetTube(boardOrder[b]);
                TubeData buf = state.GetTube(colorCount + b);
                int pull = rng.Next(minSeedPull, maxSeedPull + 1);
                if (tubeCapacity >= 4 && scrambleSteps >= 14 && rng.NextDouble() < 0.7)
                    pull = tubeCapacity - 1; // leave just 1 unit at bottom for maximal mixing depth
                LiquidColor c = src.PopUnits(pull);
                buf.PushUnits(c, pull);
            }

            // Phase B: Perform reverse mixing onto board tubes while keeping buffer tubes strictly monochrome.
            // Wait until buffers are ready to drain, interleaving board-to-board reverse pops first so
            // all colorCount board tubes lose monochrome units before the buffers drain back in.
            int lastFrom = -1;
            int lastTo = -1;
            int boardMixBudget = Math.Max(colorCount * 2, scrambleSteps);
            var candidates = new List<ReverseMove>(48);

            for (int step = 0; step < boardMixBudget; step++)
            {
                CollectBoardMixReverseMoves(state, colorCount, lastFrom, lastTo, candidates);
                if (candidates.Count == 0)
                {
                    CollectBoardMixReverseMoves(state, colorCount, -1, -1, candidates);
                    if (candidates.Count == 0)
                        break;
                }

                // Stop mixing into buffers prematurely if we still have unmixed full monochrome board tubes and a non-buffer move exists
                ReverseMove chosen = PickWeightedReverseMove(state, colorCount, candidates, rng);
                ApplyReverseMove(state, chosen);
                lastFrom = chosen.FromIndex;
                lastTo = chosen.ToIndex;
            }

            // Phase C: Drain all remaining monochrome buffer tubes cleanly onto non-full board tubes
            // whose top color differs from the buffer's color, ensuring all E buffer tubes end empty.
            if (!DrainBuffersCleanly(state, colorCount, rng))
                return null;

            // Extra swap cycles across empty buffers scale with color count while respecting small scramble caps.
            int extraSwaps = scrambleSteps >= 10
                ? Math.Max(colorCount >= 5 ? colorCount / 2 : 1, (scrambleSteps - colorCount) / 2)
                : Math.Max(0, (scrambleSteps - 4) / 3);
            for (int s = 0; s < extraSwaps; s++)
            {
                TryPerformBufferReshuffleCycle(state, colorCount, rng);
            }

            // Phase D: Shuffle non-empty tube positions so colors aren't strictly ordered by index
            var shuffledTubes = new List<TubeData>(totalTubes);
            var nonEmptyIndices = new List<int>(colorCount);
            for (int i = 0; i < state.TubeCount; i++)
            {
                if (!state.GetTube(i).IsEmpty)
                    nonEmptyIndices.Add(i);
            }
            for (int i = nonEmptyIndices.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (nonEmptyIndices[i], nonEmptyIndices[j]) = (nonEmptyIndices[j], nonEmptyIndices[i]);
            }

            int nextId = 0;
            for (int i = 0; i < nonEmptyIndices.Count; i++)
            {
                TubeData src = state.GetTube(nonEmptyIndices[i]);
                shuffledTubes.Add(new TubeData(nextId++, src.Capacity, src.Units));
            }
            while (shuffledTubes.Count < totalTubes)
            {
                shuffledTubes.Add(new TubeData(nextId++, tubeCapacity));
            }

            return new PuzzleState(shuffledTubes);
        }

        private static void CollectBoardMixReverseMoves(
            PuzzleState state,
            int colorCount,
            int forbiddenFrom,
            int forbiddenTo,
            List<ReverseMove> output)
        {
            output.Clear();

            for (int from = 0; from < state.TubeCount; from++)
            {
                TubeData fromTube = state.GetTube(from);
                if (fromTube.IsEmpty)
                    continue;

                bool fromIsBuffer = from >= colorCount;
                LiquidColor color = fromTube.GetTopColor();
                int cont = fromTube.GetTopContiguousCount();
                bool fromMonochrome = fromTube.IsAllSameColor();

                int minLeave = fromMonochrome ? 0 : 1;
                int maxPop = cont - minLeave;
                if (maxPop <= 0)
                    continue;

                // Only pour onto board tubes (0 .. colorCount - 1) so buffers stay strictly monochrome
                for (int to = 0; to < colorCount; to++)
                {
                    if (from == to)
                        continue;
                    if (from == forbiddenTo && to == forbiddenFrom)
                        continue;

                    TubeData toTube = state.GetTube(to);
                    if (toTube.AvailableCapacity <= 0)
                        continue;

                    if (toTube.IsEmpty || toTube.GetTopColor() != color)
                    {
                        // Reverse-pop 1..min(maxPop, avail) when creating a distinct top layer on board tube
                        int maxK = Math.Min(maxPop, toTube.AvailableCapacity);
                        for (int k = 1; k <= maxK; k++)
                        {
                            // Keep at least 1 unit in buffer if draining it now would leave other buffers trapped
                            if (fromIsBuffer && k == fromTube.FillCount && !CanSafelyEmptyBuffer(state, colorCount, from, to, color, k))
                                continue;

                            // Avoid blocking the final free slots on board tubes if a buffer still needs a different-top target
                            if (!WouldTrapRemainingBuffers(state, colorCount, from, to, color, k))
                            {
                                output.Add(new ReverseMove
                                {
                                    FromIndex = from,
                                    ToIndex = to,
                                    Amount = k,
                                    Color = color
                                });
                            }
                        }
                    }
                }
            }
        }

        private static bool CanSafelyEmptyBuffer(PuzzleState state, int colorCount, int bufIdx, int targetBoardIdx, LiquidColor bufColor, int amount)
        {
            return !WouldTrapRemainingBuffers(state, colorCount, bufIdx, targetBoardIdx, bufColor, amount);
        }

        private static bool WouldTrapRemainingBuffers(
            PuzzleState state,
            int colorCount,
            int fromIdx,
            int toIdx,
            LiquidColor movedColor,
            int amount)
        {
            // Simulate free slots per board tube after this move
            int totalBufferUnitsRemaining = 0;
            for (int b = colorCount; b < state.TubeCount; b++)
            {
                int fill = state.GetTube(b).FillCount;
                if (b == fromIdx) fill -= amount;
                totalBufferUnitsRemaining += fill;
            }

            if (totalBufferUnitsRemaining == 0)
                return false;

            // Check that every non-empty buffer color still has at least one board tube
            // with available capacity whose top != that buffer's color (or at least enough non-matching capacity).
            for (int b = colorCount; b < state.TubeCount; b++)
            {
                TubeData buf = state.GetTube(b);
                int bFill = buf.FillCount - (b == fromIdx ? amount : 0);
                if (bFill <= 0) continue;

                LiquidColor bColor = buf.GetTopColor();
                int compatibleCapacity = 0;

                for (int board = 0; board < colorCount; board++)
                {
                    TubeData bt = state.GetTube(board);
                    int avail = bt.AvailableCapacity;
                    LiquidColor top = bt.GetTopColor();
                    bool isEmpty = bt.IsEmpty;

                    if (board == fromIdx)
                    {
                        avail += amount;
                        // If board wasn't monochrome or kept >=1 unit, top stays same; if emptied, becomes empty
                        if (bt.FillCount - amount <= 0)
                            isEmpty = true;
                    }
                    else if (board == toIdx)
                    {
                        avail -= amount;
                        top = movedColor;
                        isEmpty = false;
                    }

                    if (avail > 0 && (isEmpty || top != bColor))
                        compatibleCapacity += avail;
                }

                if (compatibleCapacity < 1)
                    return true;
            }

            return false;
        }

        private static ReverseMove PickWeightedReverseMove(PuzzleState state, int colorCount, List<ReverseMove> candidates, Random rng)
        {
            int bestScore = int.MinValue;
            var bestMoves = new List<ReverseMove>(12);

            for (int i = 0; i < candidates.Count; i++)
            {
                ReverseMove m = candidates[i];
                TubeData fromTube = state.GetTube(m.FromIndex);
                TubeData toTube = state.GetTube(m.ToIndex);
                bool fromIsBuffer = m.FromIndex >= colorCount;

                int score = 0;
                // Strongly prefer breaking open untouched / multi-unit monochrome board tubes first
                if (!fromIsBuffer && fromTube.IsAllSameColor() && fromTube.FillCount >= 2) score += 18;
                else if (!fromIsBuffer) score += 6;

                // Keep single-unit bottom seeds in place so every board tube ends up deeply layered
                if (!fromIsBuffer && fromTube.FillCount == 1) score -= 14;

                // Strongly prefer 1-unit transfers so each tube gets 3-4 distinct color runs
                if (m.Amount == 1) score += 12;
                else score -= m.Amount * 3;

                // Fill emptier board tubes evenly instead of prematurely capping one tube at capacity
                score += toTube.AvailableCapacity * 3;

                if (toTube.IsAllSameColor() && !toTube.IsEmpty) score += 3;

                // Keep buffer reservoirs available until board tubes are broken apart
                if (fromIsBuffer && m.Amount == fromTube.FillCount) score -= 10;
                if (fromIsBuffer) score -= 4;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMoves.Clear();
                    bestMoves.Add(m);
                }
                else if (score == bestScore)
                {
                    bestMoves.Add(m);
                }
            }

            if (bestMoves.Count > 0 && rng.NextDouble() < 0.85)
                return bestMoves[rng.Next(bestMoves.Count)];

            return candidates[rng.Next(candidates.Count)];
        }

        private static bool DrainBuffersCleanly(PuzzleState state, int colorCount, Random rng)
        {
            int guard = 0;
            while (guard < 120)
            {
                guard++;
                int totalBufUnits = 0;
                for (int b = colorCount; b < state.TubeCount; b++)
                    totalBufUnits += state.GetTube(b).FillCount;

                if (totalBufUnits == 0)
                    return true;

                // Choose a 1-unit move from a buffer to a compatible board tube that doesn't trap remaining buffers
                var safeMoves = new List<ReverseMove>(16);
                for (int b = colorCount; b < state.TubeCount; b++)
                {
                    TubeData buf = state.GetTube(b);
                    if (buf.IsEmpty) continue;
                    LiquidColor c = buf.GetTopColor();

                    for (int board = 0; board < colorCount; board++)
                    {
                        TubeData bt = state.GetTube(board);
                        if (bt.AvailableCapacity <= 0) continue;
                        if (!bt.IsEmpty && bt.GetTopColor() == c) continue;

                        if (!WouldTrapRemainingBuffers(state, colorCount, b, board, c, 1))
                        {
                            safeMoves.Add(new ReverseMove
                            {
                                FromIndex = b,
                                ToIndex = board,
                                Amount = 1,
                                Color = c
                            });
                        }
                    }
                }

                if (safeMoves.Count > 0)
                {
                    // Prefer filling tubes with different bottom/top and keeping largest buffer drained evenly
                    ReverseMove chosen = safeMoves[rng.Next(safeMoves.Count)];
                    ApplyReverseMove(state, chosen);
                    continue;
                }

                // Fallback: allow multi-unit drain if single-unit wasn't available
                bool drainedAny = false;
                for (int b = colorCount; b < state.TubeCount && !drainedAny; b++)
                {
                    TubeData buf = state.GetTube(b);
                    if (buf.IsEmpty) continue;
                    LiquidColor c = buf.GetTopColor();

                    for (int board = 0; board < colorCount; board++)
                    {
                        TubeData bt = state.GetTube(board);
                        if (bt.AvailableCapacity > 0 && (bt.IsEmpty || bt.GetTopColor() != c))
                        {
                            ApplyReverseMove(state, new ReverseMove
                            {
                                FromIndex = b,
                                ToIndex = board,
                                Amount = 1,
                                Color = c
                            });
                            drainedAny = true;
                            break;
                        }
                    }
                }

                if (!drainedAny)
                    return false;
            }

            for (int b = colorCount; b < state.TubeCount; b++)
            {
                if (!state.GetTube(b).IsEmpty)
                    return false;
            }
            return true;
        }

        private static bool TryPerformBufferReshuffleCycle(PuzzleState state, int colorCount, Random rng)
        {
            int emptyIdx = -1;
            for (int i = colorCount; i < state.TubeCount; i++)
            {
                if (state.GetTube(i).IsEmpty)
                {
                    emptyIdx = i;
                    break;
                }
            }
            if (emptyIdx < 0)
                return false;

            var eligible = new List<int>(colorCount);
            for (int i = 0; i < colorCount; i++)
            {
                TubeData t = state.GetTube(i);
                if (!t.IsEmpty && (t.IsAllSameColor() || t.GetTopContiguousCount() >= 2))
                    eligible.Add(i);
            }
            if (eligible.Count < 2)
                return false;

            int a = eligible[rng.Next(eligible.Count)];
            int b = eligible[rng.Next(eligible.Count)];
            if (a == b) return false;

            TubeData tubeA = state.GetTube(a);
            TubeData tubeB = state.GetTube(b);
            LiquidColor colA = tubeA.GetTopColor();
            LiquidColor colB = tubeB.GetTopColor();
            if (colA == colB) return false;

            TubeData buf = state.GetTube(emptyIdx);
            tubeA.PopUnits(1);
            buf.PushUnits(colA, 1);

            tubeB.PopUnits(1);
            tubeA.PushUnits(colB, 1);

            buf.PopUnits(1);
            tubeB.PushUnits(colA, 1);
            return true;
        }

        private static void ApplyReverseMove(PuzzleState state, ReverseMove move)
        {
            TubeData from = state.GetTube(move.FromIndex);
            TubeData to = state.GetTube(move.ToIndex);
            LiquidColor popped = from.PopUnits(move.Amount);
            to.PushUnits(popped, move.Amount);
        }

        private static bool IsTrivialBoard(PuzzleState state, int colorCount)
        {
            int mixedTubes = 0;
            int totalRuns = 0;

            for (int i = 0; i < state.TubeCount; i++)
            {
                TubeData t = state.GetTube(i);
                if (t.IsEmpty) continue;
                if (!t.IsAllSameColor()) mixedTubes++;

                LiquidColor prev = LiquidColor.None;
                for (int u = 0; u < t.FillCount; u++)
                {
                    LiquidColor c = t.GetUnitAt(u);
                    if (c != prev)
                    {
                        totalRuns++;
                        prev = c;
                    }
                }
            }

            if (mixedTubes < Math.Min(2, colorCount))
                return true;

            int minExpectedRuns = colorCount + Math.Max(2, colorCount - 1);
            return totalRuns < minExpectedRuns;
        }

        private static bool VerifySolutionPlaysCleanly(PuzzleState startState, IReadOnlyList<PuzzleMove> moves)
        {
            if (moves == null || moves.Count == 0)
                return false;

            PuzzleState current = startState.Clone();
            for (int i = 0; i < moves.Count; i++)
            {
                PuzzleMove m = moves[i];
                if (!PuzzleRules.TryApplyMove(current, m.SourceIndex, m.DestinationIndex, out PuzzleState next, out _))
                    return false;
                current = next;
            }
            return PuzzleRules.IsSolved(current);
        }

        private static LevelDataDto BuildLevelDto(
            LevelGenerationRequest request,
            int seed,
            PuzzleState state,
            SolverResult solverResult,
            DifficultyEvaluation eval)
        {
            var tubes = new SerializedTubeData[state.TubeCount];
            int emptyCount = 0;
            for (int i = 0; i < state.TubeCount; i++)
            {
                TubeData t = state.GetTube(i);
                if (t.IsEmpty) emptyCount++;
                var arr = new LiquidColor[t.FillCount];
                for (int u = 0; u < t.FillCount; u++)
                    arr[u] = t.GetUnitAt(u);

                tubes[i] = new SerializedTubeData
                {
                    tubeId = t.TubeId,
                    capacity = t.Capacity,
                    units = arr
                };
            }

            var sol = new SerializedMoveData[solverResult.SolutionMoves.Count];
            for (int i = 0; i < solverResult.SolutionMoves.Count; i++)
            {
                PuzzleMove m = solverResult.SolutionMoves[i];
                sol[i] = new SerializedMoveData
                {
                    sourceIndex = m.SourceIndex,
                    destinationIndex = m.DestinationIndex,
                    amount = m.Amount,
                    color = m.Color
                };
            }

            return new LevelDataDto
            {
                schemaVersion = 1,
                levelNumber = request.LevelNumber,
                numberOfColors = request.ColorCount,
                tubeCapacity = request.TubeCapacity,
                emptyTubes = emptyCount,
                difficulty = request.TargetDifficulty,
                targetMoves = eval.RecommendedTargetMoves,
                optimalMoves = solverResult.SolutionLength,
                seed = seed,
                difficultyScore = eval.DifficultyScore,
                tubes = tubes,
                solution = sol
            };
        }

        private static void ValidateRequest(LevelGenerationRequest request)
        {
            if (request.ColorCount < 1 || request.ColorCount > 8)
                throw new ArgumentOutOfRangeException(nameof(request.ColorCount), "ColorCount must be 1..8.");
            if (request.EmptyTubeCount < 1)
                throw new ArgumentOutOfRangeException(nameof(request.EmptyTubeCount), "EmptyTubeCount must be >= 1.");
            if (request.TubeCapacity < 2)
                throw new ArgumentOutOfRangeException(nameof(request.TubeCapacity), "TubeCapacity must be >= 2.");
        }
    }
}
