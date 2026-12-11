using System;
using System.Collections.Generic;
using DG.Tweening;
using SortIt.Core;
using SortIt.Data;
using UnityEngine;

namespace SortIt.Animation
{
    /// <summary>
    /// Orchestrates the 14-step DOTween pour sequence: input lock, tube lift & move,
    /// tilt & gravity meniscus, curved Bezier stream, synchronized drain/fill, splash/droplet VFX,
    /// audio cues, return to rest, and full cancellation/reset safety.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PourController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private LiquidStreamView streamView;
        [SerializeField] private TubeSelectionController selectionController;

        [Header("Timing")]
        [SerializeField] private float liftDuration = 0.07f;
        [SerializeField] private float approachDuration = 0.14f;
        [SerializeField] private float baseStreamDuration = 0.10f;
        [SerializeField] private float pourDurationPerUnit = 0.22f;
        [SerializeField] private float returnDuration = 0.20f;
        [SerializeField] private float liftClearanceY = 0.72f;

        [Header("Geometry & Feel")]
        [SerializeField] private float pourTiltDegrees = 78f;
        [SerializeField] private float preTiltDegrees = 24f;
        [SerializeField] private float streamHalfWidth = 0.088f;
        [SerializeField] private float dropletInterval = 0.09f;

        public float EstimateDurationForUnits(int unitCount)
        {
            int units = Mathf.Max(1, unitCount);
            float streamDur = baseStreamDuration + units * pourDurationPerUnit;
            return liftDuration + approachDuration + streamDur + returnDuration;
        }

        private readonly List<LiquidLayerSlice> _sourceSlices = new List<LiquidLayerSlice>(8);
        private readonly List<LiquidLayerSlice> _destSlices = new List<LiquidLayerSlice>(8);

        private Sequence _activeSequence;
        private TubeController _activeSource;
        private TubeController _activeDest;
        private TubeData _finalDestData;
        private LiquidPaletteConfig _activePalette;
        private Action _onSequenceComplete;
        private bool _isPouring;

        public bool IsPouring => _isPouring;

        private void OnDestroy()
        {
            CancelAndResetAll();
        }

        public void Configure(LiquidStreamView stream, TubeSelectionController selection)
        {
            if (stream != null)
                streamView = stream;
            if (selection != null)
                selectionController = selection;
        }

        public void ExecutePour(
            TubeController source,
            TubeController dest,
            TubeData sourceBefore,
            TubeData sourceAfter,
            TubeData destBefore,
            TubeData destAfter,
            int pouredAmount,
            LiquidColor pouredColor,
            LiquidPaletteConfig palette,
            Action onComplete)
        {
            if (source == null || dest == null || pouredAmount <= 0)
            {
                onComplete?.Invoke();
                return;
            }

            CancelAndResetAll();

            _isPouring = true;
            _activeSource = source;
            _activeDest = dest;
            _finalDestData = destAfter;
            _activePalette = palette;
            _onSequenceComplete = onComplete;

            if (selectionController != null)
                selectionController.SetInputLocked(true);

            source.BeginPourState();
            if (streamView != null)
                streamView.Hide();

            Color srgbColor = palette != null
                ? palette.GetBaseColor(pouredColor)
                : LiquidPaletteConfig.GetDefaultEntry(pouredColor).baseColor;

            bool pourRight = source.RestPosition.x <= dest.RestPosition.x;
            float targetTilt = pourRight ? -pourTiltDegrees : pourTiltDegrees;

            Vector3 hoverPos = ComputeHoverOrigin(source, dest, pourRight, targetTilt);
            Vector3 liftStartPos = source.RestPosition + new Vector3(0f, liftClearanceY * source.RestScale, 0f);

            float pourDuration = baseStreamDuration + Mathf.Max(1, pouredAmount) * pourDurationPerUnit;

            float srcCapacity = Mathf.Max(1f, sourceBefore.Capacity);
            float dstCapacity = Mathf.Max(1f, destBefore.Capacity);
            float srcStartFill01 = sourceBefore.FillCount / srcCapacity;
            float srcEndFill01 = sourceAfter.FillCount / srcCapacity;
            float dstStartFill01 = destBefore.FillCount / dstCapacity;
            float dstEndFill01 = destAfter.FillCount / dstCapacity;

            // Prepare base slices for sourceBefore and destBefore (minus the animated pouring band)
            BuildBaseSlices(sourceBefore, srcEndFill01, palette, _sourceSlices);
            BuildBaseSlices(destBefore, dstStartFill01, palette, _destSlices);

            float tiltProgress = 0f;
            float transferProgress = 0f;
            float lastDropletTime = -1f;
            bool splashAudioTriggered = false;

            GameServices.Audio?.PlaySfx(GameSfxType.PourStart);

            _activeSequence = DOTween.Sequence();

            // Step 2: Raise source tube cleanly from rack
            Tween raiseTween = source.transform.DOMove(liftStartPos, liftDuration).SetEase(Ease.OutQuad);
            _activeSequence.Append(raiseTween);

            // Step 3 & 4: Move source tube into pouring hover position while starting pre-tilt
            Tween moveTween = source.transform.DOMove(hoverPos, approachDuration).SetEase(Ease.OutCubic);
            Tween tiltApproachTween = DOTween.To(() => tiltProgress, v =>
            {
                tiltProgress = v;
                ApplySourceTilt(source, targetTilt * v);
            }, preTiltDegrees / pourTiltDegrees, approachDuration).SetEase(Ease.OutQuad);

            _activeSequence.Append(moveTween);
            _activeSequence.Join(tiltApproachTween);

            // Phase 2: Complete tilt to pour angle, open curved Bezier stream, drain source & fill destination
            _activeSequence.AppendCallback(() =>
            {
                GameServices.Audio?.StartPourLoop(pourDuration);
            });

            Tween finishTiltTween = DOTween.To(() => tiltProgress, v =>
            {
                tiltProgress = v;
                ApplySourceTilt(source, targetTilt * v);
            }, 1f, Mathf.Min(0.10f, pourDuration * 0.35f)).SetEase(Ease.OutSine);

            Tween streamTransferTween = DOTween.To(() => transferProgress, v =>
            {
                transferProgress = v;
                float currentSrcEnd = Mathf.Lerp(srcStartFill01, srcEndFill01, v);
                float currentDstEnd = Mathf.Lerp(dstStartFill01, dstEndFill01, v);

                UpdateAnimatedSlices(source, _sourceSlices, srgbColor, srcEndFill01, currentSrcEnd, targetTilt * tiltProgress, 0.008f, 1.35f);
                UpdateAnimatedSlices(dest, _destSlices, srgbColor, dstStartFill01, currentDstEnd, 0f, 0.016f, 2.2f);

                if (streamView != null)
                {
                    Vector3 spoutPos = source.GetSpoutWorldPosition(pourRight);
                    Vector3 targetPos = dest.GetLiquidSurfaceWorldPosition(currentDstEnd);
                    // Taper stream smoothly at very start (0..0.12) and very end (0.86..1.0)
                    float widthEnv = Mathf.Clamp01(v / 0.12f) * Mathf.Clamp01((1f - v) / 0.14f);
                    float currentWidth = streamHalfWidth * source.RestScale * widthEnv;
                    if (currentWidth > 0.002f)
                        streamView.UpdateStream(spoutPos, targetPos, srgbColor, currentWidth);
                    else
                        streamView.Hide();
                }

                float elapsedInPour = v * pourDuration;
                if (!splashAudioTriggered && v >= 0.08f)
                {
                    splashAudioTriggered = true;
                    GameServices.Audio?.PlaySfx(GameSfxType.LiquidSplash);
                }

                if (elapsedInPour - lastDropletTime >= dropletInterval && v > 0.06f && v < 0.92f)
                {
                    lastDropletTime = elapsedInPour;
                    Vector3 surfaceWorld = dest.GetLiquidSurfaceWorldPosition(currentDstEnd);
                    GameServices.Vfx?.PlaySplash(surfaceWorld, srgbColor, 0.85f);
                    GameServices.Vfx?.SpawnDroplet(surfaceWorld, srgbColor);
                }
            }, 1f, pourDuration).SetEase(Ease.InOutSine);

            // Put tilt BEFORE stream transfer in sequence order so rotation always updates prior to spout sampling.
            _activeSequence.Append(finishTiltTween);
            _activeSequence.Join(streamTransferTween);

            // Step 9 & 10: End stream, spawn final bubble burst & return source smoothly to rest pose + damp wave
            _activeSequence.AppendCallback(() =>
            {
                GameServices.Audio?.StopPourLoop();
                if (streamView != null)
                    streamView.Hide();

                Vector3 finalSurface = dest.GetLiquidSurfaceWorldPosition(dstEndFill01);
                GameServices.Vfx?.PlaySelectionBurst(finalSurface, srgbColor);

                source.BindTubeData(sourceAfter, palette, immediate: true);
                dest.BindTubeData(destAfter, palette, immediate: true);
            });

            Tween returnPosTween = source.transform.DOMove(source.RestPosition, returnDuration).SetEase(Ease.OutCubic);
            Tween returnTiltTween = DOTween.To(() => tiltProgress, v =>
            {
                tiltProgress = v;
                ApplySourceTilt(source, targetTilt * v);
                if (dest.Liquid != null)
                    dest.Liquid.SetTiltAndWave(0f, 0.012f * v, 1f + v * 0.6f);
            }, 0f, returnDuration).SetEase(Ease.OutQuad);

            _activeSequence.Append(returnPosTween);
            _activeSequence.Join(returnTiltTween);

            _activeSequence.OnComplete(FinishPourCleanly);
            _activeSequence.OnKill(() =>
            {
                if (_isPouring)
                    CleanupCancelledPour();
            });
        }

        /// <summary>
        /// Immediately cancels any ongoing pour animation and resets tubes/input safely.
        /// </summary>
        public void CancelAndResetAll()
        {
            if (_activeSequence != null)
            {
                Sequence seq = _activeSequence;
                _activeSequence = null;
                seq.Kill(false);
            }

            CleanupCancelledPour();
        }

        private void FinishPourCleanly()
        {
            _activeSequence = null;
            _isPouring = false;
            GameServices.Audio?.StopPourLoop();

            if (streamView != null)
                streamView.Hide();

            if (_activeSource != null)
            {
                _activeSource.EndPourState();
                _activeSource.KillActiveTweens(resetToRest: true);
            }

            if (_activeDest != null && _finalDestData != null)
            {
                _activeDest.BindTubeData(_finalDestData, _activePalette, immediate: true);
                if (_activeDest.Liquid != null)
                    _activeDest.Liquid.SetTiltAndWave(0f, 0f, 1f);

                if (_finalDestData.IsFull && _finalDestData.IsAllSameColor())
                {
                    _activeDest.PlayCompletedPulse();
                    GameServices.Audio?.PlaySfx(GameSfxType.TubeComplete);
                    Color completedColor = _activePalette != null
                        ? _activePalette.GetBaseColor(_finalDestData.GetTopColor())
                        : LiquidPaletteConfig.GetDefaultEntry(_finalDestData.GetTopColor()).baseColor;
                    GameServices.Vfx?.PlayTubeCompletedEffect(_activeDest.GetMouthWorldPosition(), completedColor);
                }
            }

            if (selectionController != null)
                selectionController.SetInputLocked(false);

            Action callback = _onSequenceComplete;
            ClearActiveRefs();
            callback?.Invoke();
        }

        private void CleanupCancelledPour()
        {
            _isPouring = false;
            GameServices.Audio?.StopPourLoop();
            if (streamView != null)
                streamView.Hide();

            if (_activeSource != null)
            {
                _activeSource.EndPourState();
                _activeSource.KillActiveTweens(resetToRest: true);
            }
            if (_activeDest != null)
            {
                _activeDest.KillActiveTweens(resetToRest: true);
            }

            if (selectionController != null)
                selectionController.SetInputLocked(false);

            ClearActiveRefs();
        }

        private void ClearActiveRefs()
        {
            _activeSource = null;
            _activeDest = null;
            _finalDestData = null;
            _activePalette = null;
            _onSequenceComplete = null;
        }

        private static void ApplySourceTilt(TubeController source, float tiltDeg)
        {
            if (source == null)
                return;
            source.transform.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);
            if (source.Liquid != null)
                source.Liquid.SetTiltAndWave(tiltDeg, 0.006f, 1.3f);
        }

        private Vector3 ComputeHoverOrigin(TubeController source, TubeController dest, bool pourRight, float targetTiltDeg)
        {
            Vector3 mouthWorld = dest.GetMouthWorldPosition();
            Vector3 desiredSpoutWorld = mouthWorld + new Vector3(
                (pourRight ? -0.16f : 0.16f) * dest.RestScale,
                0.48f * dest.RestScale,
                0f);

            Vector2 localSpout = new Vector2(pourRight ? 0.68f : -0.68f, 1.54f) * source.RestScale;
            float rad = targetTiltDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            Vector3 rotatedOffset = new Vector3(
                localSpout.x * cos - localSpout.y * sin,
                localSpout.x * sin + localSpout.y * cos,
                0f);

            return desiredSpoutWorld - rotatedOffset;
        }

        private static void BuildBaseSlices(TubeData data, float clampedMaxFill01, LiquidPaletteConfig palette, List<LiquidLayerSlice> outList)
        {
            outList.Clear();
            if (data == null || data.IsEmpty || data.Capacity <= 0 || clampedMaxFill01 <= 0.0005f)
                return;

            float cap = data.Capacity;
            int count = data.FillCount;
            int runStart = 0;

            while (runStart < count)
            {
                LiquidColor colorId = data.GetUnitAt(runStart);
                int runEnd = runStart + 1;
                while (runEnd < count && data.GetUnitAt(runEnd) == colorId)
                    runEnd++;

                float s0 = Mathf.Min(runStart / cap, clampedMaxFill01);
                float s1 = Mathf.Min(runEnd / cap, clampedMaxFill01);
                if (s1 - s0 > 0.0005f)
                {
                    Color col = palette != null
                        ? palette.GetBaseColor(colorId)
                        : LiquidPaletteConfig.GetDefaultEntry(colorId).baseColor;

                    outList.Add(new LiquidLayerSlice
                    {
                        Color = col,
                        FillStart01 = s0,
                        FillEnd01 = s1,
                        IsTopSurface = false
                    });
                }
                runStart = runEnd;
            }
        }

        private static readonly List<LiquidLayerSlice> TempSliceScratch = new List<LiquidLayerSlice>(10);

        private static void UpdateAnimatedSlices(
            TubeController tube,
            List<LiquidLayerSlice> baseSlices,
            Color animatedTopColor,
            float animatedBandStart01,
            float animatedBandEnd01,
            float tiltAngleDeg,
            float extraWave,
            float bubbleBoost)
        {
            if (tube == null || tube.Liquid == null)
                return;

            TempSliceScratch.Clear();
            bool mergedIntoLast = false;

            for (int i = 0; i < baseSlices.Count; i++)
            {
                LiquidLayerSlice s = baseSlices[i];
                bool isLastBase = i == baseSlices.Count - 1;
                if (isLastBase && animatedBandEnd01 > animatedBandStart01 + 0.0005f && ColorsNearlyEqual(s.Color, animatedTopColor))
                {
                    s.FillEnd01 = animatedBandEnd01;
                    s.IsTopSurface = true;
                    mergedIntoLast = true;
                }
                else
                {
                    s.IsTopSurface = isLastBase && animatedBandEnd01 <= animatedBandStart01 + 0.0005f;
                }
                TempSliceScratch.Add(s);
            }

            if (!mergedIntoLast && animatedBandEnd01 > animatedBandStart01 + 0.0005f)
            {
                TempSliceScratch.Add(new LiquidLayerSlice
                {
                    Color = animatedTopColor,
                    FillStart01 = animatedBandStart01,
                    FillEnd01 = animatedBandEnd01,
                    IsTopSurface = true
                });
            }

            tube.Liquid.SetFractionalSlices(TempSliceScratch, tiltAngleDeg, extraWave, bubbleBoost);
        }

        private static bool ColorsNearlyEqual(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.01f
                && Mathf.Abs(a.g - b.g) < 0.01f
                && Mathf.Abs(a.b - b.b) < 0.01f;
        }
    }
}
