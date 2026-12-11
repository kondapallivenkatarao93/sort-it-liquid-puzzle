using System;
using UnityEngine;

namespace SortIt.Data
{
    /// <summary>
    /// Global game & level generation configuration asset.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelConfig", menuName = "Sort It/Config/Level Config")]
    public sealed class LevelConfig : ScriptableObject
    {
        [Serializable]
        public struct ProgressionBand
        {
            public int minLevel;
            public int maxLevel;
            public int minColors;
            public int maxColors;
            public int emptyTubes;
            public int minSolutionLength;
            public int maxSolutionLength;
            public int scrambleSteps;
            public DifficultyTier difficulty;
        }

        [Header("Puzzle Defaults")]
        [SerializeField] private int defaultTubeCapacity = 4;
        [SerializeField] private int maxUndoHistory = 25;
        [SerializeField] private int maxExtraTubesPerLevel = 1;

        [Header("Rewards & Economy")]
        [SerializeField] private int baseLevelRewardCoins = 25;
        [SerializeField] private int bonusCoinsPerStar = 15;
        [SerializeField] private int addTubeCostCoins = 50;
        [SerializeField] private int hintCostCoins = 30;
        [SerializeField] private int startingCoins = 150;

        [Header("Star Rating Thresholds (ratio vs TargetMoves)")]
        [SerializeField] private float threeStarMoveMultiplier = 1.0f;
        [SerializeField] private float twoStarMoveMultiplier = 1.35f;

        [Header("Progression Bands")]
        [SerializeField]
        private ProgressionBand[] progressionBands = new ProgressionBand[]
        {
            new ProgressionBand
            {
                minLevel = 1, maxLevel = 5,
                minColors = 2, maxColors = 3, emptyTubes = 2,
                minSolutionLength = 3, maxSolutionLength = 10, scrambleSteps = 10,
                difficulty = DifficultyTier.Tutorial
            },
            new ProgressionBand
            {
                minLevel = 6, maxLevel = 15,
                minColors = 3, maxColors = 4, emptyTubes = 2,
                minSolutionLength = 7, maxSolutionLength = 18, scrambleSteps = 18,
                difficulty = DifficultyTier.Easy
            },
            new ProgressionBand
            {
                minLevel = 16, maxLevel = 30,
                minColors = 4, maxColors = 5, emptyTubes = 2,
                minSolutionLength = 11, maxSolutionLength = 26, scrambleSteps = 26,
                difficulty = DifficultyTier.Medium
            },
            new ProgressionBand
            {
                minLevel = 31, maxLevel = 50,
                minColors = 5, maxColors = 6, emptyTubes = 2,
                minSolutionLength = 15, maxSolutionLength = 34, scrambleSteps = 34,
                difficulty = DifficultyTier.Hard
            },
            new ProgressionBand
            {
                minLevel = 51, maxLevel = int.MaxValue,
                minColors = 6, maxColors = 8, emptyTubes = 2,
                minSolutionLength = 20, maxSolutionLength = 48, scrambleSteps = 44,
                difficulty = DifficultyTier.Expert
            }
        };

        public int DefaultTubeCapacity => defaultTubeCapacity;
        public int MaxUndoHistory => maxUndoHistory;
        public int MaxExtraTubesPerLevel => maxExtraTubesPerLevel;
        public int BaseLevelRewardCoins => baseLevelRewardCoins;
        public int BonusCoinsPerStar => bonusCoinsPerStar;
        public int AddTubeCostCoins => addTubeCostCoins;
        public int HintCostCoins => hintCostCoins;
        public int StartingCoins => startingCoins;

        public ProgressionBand GetBandForLevel(int levelNumber)
        {
            if (progressionBands != null)
            {
                for (int i = 0; i < progressionBands.Length; i++)
                {
                    if (levelNumber >= progressionBands[i].minLevel && levelNumber <= progressionBands[i].maxLevel)
                        return progressionBands[i];
                }
                if (progressionBands.Length > 0)
                    return progressionBands[progressionBands.Length - 1];
            }

            return new ProgressionBand
            {
                minLevel = 1, maxLevel = int.MaxValue,
                minColors = 3, maxColors = 4, emptyTubes = 2,
                minSolutionLength = 6, maxSolutionLength = 18, scrambleSteps = 16,
                difficulty = DifficultyTier.Medium
            };
        }

        public int CalculateStars(int movesUsed, int targetMoves)
        {
            if (targetMoves <= 0) return 3;
            if (movesUsed <= Mathf.CeilToInt(targetMoves * threeStarMoveMultiplier))
                return 3;
            if (movesUsed <= Mathf.CeilToInt(targetMoves * twoStarMoveMultiplier))
                return 2;
            return 1;
        }

        public int CalculateCoinReward(int stars)
        {
            return baseLevelRewardCoins + Mathf.Max(0, stars) * bonusCoinsPerStar;
        }
    }
}
