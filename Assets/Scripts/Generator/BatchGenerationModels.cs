using System;
using System.Collections.Generic;
using SortIt.Data;
using SortIt.Solver;

namespace SortIt.Generator
{
    public enum BatchGenerationMode
    {
        BalancedAllTiers = 0,
        CustomSingleProfile = 1
    }

    [Serializable]
    public sealed class BatchGenerationConfig
    {
        public BatchGenerationMode Mode = BatchGenerationMode.BalancedAllTiers;
        public int LevelCount = 1000;
        public int BaseSeed = 54321;
        public int StartLevelNumber = 1;
        public int MaxAttemptsPerLevel = 45;
        public bool DeduplicateCanonicalStates = true;
        public bool EnforceTargetDifficultyTier = false;
        public bool VerifyIndependentSolver = true;

        // CustomSingleProfile settings
        public int ColorCount = 4;
        public int EmptyTubeCount = 2;
        public int TubeCapacity = 4;
        public int ScrambleSteps = 20;
        public int MinSolutionLength = 6;
        public int MaxSolutionLength = 28;
        public DifficultyTier TargetDifficulty = DifficultyTier.Easy;
        public float MinDifficultyScore = 0f;
        public float MaxDifficultyScore = 100f;
        public int SolverMaxStates = 60000;
        public int SolverTimeoutMilliseconds = 1500;
    }

    public sealed class BatchGenerationProgress
    {
        public int ProcessedCount;
        public int TotalRequested;
        public int SuccessCount;
        public int FailedCount;
        public int VerifiedCount;
        public double ElapsedMilliseconds;
        public string LastStatusText;
    }

    public sealed class BatchGenerationItemResult
    {
        public int Index;
        public int LevelNumber;
        public int Seed;
        public DifficultyTier RequestedTier;
        public DifficultyTier EstimatedTier;
        public float DifficultyScore;
        public int ColorCount;
        public int EmptyTubeCount;
        public int TubeCapacity;
        public int OptimalMoves;
        public int StatesExplored;
        public double AverageBranchingFactor;
        public double GenerationMilliseconds;
        public double SolverMilliseconds;
        public double VerificationSolverMilliseconds;
        public int PartiallyFilledTubes;
        public LevelDataDto LevelDto;
        public PuzzleState StartingState;
        public SolverResult SolverResult;
        public DifficultyEvaluation Difficulty;
        public bool VerificationPassed;
        public string VerificationError;
    }

    public sealed class TierBatchStats
    {
        public DifficultyTier Tier;
        public int Requested;
        public int Succeeded;
        public double AverageScore;
        public double AverageMoves;
        public double AverageSolverMs;
    }

    public sealed class BatchGenerationReport
    {
        public int TotalRequested;
        public int SuccessCount;
        public int FailureCount;
        public int VerifiedCount;
        public int TotalAttempts;
        public int RejectedAlreadySolved;
        public int RejectedTrivial;
        public int RejectedInvalid;
        public int RejectedDuplicate;
        public int RejectedOutOfDifficultyRange;
        public int RejectedUnsolvableOrTimeout;
        public int RejectedTierMismatch;

        public double TotalElapsedMilliseconds;
        public double AverageGenerationMilliseconds;
        public double MaxGenerationMilliseconds;
        public double AverageSolverMilliseconds;
        public double MaxSolverMilliseconds;
        public int MinSolutionLength;
        public int MaxSolutionLength;
        public double AverageSolutionLength;
        public double AverageStatesExplored;
        public double AverageBranchingFactor;
        public bool WasCancelled;

        public List<BatchGenerationItemResult> Items = new List<BatchGenerationItemResult>();
        public List<string> FailureMessages = new List<string>();
        public Dictionary<DifficultyTier, TierBatchStats> TierStats = new Dictionary<DifficultyTier, TierBatchStats>();

        public double SuccessRatePercent => TotalRequested > 0
            ? (SuccessCount * 100.0) / TotalRequested
            : 0.0;

        public int TotalRejections =>
            RejectedAlreadySolved +
            RejectedTrivial +
            RejectedInvalid +
            RejectedDuplicate +
            RejectedOutOfDifficultyRange +
            RejectedUnsolvableOrTimeout +
            RejectedTierMismatch;
    }
}
