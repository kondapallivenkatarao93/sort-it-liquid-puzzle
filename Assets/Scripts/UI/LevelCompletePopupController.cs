using System.Collections.Generic;
using DG.Tweening;
using SortIt.Core;
using SortIt.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortIt.UI
{
    /// <summary>
    /// Animated Level Complete popup presenting three-star celebration choreography,
    /// performance statistics (moves vs par, time, best moves), animated reward display,
    /// and Next Level, Home, Levels, and Replay actions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelCompletePopupController : MonoBehaviour
    {
        [SerializeField] private GameplayContext gameplayContext;
        [SerializeField] private CanvasGroup overlayGroup;
        [SerializeField] private RectTransform cardTransform;

        [Header("Texts")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private TMP_Text movesText;
        [SerializeField] private TMP_Text performanceStatsText;
        [SerializeField] private TMP_Text rewardText;

        [Header("Stars")]
        [SerializeField] private List<Image> starImages = new List<Image>(3);
        [SerializeField] private Sprite starFilledSprite;
        [SerializeField] private Sprite starEmptySprite;

        [Header("Buttons")]
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private Button levelSelectButton;
        [SerializeField] private Button replayButton;

        private readonly List<Tween> _starTweens = new List<Tween>(8);
        private Tween _scaleTween;
        private Tween _fadeTween;
        private Tween _rewardTween;
        private GameSession _boundSession;
        private int _completedLevelNumber = 1;

        private void Awake()
        {
            if (gameplayContext == null)
                gameplayContext = FindAnyObjectByType<GameplayContext>();

            if (nextLevelButton != null) nextLevelButton.onClick.AddListener(HandleNextLevel);
            if (homeButton != null) homeButton.onClick.AddListener(HandleHome);
            if (levelSelectButton != null) levelSelectButton.onClick.AddListener(HandleLevelSelect);
            if (replayButton != null) replayButton.onClick.AddListener(HandleReplay);

            if (gameplayContext != null)
            {
                _boundSession = gameplayContext.GetOrCreateSession();
                _boundSession.OnLevelWon += HandleLevelWon;
            }

            HideImmediate();
        }

        private void OnDestroy()
        {
            if (_boundSession != null)
            {
                _boundSession.OnLevelWon -= HandleLevelWon;
                _boundSession = null;
            }
            KillTweens();
        }

        public void Show(int levelNumber, int movesUsed, int starsEarned, int coinReward)
        {
            _completedLevelNumber = levelNumber;
            gameObject.SetActive(true);
            gameplayContext?.SetGameplayPaused(true);

            int targetMoves = _boundSession != null && _boundSession.LastTargetMoves > 0
                ? _boundSession.LastTargetMoves
                : Mathf.Max(1, movesUsed);
            int bestMoves = _boundSession != null && _boundSession.LastBestMoves > 0
                ? Mathf.Min(_boundSession.LastBestMoves, movesUsed)
                : movesUsed;
            float elapsedSeconds = _boundSession != null ? _boundSession.ElapsedLevelSeconds : 0f;
            int mins = Mathf.FloorToInt(elapsedSeconds / 60f);
            int secs = Mathf.FloorToInt(elapsedSeconds % 60f);
            string diffName = _boundSession?.ActiveLevelData != null
                ? (_boundSession.ActiveLevelData.Difficulty == DifficultyTier.Tutorial ? "Beginner" : _boundSession.ActiveLevelData.Difficulty.ToString())
                : "Classic";

            string rating = starsEarned >= 3 ? "PERFECT CLEAR!" : (starsEarned == 2 ? "GREAT WORK!" : "LEVEL CLEARED!");

            if (titleText != null) titleText.text = "LEVEL COMPLETE!";
            if (subtitleText != null) subtitleText.text = $"Level {levelNumber}  •  {diffName}  •  {rating}";
            if (movesText != null) movesText.text = $"Moves: {movesUsed} / Par {targetMoves}";
            if (performanceStatsText != null)
                performanceStatsText.text = $"Time: {mins:D2}:{secs:D2}    |    Best: {bestMoves} Moves";

            KillTweens();

            if (overlayGroup != null)
            {
                overlayGroup.alpha = 0f;
                overlayGroup.interactable = true;
                overlayGroup.blocksRaycasts = true;
                _fadeTween = overlayGroup.DOFade(1f, 0.22f).SetUpdate(true).SetLink(gameObject);
            }

            if (cardTransform != null)
            {
                cardTransform.localScale = Vector3.one * 0.78f;
                _scaleTween = cardTransform.DOScale(Vector3.one, 0.34f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
            }

            AnimateRewardCounter(coinReward);
            AnimateStars(starsEarned);
        }

        public void HideImmediate()
        {
            KillTweens();
            if (overlayGroup != null)
            {
                overlayGroup.alpha = 0f;
                overlayGroup.interactable = false;
                overlayGroup.blocksRaycasts = false;
            }
            gameObject.SetActive(false);
        }

        private void AnimateRewardCounter(int targetReward)
        {
            if (rewardText == null)
                return;

            if (!Application.isPlaying)
            {
                rewardText.text = $"+{targetReward} Coins";
                return;
            }

            rewardText.text = "+0 Coins";
            rewardText.transform.localScale = Vector3.one * 0.85f;
            _rewardTween = DOVirtual.Int(0, targetReward, 0.55f, val =>
            {
                if (rewardText != null)
                    rewardText.text = $"+{val} Coins";
            })
            .SetDelay(0.28f)
            .SetEase(Ease.OutCubic)
            .SetUpdate(true)
            .SetLink(rewardText.gameObject)
            .OnComplete(() =>
            {
                if (rewardText != null)
                {
                    rewardText.transform.localScale = Vector3.one;
                    Tween punch = rewardText.transform.DOPunchScale(Vector3.one * 0.16f, 0.26f, 4, 0.5f)
                        .SetUpdate(true)
                        .SetLink(rewardText.gameObject);
                    _starTweens.Add(punch);
                }
            });
        }

        private void AnimateStars(int starsEarned)
        {
            for (int i = 0; i < starImages.Count; i++)
            {
                Image img = starImages[i];
                if (img == null)
                    continue;

                bool earned = i < starsEarned;
                img.sprite = earned ? starFilledSprite : starEmptySprite;
                img.color = earned ? new Color(1f, 0.88f, 0.25f, 1f) : new Color(0.55f, 0.58f, 0.72f, 0.65f);
                img.transform.localRotation = Quaternion.identity;

                if (earned && Application.isPlaying)
                {
                    img.transform.localScale = Vector3.zero;
                    float delay = 0.20f + i * 0.18f;
                    int starIdx = i;

                    Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(img.gameObject);
                    seq.AppendInterval(delay);
                    seq.AppendCallback(() =>
                    {
                        img.transform.localScale = Vector3.one * 2.15f;
                        img.transform.localRotation = Quaternion.Euler(0f, 0f, starIdx == 1 ? -14f : (starIdx == 0 ? 18f : -18f));
                        GameServices.Audio?.PlaySfx(GameSfxType.TubeSelect);
                    });
                    seq.Append(img.transform.DOScale(Vector3.one, 0.30f).SetEase(Ease.OutBack));
                    seq.Join(img.transform.DORotate(Vector3.zero, 0.30f).SetEase(Ease.OutBack));
                    seq.Append(img.transform.DOPunchScale(Vector3.one * 0.14f, 0.22f, 3, 0.6f));
                    _starTweens.Add(seq);
                }
                else
                {
                    img.transform.localScale = Vector3.one;
                }
            }
        }

        private void HandleLevelWon(int levelNumber, int movesUsed, int starsEarned, int coinsEarned)
        {
            Show(levelNumber, movesUsed, starsEarned, coinsEarned);
        }

        private void HandleNextLevel()
        {
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            HideImmediate();
            gameplayContext?.SetGameplayPaused(false);
            gameplayContext?.Session.StartLevel(_completedLevelNumber + 1);
        }

        private void HandleHome()
        {
            gameplayContext?.SetGameplayPaused(false);
            SceneNavigator.LoadMainMenu();
        }

        private void HandleReplay()
        {
            GameServices.Audio?.PlaySfx(GameSfxType.ButtonClick);
            HideImmediate();
            gameplayContext?.SetGameplayPaused(false);
            gameplayContext?.Session.StartLevel(_completedLevelNumber);
        }

        private void HandleLevelSelect()
        {
            gameplayContext?.SetGameplayPaused(false);
            SceneNavigator.LoadLevelSelect();
        }

        private void KillTweens()
        {
            _scaleTween?.Kill();
            _scaleTween = null;
            _fadeTween?.Kill();
            _fadeTween = null;
            _rewardTween?.Kill();
            _rewardTween = null;
            for (int i = 0; i < _starTweens.Count; i++)
                _starTweens[i]?.Kill();
            _starTweens.Clear();
        }
    }
}
