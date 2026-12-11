using System.Collections.Generic;
using SortIt.Core;
using SortIt.Data;
using SortIt.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortIt.UI
{
    /// <summary>
    /// Populates the scrollable Level Select grid with completed, current, locked states, and star ratings.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelSelectController : MonoBehaviour
    {
        [Header("Bootstrapper Fallbacks")]
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private LevelConfig levelConfig;
        [SerializeField] private LiquidPaletteConfig paletteConfig;

        [Header("UI Elements")]
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private Transform gridContent;
        [SerializeField] private LevelSelectTileView tilePrefab;
        [SerializeField] private TMP_Text starsSummaryText;
        [SerializeField] private TMP_Text coinsSummaryText;
        [SerializeField] private Button backButton;
        [SerializeField] private Sprite starFilledSprite;
        [SerializeField] private Sprite starEmptySprite;

        private readonly List<LevelSelectTileView> _spawnedTiles = new List<LevelSelectTileView>(64);

        private void Awake()
        {
            GameBootstrapper.EnsureInitialized(levelDatabase, levelConfig, paletteConfig);
            if (backButton != null)
                backButton.onClick.AddListener(HandleBackClicked);
        }

        private void Start()
        {
            PopulateGrid();
        }

        public void PopulateGrid()
        {
            GameBootstrapper boot = GameBootstrapper.EnsureInitialized(levelDatabase, levelConfig, paletteConfig);
            SaveManager save = boot.SaveManager;
            int totalLevels = Mathf.Max(60, Mathf.Max(boot.LevelManager.MaxAuthoredLevelCount, save.Data.highestUnlockedLevel + 5));

            if (starsSummaryText != null)
                starsSummaryText.text = $"{save.GetTotalStarsEarned()} / {totalLevels * 3}";
            if (coinsSummaryText != null)
                coinsSummaryText.text = save.Data.totalCoins.ToString();

            if (gridContent == null || tilePrefab == null)
                return;

            while (_spawnedTiles.Count < totalLevels)
            {
                LevelSelectTileView tile = Instantiate(tilePrefab, gridContent);
                tile.gameObject.SetActive(true);
                _spawnedTiles.Add(tile);
            }

            for (int i = 0; i < totalLevels; i++)
            {
                int levelNum = i + 1;
                bool unlocked = save.IsLevelUnlocked(levelNum);
                bool isCurrent = levelNum == save.Data.highestUnlockedLevel;
                LevelProgressRecord progress = save.GetProgress(levelNum);
                _spawnedTiles[i].Bind(
                    levelNum,
                    unlocked,
                    isCurrent,
                    progress,
                    starFilledSprite,
                    starEmptySprite,
                    HandleTileSelected);
            }

            // Frame current unlocked level cleanly without clipping Row 1 for early levels
            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                int cols = 4;
                int totalRows = Mathf.Max(1, Mathf.CeilToInt((float)totalLevels / cols));
                int currentRow = Mathf.Clamp((save.Data.highestUnlockedLevel - 1) / cols, 0, totalRows - 1);
                float normalizedFromTop = currentRow <= 2
                    ? 1f
                    : Mathf.Clamp01(1f - ((float)(currentRow - 1) / Mathf.Max(1, totalRows - 4)));
                scrollRect.verticalNormalizedPosition = normalizedFromTop;
            }
        }

        private void HandleTileSelected(int levelNumber)
        {
            GameBootstrapper boot = GameBootstrapper.EnsureInitialized();
            if (!boot.SaveManager.IsLevelUnlocked(levelNumber))
                return;

            SceneNavigator.LoadGameplay(levelNumber);
        }

        private void HandleBackClicked()
        {
            SceneNavigator.LoadMainMenu();
        }
    }
}
