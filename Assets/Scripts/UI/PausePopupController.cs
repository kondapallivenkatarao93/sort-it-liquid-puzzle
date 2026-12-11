using DG.Tweening;
using SortIt.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SortIt.UI
{
    /// <summary>
    /// Interactive Pause modal overlay supporting Resume, Restart, Settings, and Home navigation.
    /// Locks gameplay board input while open.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PausePopupController : MonoBehaviour
    {
        [SerializeField] private GameplayContext gameplayContext;
        [SerializeField] private CanvasGroup overlayGroup;
        [SerializeField] private RectTransform cardTransform;
        [SerializeField] private SettingsPopupController settingsPopup;

        [Header("Buttons")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button homeButton;

        private Tween _scaleTween;
        private Tween _fadeTween;

        private void Awake()
        {
            if (gameplayContext == null)
                gameplayContext = FindAnyObjectByType<GameplayContext>();

            if (resumeButton != null) resumeButton.onClick.AddListener(HandleResume);
            if (restartButton != null) restartButton.onClick.AddListener(HandleRestart);
            if (settingsButton != null) settingsButton.onClick.AddListener(HandleOpenSettings);
            if (homeButton != null) homeButton.onClick.AddListener(HandleHome);

            HideImmediate();
        }

        private void OnDestroy()
        {
            _scaleTween?.Kill();
            _fadeTween?.Kill();
        }

        public void Show()
        {
            gameObject.SetActive(true);
            gameplayContext?.SetGameplayPaused(true);

            _scaleTween?.Kill();
            _fadeTween?.Kill();

            if (overlayGroup != null)
            {
                overlayGroup.alpha = 0f;
                overlayGroup.interactable = true;
                overlayGroup.blocksRaycasts = true;
                _fadeTween = overlayGroup.DOFade(1f, 0.16f).SetUpdate(true);
            }

            if (cardTransform != null)
            {
                cardTransform.localScale = Vector3.one * 0.85f;
                _scaleTween = cardTransform.DOScale(Vector3.one, 0.24f).SetEase(Ease.OutBack).SetUpdate(true);
            }
        }

        public void HideImmediate()
        {
            _scaleTween?.Kill();
            _fadeTween?.Kill();

            if (overlayGroup != null)
            {
                overlayGroup.alpha = 0f;
                overlayGroup.interactable = false;
                overlayGroup.blocksRaycasts = false;
            }
            gameObject.SetActive(false);
        }

        private void HandleResume()
        {
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            HideImmediate();
            gameplayContext?.SetGameplayPaused(false);
        }

        private void HandleRestart()
        {
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            HideImmediate();
            gameplayContext?.SetGameplayPaused(false);
            gameplayContext?.Session.RestartLevel();
        }

        private void HandleOpenSettings()
        {
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            settingsPopup?.Show();
        }

        private void HandleHome()
        {
            gameplayContext?.SetGameplayPaused(false);
            SceneNavigator.LoadMainMenu();
        }
    }
}
