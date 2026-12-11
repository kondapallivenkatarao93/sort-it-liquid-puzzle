using System;
using SortIt.Data;
using SortIt.Solver;

namespace SortIt.Generator
{
    [Serializable]
    public sealed class LevelGenerationRequest
    {
        public int LevelNumber = 1;
        public int ColorCount = 4;
        public int EmptyTubeCount = 2;
        public int TubeCapacity = 4;
        public int ScrambleSteps = 20;
        public int MinSolutionLength = 6;
        public int MaxSolutionLength = 25;
        public DifficultyTier TargetDifficulty = DifficultyTier.Easy;
        public int Seed = 12345;
        public int MaxAttempts = 60;
        public SolverOptions SolverOptions = null;
        public bool EnforceTargetDifficultyTier = false;
        public float MinDifficultyScore = 0f;
        public float MaxDifficultyScore = 100f;
    }

    public sealed class LevelGenerationResult
    {
        public bool Success { get; }
        public string FailureReason { get; }
        public LevelDataDto LevelDto { get; }
        public PuzzleState StartingState { get; }
        public SolverResult SolverResult { get; }
        public DifficultyEvaluation Difficulty { get; }
        public int AttemptsUsed { get; }
        public int RejectedAlreadySolved { get; }
        public int RejectedTrivial { get; }
        public int RejectedInvalid { get; }
        public int RejectedDuplicate { get; }
        public int RejectedOutOfDifficultyRange { get; }
        public int RejectedUnsolvableOrTimeout { get; }

        public LevelGenerationResult(
            bool success,
            string failureReason,
            LevelDataDto levelDto,
            PuzzleState startingState,
            SolverResult solverResult,
            DifficultyEvaluation difficulty,
            int attemptsUsed,
            int rejectedAlreadySolved,
            int rejectedTrivial,
            int rejectedInvalid,
            int rejectedDuplicate,
            int rejectedOutOfDifficultyRange,
            int rejectedUnsolvableOrTimeout)
        {
            Success = success;
            FailureReason = failureReason;
            LevelDto = levelDto;
            StartingState = startingState;
            SolverResult = solverResult;
            Difficulty = difficulty;
            AttemptsUsed = attemptsUsed;
            RejectedAlreadySolved = rejectedAlreadySolved;
            RejectedTrivial = rejectedTrivial;
            RejectedInvalid = rejectedInvalid;
            RejectedDuplicate = rejectedDuplicate;
            RejectedOutOfDifficultyRange = rejectedOutOfDifficultyRange;
            RejectedUnsolvableOrTimeout = rejectedUnsolvableOrTimeout;
        }
    }
}
