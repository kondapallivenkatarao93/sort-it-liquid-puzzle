using SortIt.Data;
using SortIt.Save;
using UnityEngine;

namespace SortIt.Core
{
    /// <summary>
    /// Persistent bootstrapper ensuring SaveManager, LevelManager, and AudioManager exist across scenes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [Header("Core Data Assets")]
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private LevelConfig levelConfig;
        [SerializeField] private LiquidPaletteConfig paletteConfig;

        [Header("Audio")]
        [SerializeField] private AudioManager audioManagerPrefabOrChild;

        public static GameBootstrapper Instance { get; private set; }

        public SaveManager SaveManager { get; private set; }
        public LevelManager LevelManager { get; private set; }
        public AudioManager AudioManager => audioManagerPrefabOrChild;
        public LiquidPaletteConfig Palette => paletteConfig;
        public LevelConfig Config => levelConfig;
        public LevelDatabase Database => levelDatabase;

        public static GameBootstrapper EnsureInitialized(
            LevelDatabase fallbackDb = null,
            LevelConfig fallbackConfig = null,
            LiquidPaletteConfig fallbackPalette = null)
        {
            if (Instance == null)
            {
                Instance = FindAnyObjectByType<GameBootstrapper>();
            }

            if (Instance != null)
            {
                Instance.ConfigureAssets(fallbackDb, fallbackConfig, fallbackPalette);
                Instance.InitializeServices();
                return Instance;
            }

            var go = new GameObject("GameBootstrapper");
            var created = go.AddComponent<GameBootstrapper>();
            created.ConfigureAssets(fallbackDb, fallbackConfig, fallbackPalette);
            created.InitializeServices();
            return created;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.targetFrameRate = -1;
#else
            Application.targetFrameRate = 60;
#endif
            InitializeServices();
        }

        public void ConfigureAssets(LevelDatabase db, LevelConfig cfg, LiquidPaletteConfig pal)
        {
            if (db != null) levelDatabase = db;
            if (cfg != null) levelConfig = cfg;
            if (pal != null) paletteConfig = pal;
        }

        public void InitializeServices()
        {
            if (SaveManager == null)
            {
                int startingCoins = levelConfig != null ? levelConfig.StartingCoins : 150;
                SaveManager = new SaveManager(defaultStartingCoins: startingCoins);
            }

            if (LevelManager == null)
            {
                LevelManager = new LevelManager(levelDatabase, levelConfig, paletteConfig, SaveManager);
            }

            if (audioManagerPrefabOrChild == null)
                audioManagerPrefabOrChild = GetComponentInChildren<AudioManager>();

            if (audioManagerPrefabOrChild != null)
            {
                audioManagerPrefabOrChild.ApplySettings(SaveManager.Data.soundEnabled, SaveManager.Data.musicEnabled);
                GameServices.Audio = audioManagerPrefabOrChild;
            }
        }
    }
}
