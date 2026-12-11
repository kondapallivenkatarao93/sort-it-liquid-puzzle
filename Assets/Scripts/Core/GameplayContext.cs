using System;
using SortIt.Data;
using UnityEngine;

namespace SortIt.Core
{
    /// <summary>
    /// Scene-level coordinator for Gameplay.unity creating and exposing GameSession
    /// independently of Animation and UI assemblies.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class GameplayContext : MonoBehaviour
    {
        [Header("Fallback Configs (used if Gameplay launched directly)")]
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private LevelConfig levelConfig;
        [SerializeField] private LiquidPaletteConfig paletteConfig;

        private GameSession _session;
        private bool _isGameplayPaused;
        private bool _startedInitialLevel;

        public GameSession Session => GetOrCreateSession();
        public bool IsGameplayPaused => _isGameplayPaused;

        public event Action<bool> OnGameplayPausedChanged;

        private void Awake()
        {
            GetOrCreateSession();
        }

        private void Start()
        {
            if (!_startedInitialLevel)
            {
                _startedInitialLevel = true;
                GameBootstrapper boot = GameBootstrapper.EnsureInitialized(levelDatabase, levelConfig, paletteConfig);
                int levelToPlay = boot.LevelManager.ActiveLevelNumber;
                GetOrCreateSession().StartLevel(levelToPlay);
            }
        }

        private void OnDestroy()
        {
            _session?.CancelHintSearch();
            GameServices.ClearSceneServices();
        }

        public GameSession GetOrCreateSession()
        {
            if (_session != null)
                return _session;

            GameBootstrapper boot = GameBootstrapper.EnsureInitialized(levelDatabase, levelConfig, paletteConfig);
            _session = new GameSession(boot.LevelManager, hasVisualAnimator: true);
            return _session;
        }

        public void ConfigureFallbackAssets(LevelDatabase db, LevelConfig cfg, LiquidPaletteConfig pal)
        {
            if (db != null) levelDatabase = db;
            if (cfg != null) levelConfig = cfg;
            if (pal != null) paletteConfig = pal;
        }

        public void SetGameplayPaused(bool paused)
        {
            if (_isGameplayPaused == paused)
                return;

            _isGameplayPaused = paused;
            OnGameplayPausedChanged?.Invoke(paused);
        }
    }
}
