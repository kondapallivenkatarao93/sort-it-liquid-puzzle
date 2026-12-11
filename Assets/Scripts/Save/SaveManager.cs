using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace SortIt.Save
{
    /// <summary>
    /// Versioned JSON persistence manager supporting atomic disk saves, PlayerPrefs WebGL mirror,
    /// schema validation, and safe corruption recovery.
    /// </summary>
    public sealed class SaveManager
    {
        public const string DefaultFileName = "sort_it_save.json";
        private const string PlayerPrefsKey = "SortIt_SaveData_Json_v1";

        private readonly string _saveFilePath;
        private readonly bool _usePlayerPrefsBackup;
        private readonly int _defaultStartingCoins;

        public SaveData Data { get; private set; }
        public bool WasRecoveredFromCorruption { get; private set; }
        public string SaveFilePath => _saveFilePath;

        public event Action<SaveData> OnSaveChanged;

        public SaveManager(
            string customSaveFilePath = null,
            bool usePlayerPrefsBackup = true,
            int defaultStartingCoins = 150)
        {
            _saveFilePath = string.IsNullOrEmpty(customSaveFilePath)
                ? Path.Combine(Application.persistentDataPath, DefaultFileName)
                : customSaveFilePath;
            _usePlayerPrefsBackup = usePlayerPrefsBackup;
            _defaultStartingCoins = Mathf.Max(0, defaultStartingCoins);
            Load();
        }

        public SaveData Load()
        {
            WasRecoveredFromCorruption = false;
            string rawJson = ReadRawJson();

            if (string.IsNullOrWhiteSpace(rawJson))
            {
                Data = SaveData.CreateDefault(_defaultStartingCoins);
                return Data;
            }

            try
            {
                SaveData parsed = JsonUtility.FromJson<SaveData>(rawJson);
                if (parsed == null)
                {
                    WasRecoveredFromCorruption = true;
                    Data = SaveData.CreateDefault(_defaultStartingCoins);
                    Save();
                    return Data;
                }

                bool sanitized = SanitizeAndMigrate(parsed);
                if (sanitized)
                {
                    Data = parsed;
                    Save();
                }
                else
                {
                    Data = parsed;
                }
                return Data;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Corrupted save detected, resetting safely: {ex.Message}");
                WasRecoveredFromCorruption = true;
                Data = SaveData.CreateDefault(_defaultStartingCoins);
                Save();
                return Data;
            }
        }

        public void Save()
        {
            if (Data == null)
                Data = SaveData.CreateDefault(_defaultStartingCoins);

            SanitizeAndMigrate(Data);
            string json = JsonUtility.ToJson(Data, true);

            try
            {
                string dir = Path.GetDirectoryName(_saveFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

#if UNITY_WEBGL && !UNITY_EDITOR
                File.WriteAllText(_saveFilePath, json);
#else
                string tempPath = _saveFilePath + ".tmp";
                File.WriteAllText(tempPath, json);
                if (File.Exists(_saveFilePath))
                    File.Delete(_saveFilePath);
                File.Move(tempPath, _saveFilePath);
#endif
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Disk write warning ({_saveFilePath}): {ex.Message}");
            }

            if (_usePlayerPrefsBackup)
            {
                PlayerPrefs.SetString(PlayerPrefsKey, json);
                PlayerPrefs.Save();
            }

            OnSaveChanged?.Invoke(Data);
        }

        public bool IsLevelUnlocked(int levelNumber)
        {
            return levelNumber >= 1 && levelNumber <= Data.highestUnlockedLevel;
        }

        public LevelProgressRecord GetProgress(int levelNumber)
        {
            if (Data?.levelProgress == null)
                return null;

            for (int i = 0; i < Data.levelProgress.Count; i++)
            {
                if (Data.levelProgress[i].levelNumber == levelNumber)
                    return Data.levelProgress[i];
            }
            return null;
        }

        public int GetTotalStarsEarned()
        {
            if (Data?.levelProgress == null)
                return 0;

            int sum = 0;
            for (int i = 0; i < Data.levelProgress.Count; i++)
                sum += Mathf.Clamp(Data.levelProgress[i].stars, 0, 3);
            return sum;
        }

        public void SetCurrentLevel(int levelNumber)
        {
            int clamped = Mathf.Max(1, levelNumber);
            if (!IsLevelUnlocked(clamped))
                clamped = Data.highestUnlockedLevel;

            if (Data.currentLevelNumber != clamped)
            {
                Data.currentLevelNumber = clamped;
                Save();
            }
        }

        public void RecordLevelCompletion(int levelNumber, int movesUsed, int starsEarned, int coinReward)
        {
            int safeLevel = Mathf.Max(1, levelNumber);
            int safeMoves = Mathf.Max(1, movesUsed);
            int safeStars = Mathf.Clamp(starsEarned, 1, 3);
            int safeCoins = Mathf.Max(0, coinReward);

            LevelProgressRecord record = GetProgress(safeLevel);
            if (record == null)
            {
                record = new LevelProgressRecord
                {
                    levelNumber = safeLevel,
                    completed = true,
                    bestMoves = safeMoves,
                    stars = safeStars
                };
                Data.levelProgress.Add(record);
            }
            else
            {
                record.completed = true;
                record.bestMoves = record.bestMoves <= 0 ? safeMoves : Mathf.Min(record.bestMoves, safeMoves);
                record.stars = Mathf.Max(record.stars, safeStars);
            }

            if (safeLevel >= Data.highestUnlockedLevel)
                Data.highestUnlockedLevel = safeLevel + 1;

            Data.currentLevelNumber = Mathf.Max(1, safeLevel + 1);
            Data.totalCoins += safeCoins;
            Save();
        }

        public bool TrySpendCoins(int amount)
        {
            if (amount <= 0)
                return true;
            if (Data.totalCoins < amount)
                return false;

            Data.totalCoins -= amount;
            Save();
            return true;
        }

        public void AddCoins(int amount)
        {
            if (amount <= 0)
                return;
            Data.totalCoins += amount;
            Save();
        }

        public void SetSoundEnabled(bool enabled)
        {
            if (Data.soundEnabled != enabled)
            {
                Data.soundEnabled = enabled;
                Save();
            }
        }

        public void SetMusicEnabled(bool enabled)
        {
            if (Data.musicEnabled != enabled)
            {
                Data.musicEnabled = enabled;
                Save();
            }
        }

        public bool CanClaimDailyReward(DateTime utcNow)
        {
            string today = utcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return !string.Equals(Data.lastDailyRewardDateUtc, today, StringComparison.Ordinal);
        }

        public bool TryClaimDailyReward(DateTime utcNow, int baseRewardCoins = 100)
        {
            if (!CanClaimDailyReward(utcNow))
                return false;

            string yesterday = utcNow.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (string.Equals(Data.lastDailyRewardDateUtc, yesterday, StringComparison.Ordinal))
                Data.dailyRewardStreak = Mathf.Min(7, Data.dailyRewardStreak + 1);
            else
                Data.dailyRewardStreak = 1;

            Data.lastDailyRewardDateUtc = utcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Data.totalCoins += Mathf.Max(10, baseRewardCoins + (Data.dailyRewardStreak - 1) * 15);
            Save();
            return true;
        }

        public void ResetSave()
        {
            Data = SaveData.CreateDefault(_defaultStartingCoins);
            Save();
        }

        private string ReadRawJson()
        {
            try
            {
                if (File.Exists(_saveFilePath))
                {
                    string fileContent = File.ReadAllText(_saveFilePath);
                    if (!string.IsNullOrWhiteSpace(fileContent))
                        return fileContent;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Failed to read disk save ({_saveFilePath}): {ex.Message}");
            }

            if (_usePlayerPrefsBackup && PlayerPrefs.HasKey(PlayerPrefsKey))
                return PlayerPrefs.GetString(PlayerPrefsKey, string.Empty);

            return string.Empty;
        }

        private bool SanitizeAndMigrate(SaveData save)
        {
            bool modified = false;
            if (save.schemaVersion <= 0 || save.schemaVersion > SaveData.CurrentSchemaVersion)
            {
                save.schemaVersion = SaveData.CurrentSchemaVersion;
                modified = true;
            }
            if (save.highestUnlockedLevel < 1)
            {
                save.highestUnlockedLevel = 1;
                modified = true;
            }
            if (save.currentLevelNumber < 1)
            {
                save.currentLevelNumber = 1;
                modified = true;
            }
            if (save.currentLevelNumber > save.highestUnlockedLevel)
            {
                save.currentLevelNumber = save.highestUnlockedLevel;
                modified = true;
            }
            if (save.totalCoins < 0)
            {
                save.totalCoins = 0;
                modified = true;
            }
            if (save.dailyRewardStreak < 0)
            {
                save.dailyRewardStreak = 0;
                modified = true;
            }

            if (save.levelProgress == null)
            {
                save.levelProgress = new List<LevelProgressRecord>();
                return true;
            }

            var seen = new Dictionary<int, LevelProgressRecord>(save.levelProgress.Count);
            for (int i = save.levelProgress.Count - 1; i >= 0; i--)
            {
                LevelProgressRecord rec = save.levelProgress[i];
                if (rec == null || rec.levelNumber < 1)
                {
                    save.levelProgress.RemoveAt(i);
                    modified = true;
                    continue;
                }

                rec.stars = Mathf.Clamp(rec.stars, 0, 3);
                if (rec.bestMoves < 0)
                {
                    rec.bestMoves = 0;
                    modified = true;
                }

                if (seen.TryGetValue(rec.levelNumber, out LevelProgressRecord existing))
                {
                    existing.completed |= rec.completed;
                    existing.stars = Mathf.Max(existing.stars, rec.stars);
                    if (rec.bestMoves > 0)
                        existing.bestMoves = existing.bestMoves <= 0 ? rec.bestMoves : Mathf.Min(existing.bestMoves, rec.bestMoves);
                    save.levelProgress.RemoveAt(i);
                    modified = true;
                }
                else
                {
                    seen[rec.levelNumber] = rec;
                }
            }

            return modified;
        }
    }
}
