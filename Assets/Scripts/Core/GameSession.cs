using System;
using System.Threading;
using System.Threading.Tasks;
using SortIt.Data;
using SortIt.Puzzle;
using SortIt.Solver;
using UnityEngine;

namespace SortIt.Core
{
    public struct PourExecutionRequest
    {
        public PuzzleMove Move;
        public PuzzleState StateBefore;
        public PuzzleState StateAfter;
        public TubeData SourceBefore;
        public TubeData SourceAfter;
        public TubeData DestBefore;
        public TubeData DestAfter;
    }

    /// <summary>
    /// Platform-agnostic gameplay session state machine managing selection, validation,
    /// move commit, Undo (preserving temporary Add-a-Tube), Restart, Hints, and win evaluation.
    /// Completely decoupled from visuals and UI.
    /// </summary>
    public sealed class GameSession
    {
        private readonly LevelManager _levelManager;
        private readonly UndoManager _undoManager = new UndoManager();
        private readonly PuzzleSolver _solver = new PuzzleSolver();

        private LevelData _activeLevelData;
        private PuzzleState _initialState;
        private PuzzleState _currentState;
        private PuzzleState _pendingStateAfterPour;
        private PuzzleMove _pendingMoveAfterPour;

        private CancellationTokenSource _hintCts;
        private int _selectedTubeIndex = -1;
        private int _baseTubeCount;
        private int _extraTubesAdded;
        private bool _isPourAnimating;
        private bool _isLevelWon;
        private bool _isHintRunning;
        private bool _hasVisualAnimator;
        private float _levelStartRealtime;
        private float _lastClearDurationSeconds;

        public LevelData ActiveLevelData => _activeLevelData;
        public PuzzleState CurrentState => _currentState;
        public int SelectedTubeIndex => _selectedTubeIndex;
        public int MoveCount => _currentState != null ? _currentState.MoveCount : 0;
        public int ExtraTubesAdded => _extraTubesAdded;
        public int MaxExtraTubesAllowed => _levelManager?.Config != null ? _levelManager.Config.MaxExtraTubesPerLevel : 1;
        public bool CanAddExtraTube => !_isLevelWon && !_isPourAnimating && _currentState != null && _extraTubesAdded < MaxExtraTubesAllowed;
        public bool CanUndo => !_isLevelWon && _undoManager.CanUndo;
        public bool IsPourAnimating => _isPourAnimating;
        public bool IsLevelWon => _isLevelWon;
        public bool IsHintRunning => _isHintRunning;
        public float ElapsedLevelSeconds => _isLevelWon ? _lastClearDurationSeconds : Mathf.Max(0f, Time.realtimeSinceStartup - _levelStartRealtime);
        public int LastTargetMoves => _activeLevelData != null ? _activeLevelData.TargetMoves : 0;
        public int LastBestMoves => (_activeLevelData != null && _levelManager?.Save != null) ? (_levelManager.Save.GetProgress(_activeLevelData.LevelNumber)?.bestMoves ?? 0) : 0;

        public event Action<LevelData, PuzzleState> OnLevelLoaded;
        public event Action<int> OnSelectionChanged;
        public event Action<int> OnInvalidTubeTapped;
        public event Action<PourExecutionRequest> OnPourStarted;
        public event Action<PuzzleState> OnStateRestored;
        public event Action<int, PuzzleState> OnExtraTubeAdded;
        public event Action<int, int, int, int> OnLevelWon; // levelNumber, moves, stars, coins
        public event Action<SolverResult> OnHintReady;
        public event Action<bool> OnHintBusyChanged;

        public GameSession(LevelManager levelManager, bool hasVisualAnimator = true)
        {
            _levelManager = levelManager ?? throw new ArgumentNullException(nameof(levelManager));
            _hasVisualAnimator = hasVisualAnimator;

            int maxHistory = levelManager.Config != null ? levelManager.Config.MaxUndoHistory : 25;
            _undoManager.ConfigureMaxHistory(maxHistory);
        }

        public void SetHasVisualAnimator(bool hasAnimator)
        {
            _hasVisualAnimator = hasAnimator;
        }

        public bool StartLevel(int levelNumber)
        {
            CancelHintSearch();

            if (!_levelManager.TryLoadLevel(levelNumber, out LevelData data, out PuzzleState state, out string error))
            {
                Debug.LogError($"[GameSession] Failed to load level {levelNumber}: {error}");
                return false;
            }

            _activeLevelData = data;
            _initialState = state.Clone();
            _currentState = state.Clone();
            _pendingStateAfterPour = null;
            _baseTubeCount = _currentState.TubeCount;
            _extraTubesAdded = 0;
            _selectedTubeIndex = -1;
            _isPourAnimating = false;
            _isLevelWon = false;
            _levelStartRealtime = Time.realtimeSinceStartup;
            _lastClearDurationSeconds = 0f;

            _undoManager.Clear();
            OnLevelLoaded?.Invoke(_activeLevelData, _currentState.Clone());
            GameEvents.RaiseLevelStarted(_activeLevelData.LevelNumber);
            GameEvents.RaiseStateChanged(_currentState.Clone());
            return true;
        }

        public void HandleTubeTapped(int tubeIndex)
        {
            if (_currentState == null || _isLevelWon || _isPourAnimating)
                return;

            if ((uint)tubeIndex >= (uint)_currentState.TubeCount)
                return;

            TubeData tappedTube = _currentState.GetTube(tubeIndex);

            // Case 1: Nothing selected yet
            if (_selectedTubeIndex < 0)
            {
                if (tappedTube.IsEmpty)
                {
                    GameServices.Audio?.PlaySfx(GameSfxType.InvalidMove);
                    OnInvalidTubeTapped?.Invoke(tubeIndex);
                    return;
                }

                _selectedTubeIndex = tubeIndex;
                GameServices.Audio?.PlaySfx(GameSfxType.TubeSelect);
                OnSelectionChanged?.Invoke(_selectedTubeIndex);
                return;
            }

            // Case 2: Tapping already-selected tube deselects it
            if (_selectedTubeIndex == tubeIndex)
            {
                _selectedTubeIndex = -1;
                GameServices.Audio?.PlaySfx(GameSfxType.TubeDeselect);
                OnSelectionChanged?.Invoke(-1);
                return;
            }

            // Case 3: Attempt pour from selected tube into tapped tube
            int sourceIndex = _selectedTubeIndex;
            if (!PuzzleRules.TryApplyMove(_currentState, sourceIndex, tubeIndex, out PuzzleState nextState, out PuzzleMove move))
            {
                _selectedTubeIndex = -1;
                OnSelectionChanged?.Invoke(-1);
                GameServices.Audio?.PlaySfx(GameSfxType.InvalidMove);
                OnInvalidTubeTapped?.Invoke(tubeIndex);
                return;
            }

            // Record snapshot BEFORE applying move
            _undoManager.RecordSnapshot(_currentState, _currentState.MoveCount, move, _extraTubesAdded > 0);

            var req = new PourExecutionRequest
            {
                Move = move,
                StateBefore = _currentState.Clone(),
                StateAfter = nextState.Clone(),
                SourceBefore = _currentState.GetTube(move.SourceIndex).Clone(),
                SourceAfter = nextState.GetTube(move.SourceIndex).Clone(),
                DestBefore = _currentState.GetTube(move.DestinationIndex).Clone(),
                DestAfter = nextState.GetTube(move.DestinationIndex).Clone()
            };

            _selectedTubeIndex = -1;
            OnSelectionChanged?.Invoke(-1);

            if (_hasVisualAnimator)
            {
                _isPourAnimating = true;
                _pendingStateAfterPour = nextState;
                _pendingMoveAfterPour = move;
                OnPourStarted?.Invoke(req);
            }
            else
            {
                CommitMoveState(nextState, move);
            }
        }

        /// <summary>
        /// Called by the animation layer once the PourController animation completes cleanly.
        /// </summary>
        public void CompletePendingPourAnimation()
        {
            if (!_isPourAnimating || _pendingStateAfterPour == null)
                return;

            PuzzleState targetState = _pendingStateAfterPour;
            PuzzleMove completedMove = _pendingMoveAfterPour;
            _pendingStateAfterPour = null;
            _pendingMoveAfterPour = default;
            _isPourAnimating = false;

            CommitMoveState(targetState, completedMove);
        }

        public bool TryUndo()
        {
            if (!CanUndo)
                return false;

            CancelHintSearch();
            if (!_undoManager.TryUndo(out PuzzleSnapshot snapshot))
                return false;

            // Safely cancel any active in-flight pour animation before restoring snapshot state
            _isPourAnimating = false;
            _pendingStateAfterPour = null;
            _pendingMoveAfterPour = default;

            PuzzleState restored = snapshot.State.Clone();
            EnsureAttemptExtraTubes(restored);

            _currentState = restored;
            _selectedTubeIndex = -1;
            _isLevelWon = PuzzleRules.IsSolved(_currentState);

            GameServices.Audio?.PlaySfx(GameSfxType.Undo);
            OnSelectionChanged?.Invoke(-1);
            OnStateRestored?.Invoke(_currentState.Clone());
            GameEvents.RaiseStateChanged(_currentState.Clone());
            return true;
        }

        /// <summary>
        /// Safely cancels any active pour animation and resets the current level attempt from scratch.
        /// Removes temporary extra tubes and clears undo history.
        /// </summary>
        public void RestartLevel()
        {
            if (_initialState == null || _activeLevelData == null)
                return;

            CancelHintSearch();
            _isPourAnimating = false;
            _pendingStateAfterPour = null;
            _pendingMoveAfterPour = default;
            _isLevelWon = false;
            _selectedTubeIndex = -1;
            _extraTubesAdded = 0;
            _levelStartRealtime = Time.realtimeSinceStartup;
            _lastClearDurationSeconds = 0f;
            _undoManager.Clear();

            _currentState = _initialState.Clone();

            GameServices.Audio?.PlaySfx(GameSfxType.Restart);
            OnSelectionChanged?.Invoke(-1);
            OnStateRestored?.Invoke(_currentState.Clone());
            GameEvents.RaiseStateChanged(_currentState.Clone());
        }

        public bool TryAddExtraTube()
        {
            if (!CanAddExtraTube)
                return false;

            int cap = _activeLevelData != null ? _activeLevelData.TubeCapacity : 4;
            int newIndex = _currentState.AddEmptyTube(cap);
            _extraTubesAdded++;
            _selectedTubeIndex = -1;

            GameServices.Audio?.PlaySfx(GameSfxType.AddTube);
            OnSelectionChanged?.Invoke(-1);
            OnExtraTubeAdded?.Invoke(newIndex, _currentState.Clone());
            GameEvents.RaiseStateChanged(_currentState.Clone());
            return true;
        }

        public async Task<SolverResult> RequestHintAsync()
        {
            if (_currentState == null || _isLevelWon || _isHintRunning)
                return default;

            CancelHintSearch();
            CancellationTokenSource localCts = new CancellationTokenSource();
            _hintCts = localCts;
            _isHintRunning = true;
            OnHintBusyChanged?.Invoke(true);

            PuzzleState solveCopy = _currentState.Clone();
            var options = new SolverOptions
            {
                Algorithm = SolverAlgorithm.Auto,
                MaxVisitedStates = 150000,
                TimeoutMilliseconds = 3500,
                UseCanonicalDeduplication = true
            };

            try
            {
                SolverResult result = await _solver.SolveAsync(solveCopy, options, localCts.Token);
                OnHintReady?.Invoke(result);
                GameEvents.RaiseHintSolved(result);
                return result;
            }
            catch (OperationCanceledException)
            {
                return default;
            }
            finally
            {
                _isHintRunning = false;
                if (_hintCts == localCts)
                    _hintCts = null;
                localCts.Dispose();
                OnHintBusyChanged?.Invoke(false);
            }
        }

        public void CancelHintSearch()
        {
            if (_hintCts != null)
            {
                _hintCts.Cancel();
                _hintCts = null;
            }
        }

        private void CommitMoveState(PuzzleState nextState, PuzzleMove move)
        {
            _currentState = nextState;
            GameEvents.RaisePourCompleted(move);
            GameEvents.RaiseStateChanged(_currentState.Clone());

            if (PuzzleRules.IsSolved(_currentState) && !_isLevelWon)
            {
                _isLevelWon = true;
                _lastClearDurationSeconds = Mathf.Max(0f, Time.realtimeSinceStartup - _levelStartRealtime);
                int levelNum = _activeLevelData != null ? _activeLevelData.LevelNumber : _levelManager.ActiveLevelNumber;
                int targetMoves = _activeLevelData != null ? _activeLevelData.TargetMoves : Mathf.Max(1, _currentState.MoveCount);
                int stars = _levelManager.CalculateStars(_currentState.MoveCount, targetMoves);
                int coins = _levelManager.CalculateRewardCoins(stars);

                _levelManager.Save.RecordLevelCompletion(levelNum, _currentState.MoveCount, stars, coins);
                GameServices.Audio?.PlaySfx(GameSfxType.LevelComplete);
                GameServices.Vfx?.PlayVictoryConfetti();
                OnLevelWon?.Invoke(levelNum, _currentState.MoveCount, stars, coins);
                GameEvents.RaiseLevelCompleted(levelNum, _currentState.MoveCount, stars);
            }
        }

        private void EnsureAttemptExtraTubes(PuzzleState state)
        {
            if (state == null)
                return;

            int desiredCount = _baseTubeCount + _extraTubesAdded;
            int cap = _activeLevelData != null ? _activeLevelData.TubeCapacity : 4;
            while (state.TubeCount < desiredCount)
                state.AddEmptyTube(cap);
        }
    }
}
