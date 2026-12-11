using System;
using DG.Tweening;
using SortIt.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SortIt.UI
{
    /// <summary>
    /// Modal Settings popup controlling persistent sound and music preferences.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SettingsPopupController : MonoBehaviour
    {
        [Header("Panel")]
        [SerializeField] private CanvasGroup overlayGroup;
        [SerializeField] private RectTransform cardTransform;

        [Header("Buttons")]
        [SerializeField] private Button soundToggleButton;
        [SerializeField] private Image soundIconImage;
        [SerializeField] private Sprite soundOnSprite;
        [SerializeField] private Sprite soundOffSprite;

        [SerializeField] private Button musicToggleButton;
        [SerializeField] private Image musicIconImage;
        [SerializeField] private Sprite musicOnSprite;
        [SerializeField] private Sprite musicOffSprite;

        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropCloseButton;

        public event Action OnClosed;

        private Tween _scaleTween;
        private Tween _fadeTween;

        private void Awake()
        {
            if (soundToggleButton != null)
                soundToggleButton.onClick.AddListener(HandleToggleSound);
            if (musicToggleButton != null)
                musicToggleButton.onClick.AddListener(HandleToggleMusic);
            if (closeButton != null)
                closeButton.onClick.AddListener(Hide);
            if (backdropCloseButton != null)
                backdropCloseButton.onClick.AddListener(Hide);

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
            RefreshIcons();

            _scaleTween?.Kill();
            _fadeTween?.Kill();

            if (overlayGroup != null)
            {
                overlayGroup.alpha = 0f;
                overlayGroup.interactable = true;
                overlayGroup.blocksRaycasts = true;
                _fadeTween = overlayGroup.DOFade(1f, 0.18f).SetUpdate(true);
            }

            if (cardTransform != null)
            {
                cardTransform.localScale = Vector3.one * 0.85f;
                _scaleTween = cardTransform.DOScale(Vector3.one, 0.24f).SetEase(Ease.OutBack).SetUpdate(true);
            }
        }

        public void Hide()
        {
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            HideImmediate();
            OnClosed?.Invoke();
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

        public void RefreshIcons()
        {
            GameBootstrapper boot = GameBootstrapper.Instance;
            bool soundOn = boot == null || boot.SaveManager.Data.soundEnabled;
            bool musicOn = boot == null || boot.SaveManager.Data.musicEnabled;

            if (soundIconImage != null)
                soundIconImage.sprite = soundOn ? soundOnSprite : soundOffSprite;
            if (musicIconImage != null)
                musicIconImage.sprite = musicOn ? musicOnSprite : musicOffSprite;

            if (soundToggleButton != null && soundToggleButton.image != null)
                soundToggleButton.image.color = soundOn ? new Color(0.22f, 0.78f, 0.56f, 1f) : new Color(0.42f, 0.44f, 0.56f, 1f);
            if (musicToggleButton != null && musicToggleButton.image != null)
                musicToggleButton.image.color = musicOn ? new Color(0.32f, 0.62f, 0.96f, 1f) : new Color(0.42f, 0.44f, 0.56f, 1f);
        }

        private void HandleToggleSound()
        {
            GameBootstrapper boot = GameBootstrapper.EnsureInitialized();
            bool next = !boot.SaveManager.Data.soundEnabled;
            boot.SaveManager.SetSoundEnabled(next);
            boot.AudioManager?.ApplySettings(next, boot.SaveManager.Data.musicEnabled);
            RefreshIcons();
            if (next)
                GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
        }

        private void HandleToggleMusic()
        {
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            GameBootstrapper boot = GameBootstrapper.EnsureInitialized();
            bool next = !boot.SaveManager.Data.musicEnabled;
            boot.SaveManager.SetMusicEnabled(next);
            boot.AudioManager?.ApplySettings(boot.SaveManager.Data.soundEnabled, next);
            RefreshIcons();
        }
    }
}
