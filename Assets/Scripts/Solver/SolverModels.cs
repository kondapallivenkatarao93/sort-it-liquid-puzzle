using System;
using System.Collections.Generic;
using SortIt.Data;

namespace SortIt.Solver
{
    public enum SolverAlgorithm
    {
        Auto = 0,
        BFS = 1,
        AStar = 2,
        IDAStar = 3
    }

    public enum SolverStatus
    {
        Solved = 0,
        Unsolvable = 1,
        Cancelled = 2,
        NodeLimitReached = 3,
        TimedOut = 4
    }

    [Serializable]
    public sealed class SolverOptions
    {
        public SolverAlgorithm Algorithm = SolverAlgorithm.Auto;
        public int MaxVisitedStates = 150000;
        public int TimeoutMilliseconds = 5000;
        public float HeuristicWeight = 1.0f;
        public bool UseCanonicalDeduplication = true;
        public int BfsColorThreshold = 4;
        public int AsyncTimeSliceMilliseconds = 4;

        public static SolverOptions Default => new SolverOptions();

        public static SolverOptions FastHint => new SolverOptions
        {
            Algorithm = SolverAlgorithm.AStar,
            MaxVisitedStates = 120000,
            TimeoutMilliseconds = 3000,
            HeuristicWeight = 1.35f,
            UseCanonicalDeduplication = true,
            AsyncTimeSliceMilliseconds = 3
        };
    }

    [Serializable]
    public sealed class SolverStatistics
    {
        public SolverAlgorithm AlgorithmUsed;
        public SolverStatus Status;
        public int StatesExplored;
        public int StatesGenerated;
        public int DuplicateStatesPruned;
        public int MaxFrontierSize;
        public int MaxDepthReached;
        public int InitialLegalMoves;
        public double AverageBranchingFactor;
        public double ElapsedMilliseconds;
        public int SolutionLength;
    }

    public sealed class SolverResult
    {
        public bool IsSolvable => Status == SolverStatus.Solved;
        public SolverStatus Status { get; }
        public int SolutionLength => SolutionMoves.Count;
        public IReadOnlyList<PuzzleMove> SolutionMoves { get; }
        public SolverStatistics Statistics { get; }

        public SolverResult(SolverStatus status, IReadOnlyList<PuzzleMove> solutionMoves, SolverStatistics statistics)
        {
            Status = status;
            SolutionMoves = solutionMoves ?? Array.Empty<PuzzleMove>();
            Statistics = statistics ?? new SolverStatistics();
        }
    }
}
