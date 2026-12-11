using System.Collections.Generic;
using SortIt.Core;
using SortIt.Data;
using SortIt.Solver;
using UnityEngine;

namespace SortIt.Animation
{
    /// <summary>
    /// Bridges GameSession state events with TubeController visuals, TubeLayoutManager,
    /// TubeSelectionController, and PourController.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TubeBoardPresenter : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private GameplayContext gameplayContext;
        [SerializeField] private TubeController tubePrefab;
        [SerializeField] private Transform tubesContainer;
        [SerializeField] private TubeLayoutManager layoutManager;
        [SerializeField] private TubeSelectionController selectionController;
        [SerializeField] private PourController pourController;
        [SerializeField] private LiquidPaletteConfig paletteConfig;
        [SerializeField] private Camera gameplayCamera;

        private readonly List<TubeController> _activeTubes = new List<TubeController>(16);
        private GameSession _session;
        private bool _isPaused;

        public IReadOnlyList<TubeController> ActiveTubes => _activeTubes;
        public TubeSelectionController SelectionController => selectionController;
        public PourController PourController => pourController;

        private void Awake()
        {
            if (gameplayCamera == null)
                gameplayCamera = Camera.main;
            if (tubesContainer == null)
                tubesContainer = transform;
            if (layoutManager == null)
                layoutManager = GetComponent<TubeLayoutManager>() ?? gameObject.AddComponent<TubeLayoutManager>();
            if (selectionController == null)
                selectionController = GetComponent<TubeSelectionController>() ?? gameObject.AddComponent<TubeSelectionController>();
            if (pourController == null)
                pourController = GetComponent<PourController>() ?? gameObject.AddComponent<PourController>();

            if (gameplayContext == null)
                gameplayContext = FindAnyObjectByType<GameplayContext>();
            if (gameplayContext != null)
            {
                BindSession(gameplayContext.GetOrCreateSession(), paletteConfig);
                gameplayContext.OnGameplayPausedChanged += HandleGameplayPausedChanged;
            }
        }

        private void OnDestroy()
        {
            if (gameplayContext != null)
                gameplayContext.OnGameplayPausedChanged -= HandleGameplayPausedChanged;
            UnbindSession();
        }

        public void Configure(
            TubeController prefab,
            Transform container,
            LiquidPaletteConfig palette,
            PourController pourCtrl,
            TubeSelectionController selectionCtrl,
            TubeLayoutManager layoutCtrl,
            Camera cam)
        {
            if (prefab != null) tubePrefab = prefab;
            if (container != null) tubesContainer = container;
            if (palette != null) paletteConfig = palette;
            if (pourCtrl != null) pourController = pourCtrl;
            if (selectionCtrl != null) selectionController = selectionCtrl;
            if (layoutCtrl != null) layoutManager = layoutCtrl;
            if (cam != null) gameplayCamera = cam;

            if (selectionController != null && gameplayCamera != null)
                selectionController.SetCamera(gameplayCamera);
        }

        public void BindSession(GameSession session, LiquidPaletteConfig paletteOverride = null)
        {
            UnbindSession();
            if (paletteOverride != null)
                paletteConfig = paletteOverride;

            _session = session;
            if (_session == null)
                return;

            _session.SetHasVisualAnimator(true);

            _session.OnLevelLoaded += HandleLevelLoaded;
            _session.OnSelectionChanged += HandleSelectionChanged;
            _session.OnInvalidTubeTapped += HandleInvalidTubeTapped;
            _session.OnPourStarted += HandlePourStarted;
            _session.OnStateRestored += HandleStateRestored;
            _session.OnExtraTubeAdded += HandleExtraTubeAdded;
            _session.OnHintReady += HandleHintReady;

            if (selectionController != null)
                selectionController.OnTubeTapped += HandleTubeTapped;

            if (_session.CurrentState != null)
                RebuildBoard(_session.CurrentState, animateSpawn: false);
        }

        public void UnbindSession()
        {
            if (_session != null)
            {
                _session.OnLevelLoaded -= HandleLevelLoaded;
                _session.OnSelectionChanged -= HandleSelectionChanged;
                _session.OnInvalidTubeTapped -= HandleInvalidTubeTapped;
                _session.OnPourStarted -= HandlePourStarted;
                _session.OnStateRestored -= HandleStateRestored;
                _session.OnExtraTubeAdded -= HandleExtraTubeAdded;
                _session.OnHintReady -= HandleHintReady;
                _session = null;
            }

            if (selectionController != null)
                selectionController.OnTubeTapped -= HandleTubeTapped;
        }

        public TubeController GetTubeView(int index)
        {
            if ((uint)index < (uint)_activeTubes.Count)
                return _activeTubes[index];
            return null;
        }

        private void HandleTubeTapped(int tubeIndex)
        {
            if (_isPaused)
                return;
            _session?.HandleTubeTapped(tubeIndex);
        }

        private void HandleGameplayPausedChanged(bool paused)
        {
            _isPaused = paused;
            if (selectionController != null && (pourController == null || !pourController.IsPouring))
                selectionController.SetInputLocked(paused);
        }

        private void HandleHintReady(SolverResult result)
        {
            if (result == null || !result.IsSolvable || result.SolutionMoves == null || result.SolutionMoves.Count == 0)
                return;

            PuzzleMove firstMove = result.SolutionMoves[0];
            TubeController src = GetTubeView(firstMove.SourceIndex);
            TubeController dst = GetTubeView(firstMove.DestinationIndex);
            src?.PlayCompletedPulse();
            dst?.PlayCompletedPulse();
        }

        private void HandleLevelLoaded(LevelData levelData, PuzzleState state)
        {
            if (pourController != null)
                pourController.CancelAndResetAll();
            if (selectionController != null)
                selectionController.SetInputLocked(false);

            RebuildBoard(state, animateSpawn: true);
        }

        private void HandleSelectionChanged(int selectedIndex)
        {
            for (int i = 0; i < _activeTubes.Count; i++)
            {
                TubeController tube = _activeTubes[i];
                if (tube != null)
                    tube.SetSelected(i == selectedIndex, immediate: false);
            }
        }

        private void HandleInvalidTubeTapped(int tubeIndex)
        {
            TubeController tube = GetTubeView(tubeIndex);
            tube?.PlayInvalidFeedback();
        }

        private void HandlePourStarted(PourExecutionRequest req)
        {
            TubeController src = GetTubeView(req.Move.SourceIndex);
            TubeController dst = GetTubeView(req.Move.DestinationIndex);

            if (pourController == null || src == null || dst == null)
            {
                if (src != null) src.BindTubeData(req.SourceAfter, paletteConfig, true);
                if (dst != null) dst.BindTubeData(req.DestAfter, paletteConfig, true);
                _session?.CompletePendingPourAnimation();
                return;
            }

            pourController.ExecutePour(
                src,
                dst,
                req.SourceBefore,
                req.SourceAfter,
                req.DestBefore,
                req.DestAfter,
                req.Move.Amount,
                req.Move.Color,
                paletteConfig,
                () => _session?.CompletePendingPourAnimation());
        }

        private void HandleStateRestored(PuzzleState state)
        {
            if (pourController != null)
                pourController.CancelAndResetAll();
            if (selectionController != null)
                selectionController.SetInputLocked(false);

            if (state == null)
                return;

            bool layoutChanged = state.TubeCount != _activeTubes.Count;
            if (layoutChanged)
            {
                RebuildBoard(state, animateSpawn: false);
                return;
            }

            for (int i = 0; i < _activeTubes.Count; i++)
            {
                TubeController tube = _activeTubes[i];
                if (tube == null)
                    continue;
                tube.KillActiveTweens(resetToRest: true);
                tube.BindTubeData(state.GetTube(i), paletteConfig, immediate: true);
            }
        }

        private void HandleExtraTubeAdded(int newTubeIndex, PuzzleState state)
        {
            if (state == null || tubePrefab == null)
                return;

            SyncTubeInstanceCount(state.TubeCount);
            IReadOnlyList<TubeLayoutManager.LayoutSlot> slots = layoutManager.ComputeLayout(state.TubeCount, gameplayCamera);

            for (int i = 0; i < _activeTubes.Count && i < slots.Count; i++)
            {
                TubeController tube = _activeTubes[i];
                tube.Initialize(i, i * 10);
                tube.BindTubeData(state.GetTube(i), paletteConfig, immediate: true);
                bool isNew = i == newTubeIndex;
                tube.SetRestTransform(slots[i].Position, slots[i].UniformScale, immediate: isNew);
                if (isNew)
                    tube.PlaySpawnEntrance(0.02f);
            }
        }

        public void RebuildBoard(PuzzleState state, bool animateSpawn)
        {
            if (state == null || tubePrefab == null)
                return;

            SyncTubeInstanceCount(state.TubeCount);
            IReadOnlyList<TubeLayoutManager.LayoutSlot> slots = layoutManager.ComputeLayout(state.TubeCount, gameplayCamera);

            for (int i = 0; i < _activeTubes.Count && i < slots.Count; i++)
            {
                TubeController tube = _activeTubes[i];
                tube.Initialize(i, i * 10);
                tube.SetRestTransform(slots[i].Position, slots[i].UniformScale, immediate: true);
                tube.BindTubeData(state.GetTube(i), paletteConfig, immediate: true);
                if (animateSpawn)
                    tube.PlaySpawnEntrance(i * 0.035f);
            }
        }

        private void SyncTubeInstanceCount(int requiredCount)
        {
            Transform parent = tubesContainer != null ? tubesContainer : transform;

            while (_activeTubes.Count < requiredCount)
            {
                TubeController instance = Instantiate(tubePrefab, parent);
                instance.name = $"Tube_{_activeTubes.Count:D2}";
                _activeTubes.Add(instance);
            }

            while (_activeTubes.Count > requiredCount)
            {
                int lastIdx = _activeTubes.Count - 1;
                TubeController removed = _activeTubes[lastIdx];
                _activeTubes.RemoveAt(lastIdx);
                if (removed != null)
                {
                    removed.KillActiveTweens(false);
                    if (Application.isPlaying)
                        Destroy(removed.gameObject);
                    else
                        DestroyImmediate(removed.gameObject);
                }
            }
        }
    }
}
