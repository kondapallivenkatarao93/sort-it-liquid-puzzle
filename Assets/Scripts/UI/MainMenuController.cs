using System;
using DG.Tweening;
using SortIt.Core;
using SortIt.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortIt.UI
{
    /// <summary>
    /// Controls MainMenu.unity interactive controls: Play, Level Select, Settings, Sound/Music toggles,
    /// and Daily Reward chest.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenuController : MonoBehaviour
    {
        [Header("Bootstrapper Fallbacks")]
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private LevelConfig levelConfig;
        [SerializeField] private LiquidPaletteConfig paletteConfig;

        [Header("UI Elements")]
        [SerializeField] private RectTransform logoTransform;
        [SerializeField] private TMP_Text coinsText;
        [SerializeField] private TMP_Text starsText;
        [SerializeField] private TMP_Text playLevelBadgeText;
        [SerializeField] private Button playButton;
        [SerializeField] private Button levelsButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button soundButton;
        [SerializeField] private Image soundIcon;
        [SerializeField] private Sprite soundOnSprite;
        [SerializeField] private Sprite soundOffSprite;
        [SerializeField] private Button musicButton;
        [SerializeField] private Image musicIcon;
        [SerializeField] private Sprite musicOnSprite;
        [SerializeField] private Sprite musicOffSprite;
        [SerializeField] private Button dailyRewardButton;
        [SerializeField] private TMP_Text dailyRewardLabel;
        [SerializeField] private SettingsPopupController settingsPopup;

        private Tween _logoFloatTween;
        private Tween _coinsPunchTween;
        private Sequence _entranceSequence;

        private void Awake()
        {
            GameBootstrapper.EnsureInitialized(levelDatabase, levelConfig, paletteConfig);

            if (playButton != null)
            {
                playButton.onClick.AddListener(HandlePlayClicked);
                var anim = playButton.GetComponent<UIButtonAnimator>() ?? playButton.gameObject.AddComponent<UIButtonAnimator>();
                anim.Configure(true);
            }
            if (levelsButton != null) levelsButton.onClick.AddListener(HandleLevelsClicked);
            if (settingsButton != null) settingsButton.onClick.AddListener(HandleSettingsClicked);
            if (soundButton != null) soundButton.onClick.AddListener(HandleSoundToggle);
            if (musicButton != null) musicButton.onClick.AddListener(HandleMusicToggle);
            if (dailyRewardButton != null) dailyRewardButton.onClick.AddListener(HandleDailyRewardClicked);
            if (settingsPopup != null) settingsPopup.OnClosed += RefreshUI;
        }

        private void Start()
        {
            RefreshUI();

            if (logoTransform != null && Application.isPlaying)
            {
                Vector2 basePos = logoTransform.anchoredPosition;
                _logoFloatTween = logoTransform.DOAnchorPosY(basePos.y + 12f, 1.8f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetLink(gameObject);
            }

            if (Application.isPlaying)
            {
                AnimateEntranceButtons();
            }
        }

        private void OnDestroy()
        {
            _logoFloatTween?.Kill();
            _coinsPunchTween?.Kill();
            _entranceSequence?.Kill();
            if (settingsPopup != null)
                settingsPopup.OnClosed -= RefreshUI;
        }

        private void AnimateEntranceButtons()
        {
            Button[] animatedButtons = { playButton, levelsButton, dailyRewardButton, soundButton, musicButton, settingsButton };
            _entranceSequence = DOTween.Sequence().SetLink(gameObject);

            for (int i = 0; i < animatedButtons.Length; i++)
            {
                Button b = animatedButtons[i];
                if (b == null || !b.gameObject.activeInHierarchy)
                    continue;
                Transform t = b.transform;
                t.localScale = Vector3.one * 0.86f;
                _entranceSequence.Insert(i * 0.045f, t.DOScale(Vector3.one, 0.28f).SetEase(Ease.OutBack));
            }
        }

        public void RefreshUI()
        {
            GameBootstrapper boot = GameBootstrapper.EnsureInitialized(levelDatabase, levelConfig, paletteConfig);
            var save = boot.SaveManager;
            var data = save.Data;

            if (coinsText != null)
                coinsText.text = data.totalCoins.ToString();
            if (starsText != null)
                starsText.text = save.GetTotalStarsEarned().ToString();
            if (playLevelBadgeText != null)
                playLevelBadgeText.text = $"PLAY LEVEL {data.currentLevelNumber}";

            if (soundIcon != null)
                soundIcon.sprite = data.soundEnabled ? soundOnSprite : soundOffSprite;
            if (musicIcon != null)
                musicIcon.sprite = data.musicEnabled ? musicOnSprite : musicOffSprite;

            if (soundButton != null && soundButton.image != null)
                soundButton.image.color = data.soundEnabled ? new Color(0.20f, 0.76f, 0.56f, 1f) : new Color(0.38f, 0.42f, 0.54f, 1f);
            if (musicButton != null && musicButton.image != null)
                musicButton.image.color = data.musicEnabled ? new Color(0.32f, 0.62f, 0.96f, 1f) : new Color(0.38f, 0.42f, 0.54f, 1f);

            bool rewardAvailable = save.CanClaimDailyReward(DateTime.UtcNow);
            if (dailyRewardButton != null)
                dailyRewardButton.interactable = rewardAvailable;
            if (dailyRewardLabel != null)
                dailyRewardLabel.text = rewardAvailable ? "DAILY +100" : "CLAIMED";
        }

        private void HandlePlayClicked()
        {
            GameServices.Audio?.UnlockWebAudio();
            GameBootstrapper boot = GameBootstrapper.EnsureInitialized();
            SceneNavigator.LoadGameplay(boot.SaveManager.Data.currentLevelNumber);
        }

        private void HandleLevelsClicked()
        {
            GameServices.Audio?.UnlockWebAudio();
            SceneNavigator.LoadLevelSelect();
        }

        private void HandleSettingsClicked()
        {
            GameServices.Audio?.UnlockWebAudio();
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            settingsPopup?.Show();
        }

        private void HandleSoundToggle()
        {
            GameServices.Audio?.UnlockWebAudio();
            GameBootstrapper boot = GameBootstrapper.EnsureInitialized();
            bool next = !boot.SaveManager.Data.soundEnabled;
            boot.SaveManager.SetSoundEnabled(next);
            boot.AudioManager?.ApplySettings(next, boot.SaveManager.Data.musicEnabled);
            RefreshUI();
            if (next)
                GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
        }

        private void HandleMusicToggle()
        {
            GameServices.Audio?.UnlockWebAudio();
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            GameBootstrapper boot = GameBootstrapper.EnsureInitialized();
            bool next = !boot.SaveManager.Data.musicEnabled;
            boot.SaveManager.SetMusicEnabled(next);
            boot.AudioManager?.ApplySettings(boot.SaveManager.Data.soundEnabled, next);
            RefreshUI();
        }

        private void HandleDailyRewardClicked()
        {
            GameServices.Audio?.UnlockWebAudio();
            GameBootstrapper boot = GameBootstrapper.EnsureInitialized();
            if (boot.SaveManager.TryClaimDailyReward(DateTime.UtcNow, 100))
            {
                GameServices.Audio?.PlaySfx(GameSfxType.AddTube);
                RefreshUI();
                if (coinsText != null)
                {
                    _coinsPunchTween?.Kill();
                    _coinsPunchTween = coinsText.transform.DOPunchScale(Vector3.one * 0.2f, 0.3f, 4, 0.5f)
                        .SetLink(coinsText.gameObject);
                }
            }
        }
    }
}
