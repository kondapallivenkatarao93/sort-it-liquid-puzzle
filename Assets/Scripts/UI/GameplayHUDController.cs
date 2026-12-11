using DG.Tweening;
using SortIt.Core;
using SortIt.Data;
using SortIt.Solver;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortIt.UI
{
    /// <summary>
    /// Interactive Gameplay HUD managing top metrics, bottom power-up buttons (Undo, Add Tube,
    /// Restart, Hint), Pause modal, and Debug Solver Statistics overlay.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameplayHUDController : MonoBehaviour
    {
        [SerializeField] private GameplayContext gameplayContext;
        [SerializeField] private PausePopupController pausePopup;

        [Header("Top Bar")]
        [SerializeField] private TMP_Text levelNumberText;
        [SerializeField] private TMP_Text movesCountText;
        [SerializeField] private TMP_Text coinsText;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button debugToggleButton;

        [Header("Bottom Action Bar")]
        [SerializeField] private Button undoButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button addTubeButton;
        [SerializeField] private Button hintButton;
        [SerializeField] private TMP_Text addTubeBadgeText;

        [Header("Hint Toast & Solver Debug")]
        [SerializeField] private GameObject hintBannerRoot;
        [SerializeField] private TMP_Text hintBannerText;
        [SerializeField] private GameObject debugPanelRoot;
        [SerializeField] private TMP_Text debugStatsText;

        private GameSession _session;
        private Tween _hintHideTween;
        private Tween _movePunchTween;
        private Tween _addTubePunchTween;
        private int _lastDisplayedMoves = -1;
        private bool _debugVisible;
        private SolverResult _lastSolverResult;

        private void Awake()
        {
            if (gameplayContext == null)
                gameplayContext = FindAnyObjectByType<GameplayContext>();

            if (pauseButton != null) pauseButton.onClick.AddListener(HandlePauseClicked);
            if (undoButton != null) undoButton.onClick.AddListener(HandleUndoClicked);
            if (restartButton != null) restartButton.onClick.AddListener(HandleRestartClicked);
            if (addTubeButton != null) addTubeButton.onClick.AddListener(HandleAddTubeClicked);
            if (hintButton != null) hintButton.onClick.AddListener(HandleHintClicked);
            if (debugToggleButton != null) debugToggleButton.onClick.AddListener(HandleDebugToggleClicked);

            if (hintBannerRoot != null) hintBannerRoot.SetActive(false);
            if (debugPanelRoot != null) debugPanelRoot.SetActive(false);

            if (gameplayContext != null)
            {
                _session = gameplayContext.GetOrCreateSession();
                _session.OnLevelLoaded += HandleLevelLoaded;
                _session.OnStateRestored += HandleStateUpdated;
                _session.OnExtraTubeAdded += HandleExtraTubeAdded;
                _session.OnHintReady += HandleHintReady;
                _session.OnHintBusyChanged += HandleHintBusyChanged;
                _session.OnPourStarted += HandlePourStarted;
            }

            GameEvents.OnStateChanged += HandleStateUpdated;
        }

        private void Start()
        {
            RefreshHud();
        }

        private void OnDestroy()
        {
            _hintHideTween?.Kill();
            _movePunchTween?.Kill();
            _addTubePunchTween?.Kill();
            GameEvents.OnStateChanged -= HandleStateUpdated;

            if (_session != null)
            {
                _session.OnLevelLoaded -= HandleLevelLoaded;
                _session.OnStateRestored -= HandleStateUpdated;
                _session.OnExtraTubeAdded -= HandleExtraTubeAdded;
                _session.OnHintReady -= HandleHintReady;
                _session.OnHintBusyChanged -= HandleHintBusyChanged;
                _session.OnPourStarted -= HandlePourStarted;
            }
        }

        public void RefreshHud()
        {
            GameBootstrapper boot = GameBootstrapper.Instance;
            if (coinsText != null && boot != null)
                coinsText.text = boot.SaveManager.Data.totalCoins.ToString();

            if (_session == null)
                return;

            LevelData level = _session.ActiveLevelData;
            int levelNum = level != null ? level.LevelNumber : 1;
            int moves = _session.MoveCount;
            int target = level != null ? level.TargetMoves : 0;

            if (levelNumberText != null)
                levelNumberText.text = $"LEVEL {levelNum}";
            if (movesCountText != null)
            {
                movesCountText.text = target > 0 ? $"MOVES {moves} / {target}" : $"MOVES {moves}";
                if (Application.isPlaying && _lastDisplayedMoves >= 0 && moves != _lastDisplayedMoves)
                {
                    _movePunchTween?.Kill();
                    movesCountText.transform.localScale = Vector3.one;
                    _movePunchTween = movesCountText.transform.DOPunchScale(Vector3.one * 0.14f, 0.22f, 4, 0.5f)
                        .SetUpdate(true)
                        .SetLink(movesCountText.gameObject);
                }
                _lastDisplayedMoves = moves;
            }

            if (undoButton != null)
                undoButton.interactable = _session.CanUndo;
            if (addTubeButton != null)
                addTubeButton.interactable = _session.CanAddExtraTube;
            if (addTubeBadgeText != null)
                addTubeBadgeText.text = _session.CanAddExtraTube ? "+1" : "USED";
            if (hintButton != null)
                hintButton.interactable = !_session.IsLevelWon && !_session.IsHintRunning && !_session.IsPourAnimating;

            RefreshDebugPanel();
        }

        private void HandleLevelLoaded(LevelData level, PuzzleState state)
        {
            _lastSolverResult = null;
            _lastDisplayedMoves = -1;
            if (hintBannerRoot != null)
                hintBannerRoot.SetActive(false);
            RefreshHud();
        }

        private void HandlePourStarted(PourExecutionRequest req)
        {
            // Keep Undo enabled during an active pour so player can cleanly abort mid-animation
            if (undoButton != null) undoButton.interactable = _session != null && _session.CanUndo;
            if (addTubeButton != null) addTubeButton.interactable = false;
            if (hintButton != null) hintButton.interactable = false;
        }

        private void HandleStateUpdated(PuzzleState state)
        {
            RefreshHud();
        }

        private void HandleExtraTubeAdded(int newIdx, PuzzleState state)
        {
            if (addTubeButton != null && Application.isPlaying)
            {
                _addTubePunchTween?.Kill();
                addTubeButton.transform.localScale = Vector3.one;
                _addTubePunchTween = addTubeButton.transform.DOPunchScale(Vector3.one * 0.14f, 0.24f, 4, 0.5f)
                    .SetUpdate(true)
                    .SetLink(addTubeButton.gameObject);
            }
            RefreshHud();
        }

        private void HandleHintBusyChanged(bool busy)
        {
            RefreshHud();
        }

        private void HandleHintReady(SolverResult result)
        {
            _lastSolverResult = result;
            RefreshDebugPanel();

            if (hintBannerRoot != null && hintBannerText != null && result != null)
            {
                if (result.IsSolvable && result.SolutionMoves.Count > 0)
                {
                    PuzzleMove first = result.SolutionMoves[0];
                    hintBannerText.text = $"HINT: Tube {first.SourceIndex + 1} -> Tube {first.DestinationIndex + 1} ({result.SolutionLength} moves left)";
                }
                else if (result.IsSolvable)
                {
                    hintBannerText.text = "Puzzle already solved!";
                }
                else
                {
                    hintBannerText.text = "No solution from this state - try Undo or Add Tube!";
                }

                hintBannerRoot.SetActive(true);
                _hintHideTween?.Kill();
                _hintHideTween = DOVirtual.DelayedCall(3.5f, () =>
                {
                    if (hintBannerRoot != null)
                        hintBannerRoot.SetActive(false);
                }).SetUpdate(true);
            }
        }

        private void HandlePauseClicked()
        {
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            pausePopup?.Show();
        }

        private void HandleUndoClicked()
        {
            _session?.TryUndo();
            RefreshHud();
        }

        private void HandleRestartClicked()
        {
            _session?.RestartLevel();
            RefreshHud();
        }

        private void HandleAddTubeClicked()
        {
            _session?.TryAddExtraTube();
            RefreshHud();
        }

        private void HandleHintClicked()
        {
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            if (_session != null && !_session.IsHintRunning)
                _ = _session.RequestHintAsync();
        }

        private void HandleDebugToggleClicked()
        {
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            _debugVisible = !_debugVisible;
            if (debugPanelRoot != null)
                debugPanelRoot.SetActive(_debugVisible);

            if (_debugVisible && _lastSolverResult == null && _session != null && !_session.IsHintRunning)
                _ = _session.RequestHintAsync();
            else
                RefreshDebugPanel();
        }

        private void RefreshDebugPanel()
        {
            if (!_debugVisible || debugStatsText == null || _session == null)
                return;

            LevelData lvl = _session.ActiveLevelData;
            string tier = lvl != null ? lvl.Difficulty.ToString() : "-";
            int colors = lvl != null ? lvl.NumberOfColors : 0;
            int opt = lvl != null ? lvl.OptimalMoves : 0;

            if (_lastSolverResult != null && _lastSolverResult.Statistics != null)
            {
                var st = _lastSolverResult.Statistics;
                debugStatsText.text =
                    $"Tier: {tier} | Colors: {colors} | Authored Optimal: {opt}\n" +
                    $"Solver ({st.AlgorithmUsed}): {_lastSolverResult.Status} in {st.SolutionLength} moves\n" +
                    $"States: {st.StatesExplored} explored, {st.DuplicateStatesPruned} pruned | {st.ElapsedMilliseconds:F2} ms";
            }
            else
            {
                debugStatsText.text =
                    $"Tier: {tier} | Colors: {colors} | Authored Optimal: {opt}\n" +
                    $"Current Moves: {_session.MoveCount} | Press HINT or toggle to solve live.";
            }
        }
    }
}
