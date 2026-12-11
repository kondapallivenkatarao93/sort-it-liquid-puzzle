using System;
using SortIt.Data;
using SortIt.Solver;
using UnityEngine;

namespace SortIt.Core
{
    public enum GameSfxType
    {
        TubeSelect,
        TubeDeselect,
        PourStart,
        LiquidFlow,
        LiquidSplash,
        InvalidMove,
        Undo,
        Restart,
        AddTube,
        ButtonClick,
        TubeComplete,
        LevelComplete
    }

    public interface IGameAudioPlayer
    {
        void PlaySfx(GameSfxType sfx);
        void StartPourLoop(float durationSeconds);
        void StopPourLoop();
        void UnlockWebAudio();
    }

    public interface IVfxFeedbackPlayer
    {
        void PlaySelectionBurst(Vector3 worldPos, Color color);
        void SpawnDroplet(Vector3 worldPos, Color color);
        void PlaySplash(Vector3 worldPos, Color color, float intensity = 1f);
        void PlayTubeCompletedEffect(Vector3 worldPos, Color color);
        void PlayVictoryConfetti();
        void StopAllVfx();
    }

    /// <summary>
    /// Lightweight decoupled service registry so Core/Animation/UI stay independent of concrete implementations.
    /// </summary>
    public static class GameServices
    {
        public static IGameAudioPlayer Audio { get; set; }
        public static IVfxFeedbackPlayer Vfx { get; set; }

        public static void ClearSceneServices()
        {
            Vfx = null;
        }
    }

    /// <summary>
    /// Shared puzzle & progression events broadcast across decoupled systems.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<int> OnLevelStarted;
        public static event Action<PuzzleState> OnStateChanged;
        public static event Action<PuzzleMove> OnPourCompleted;
        public static event Action<int, int, int> OnLevelCompleted; // levelNum, movesUsed, starsEarned
        public static event Action<SolverResult> OnHintSolved;

        public static void RaiseLevelStarted(int levelNumber) => OnLevelStarted?.Invoke(levelNumber);
        public static void RaiseStateChanged(PuzzleState state) => OnStateChanged?.Invoke(state);
        public static void RaisePourCompleted(PuzzleMove move) => OnPourCompleted?.Invoke(move);
        public static void RaiseLevelCompleted(int levelNumber, int movesUsed, int stars) => OnLevelCompleted?.Invoke(levelNumber, movesUsed, stars);
        public static void RaiseHintSolved(SolverResult result) => OnHintSolved?.Invoke(result);
    }
}
