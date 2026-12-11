using System;
using System.Collections.Generic;
using SortIt.Data;
using SortIt.Puzzle;

namespace SortIt.Solver
{
    public sealed class DifficultyEvaluation
    {
        public float DifficultyScore;
        public DifficultyTier EstimatedTier;
        public int ColorCount;
        public int EmptyTubeCount;
        public int InitialLegalMoves;
        public int ColorRunCount;
        public int MixedTubeCount;
        public int OptimalMoves;
        public int RecommendedTargetMoves;
        public double AverageBranchingFactor;

        public static string GetTierDisplayName(DifficultyTier tier)
        {
            return tier == DifficultyTier.Tutorial ? "Beginner" : tier.ToString();
        }
    }

    /// <summary>
    /// Evaluates puzzle difficulty from structural complexity, branching factor, and solver metrics.
    /// </summary>
    public static class DifficultyEvaluator
    {
        public static DifficultyEvaluation Evaluate(PuzzleState state, SolverResult solverResult = null)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));

            int colorMask = 0;
            int totalRuns = 0;
            int mixedTubes = 0;
            int emptyTubes = 0;

            for (int i = 0; i < state.TubeCount; i++)
            {
                TubeData tube = state.GetTube(i);
                if (tube.IsEmpty)
                {
                    emptyTubes++;
                    continue;
                }

                if (!tube.IsAllSameColor())
                    mixedTubes++;

                LiquidColor prev = LiquidColor.None;
                for (int u = 0; u < tube.FillCount; u++)
                {
                    LiquidColor c = tube.GetUnitAt(u);
                    colorMask |= 1 << (int)c;
                    if (c != prev)
                    {
                        totalRuns++;
                        prev = c;
                    }
                }
            }

            int colorCount = 0;
            while (colorMask != 0)
            {
                colorCount += colorMask & 1;
                colorMask >>= 1;
            }

            List<PuzzleMove> initialMoves = PuzzleRules.GetLegalMoves(state);
            int optimalMoves = solverResult != null && solverResult.IsSolvable
                ? solverResult.SolutionLength
                : Math.Max(1, totalRuns - colorCount);

            double avgBranching = solverResult != null && solverResult.Statistics.AverageBranchingFactor > 0
                ? solverResult.Statistics.AverageBranchingFactor
                : initialMoves.Count;

            int partiallyFilledTubes = 0;
            for (int t = 0; t < state.Tubes.Count; t++)
            {
                TubeData tube = state.Tubes[t];
                if (PuzzleRules.GetTopColor(tube) != LiquidColor.None &&
                    PuzzleRules.GetAvailableCapacity(tube) > 0)
                {
                    partiallyFilledTubes++;
                }
            }

            long statesExplored = solverResult != null ? Math.Max(0, solverResult.Statistics.StatesExplored) : 0;
            double logSearchNodes = statesExplored > 1 ? Math.Log(statesExplored, 2.0) : 0.0;

            float excessRuns = Math.Max(0, totalRuns - colorCount);
            float branchingScore = (float)Math.Min(6.0, avgBranching) * 0.7f + (initialMoves.Count <= 2 ? 2.0f : 0f);
            float emptyAdjustment = -Math.Max(0, emptyTubes - 2) * 8.0f + (emptyTubes < 2 ? 6.0f : 0f);

            float score =
                colorCount * 3.5f +
                optimalMoves * 1.15f +
                (float)logSearchNodes * 1.9f +
                excessRuns * 0.95f +
                mixedTubes * 1.0f +
                partiallyFilledTubes * 1.5f +
                branchingScore +
                emptyAdjustment;

            score = Math.Max(1f, Math.Min(100f, score));

            DifficultyTier tier;
            if (score < 42f)
                tier = DifficultyTier.Tutorial;
            else if (score < 57f)
                tier = DifficultyTier.Easy;
            else if (score < 67f)
                tier = DifficultyTier.Medium;
            else if (score < 78f)
                tier = DifficultyTier.Hard;
            else
                tier = DifficultyTier.Expert;

            // Target moves gives comfortable 3-star par with a small buffer on complex levels
            int targetMoves = optimalMoves + Math.Max(1, optimalMoves / 6);

            return new DifficultyEvaluation
            {
                DifficultyScore = score,
                EstimatedTier = tier,
                ColorCount = colorCount,
                EmptyTubeCount = emptyTubes,
                InitialLegalMoves = initialMoves.Count,
                ColorRunCount = totalRuns,
                MixedTubeCount = mixedTubes,
                OptimalMoves = optimalMoves,
                RecommendedTargetMoves = targetMoves,
                AverageBranchingFactor = avgBranching
            };
        }
    }
}
