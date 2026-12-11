using System;
using System.Collections.Generic;
using DG.Tweening;
using SortIt.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortIt.UI
{
    /// <summary>
    /// Individual interactive level tile inside LevelSelect scrollable grid displaying
    /// completed, locked, current level highlight pulse, and earned star ratings.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelSelectTileView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image currentHighlightRing;
        [SerializeField] private TMP_Text levelNumberText;
        [SerializeField] private Image lockIconImage;
        [SerializeField] private List<Image> starImages = new List<Image>(3);
        [SerializeField] private Sprite starFilledSprite;
        [SerializeField] private Sprite starEmptySprite;

        private int _levelNumber;
        private Action<int> _onSelected;
        private Tween _pulseTween;

        private void Awake()
        {
            if (button != null)
                button.onClick.AddListener(HandleClicked);
        }

        private void OnDestroy()
        {
            _pulseTween?.Kill();
        }

        public void Bind(
            int levelNumber,
            bool unlocked,
            bool isCurrent,
            LevelProgressRecord progress,
            Sprite filledStar,
            Sprite emptyStar,
            Action<int> onSelected)
        {
            _levelNumber = levelNumber;
            _onSelected = onSelected;
            if (filledStar != null) starFilledSprite = filledStar;
            if (emptyStar != null) starEmptySprite = emptyStar;

            if (button != null)
                button.interactable = unlocked;

            if (levelNumberText != null)
            {
                levelNumberText.text = levelNumber.ToString();
                levelNumberText.gameObject.SetActive(unlocked);
            }

            if (lockIconImage != null)
                lockIconImage.gameObject.SetActive(!unlocked);

            bool completed = progress != null && progress.completed;
            int stars = completed ? Mathf.Clamp(progress.stars, 0, 3) : 0;

            if (backgroundImage != null)
            {
                if (!unlocked)
                    backgroundImage.color = new Color(0.24f, 0.25f, 0.36f, 0.88f);
                else if (isCurrent)
                    backgroundImage.color = new Color(0.14f, 0.78f, 0.96f, 1f);
                else if (completed)
                    backgroundImage.color = new Color(0.18f, 0.76f, 0.56f, 1f);
                else
                    backgroundImage.color = new Color(0.32f, 0.45f, 0.85f, 1f);
            }

            _pulseTween?.Kill();
            _pulseTween = null;
            if (currentHighlightRing != null)
            {
                currentHighlightRing.gameObject.SetActive(unlocked && isCurrent);
                if (unlocked && isCurrent)
                {
                    Color ringCol = currentHighlightRing.color;
                    ringCol.a = 0.95f;
                    currentHighlightRing.color = ringCol;
                    if (Application.isPlaying)
                    {
                        _pulseTween = currentHighlightRing.DOFade(0.40f, 0.75f)
                            .SetEase(Ease.InOutSine)
                            .SetLoops(-1, LoopType.Yoyo)
                            .SetLink(currentHighlightRing.gameObject);
                    }
                }
            }

            for (int i = 0; i < starImages.Count; i++)
            {
                Image star = starImages[i];
                if (star == null) continue;
                star.gameObject.SetActive(unlocked);
                if (!unlocked) continue;

                bool active = i < stars;
                star.sprite = active ? starFilledSprite : starEmptySprite;
                star.color = active ? new Color(1f, 0.88f, 0.22f, 1f) : new Color(0.16f, 0.20f, 0.35f, 0.55f);
            }
        }

        private void HandleClicked()
        {
            _onSelected?.Invoke(_levelNumber);
        }
    }
}
