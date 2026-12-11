using System;
using System.Collections.Generic;

namespace SortIt.Save
{
    [Serializable]
    public sealed class LevelProgressRecord
    {
        public int levelNumber;
        public bool completed;
        public int bestMoves;
        public int stars;
    }

    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentSchemaVersion = 1;

        public int schemaVersion = CurrentSchemaVersion;
        public int currentLevelNumber = 1;
        public int highestUnlockedLevel = 1;
        public int totalCoins = 150;
        public bool soundEnabled = true;
        public bool musicEnabled = true;
        public string lastDailyRewardDateUtc = string.Empty;
        public int dailyRewardStreak = 0;
        public List<LevelProgressRecord> levelProgress = new List<LevelProgressRecord>();

        public static SaveData CreateDefault(int startingCoins = 150)
        {
            return new SaveData
            {
                schemaVersion = CurrentSchemaVersion,
                currentLevelNumber = 1,
                highestUnlockedLevel = 1,
                totalCoins = Math.Max(0, startingCoins),
                soundEnabled = true,
                musicEnabled = true,
                lastDailyRewardDateUtc = string.Empty,
                dailyRewardStreak = 0,
                levelProgress = new List<LevelProgressRecord>()
            };
        }
    }
}
