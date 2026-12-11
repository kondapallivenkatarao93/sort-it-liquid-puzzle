using SortIt.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SortIt.UI
{
    /// <summary>
    /// Centralized navigation across MainMenu, Gameplay, and LevelSelect scenes.
    /// </summary>
    public static class SceneNavigator
    {
        public const string MainMenuScene = "MainMenu";
        public const string GameplayScene = "Gameplay";
        public const string LevelSelectScene = "LevelSelect";

        public static void LoadMainMenu()
        {
            Time.timeScale = 1f;
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            SceneManager.LoadScene(MainMenuScene);
        }

        public static void LoadLevelSelect()
        {
            Time.timeScale = 1f;
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            SceneManager.LoadScene(LevelSelectScene);
        }

        public static void LoadGameplay(int? overrideLevelNumber = null)
        {
            Time.timeScale = 1f;
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            if (overrideLevelNumber.HasValue && GameBootstrapper.Instance != null)
            {
                GameBootstrapper.Instance.SaveManager.SetCurrentLevel(overrideLevelNumber.Value);
                GameBootstrapper.Instance.LevelManager.TryLoadLevel(overrideLevelNumber.Value, out _, out _, out _);
            }
            SceneManager.LoadScene(GameplayScene);
        }
    }
}
