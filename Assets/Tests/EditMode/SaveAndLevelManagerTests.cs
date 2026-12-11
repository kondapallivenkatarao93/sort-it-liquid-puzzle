using System;
using System.IO;
using NUnit.Framework;
using SortIt.Core;
using SortIt.Data;
using SortIt.Puzzle;
using SortIt.Save;
using UnityEditor;
using UnityEngine;

namespace SortIt.Tests.EditMode
{
    public sealed class SaveAndLevelManagerTests
    {
        private string _tempDir;
        private string _savePath;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "SortItTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _savePath = Path.Combine(_tempDir, "test_save.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, true);
        }

        [Test]
        public void SaveManager_PersistsAndReloadsProgressionAcrossInstances()
        {
            var saveA = new SaveManager(_savePath, usePlayerPrefsBackup: false, defaultStartingCoins: 150);
            Assert.IsTrue(saveA.IsLevelUnlocked(1));
            Assert.IsFalse(saveA.IsLevelUnlocked(2));

            saveA.RecordLevelCompletion(levelNumber: 1, movesUsed: 5, starsEarned: 3, coinReward: 70);
            saveA.SetSoundEnabled(false);

            var saveB = new SaveManager(_savePath, usePlayerPrefsBackup: false, defaultStartingCoins: 150);
            Assert.IsFalse(saveB.WasRecoveredFromCorruption);
            Assert.IsTrue(saveB.IsLevelUnlocked(2));
            Assert.AreEqual(2, saveB.Data.highestUnlockedLevel);
            Assert.AreEqual(220, saveB.Data.totalCoins);
            Assert.IsFalse(saveB.Data.soundEnabled);

            LevelProgressRecord rec = saveB.GetProgress(1);
            Assert.IsNotNull(rec);
            Assert.IsTrue(rec.completed);
            Assert.AreEqual(5, rec.bestMoves);
            Assert.AreEqual(3, rec.stars);

            // Re-completing with worse moves preserves better stars and lower bestMoves
            saveB.RecordLevelCompletion(levelNumber: 1, movesUsed: 12, starsEarned: 1, coinReward: 40);
            LevelProgressRecord recAfter = saveB.GetProgress(1);
            Assert.AreEqual(5, recAfter.bestMoves);
            Assert.AreEqual(3, recAfter.stars);
        }

        [Test]
        public void SaveManager_HandlesCorruptedJsonAndOutdatedValuesSafely()
        {
            File.WriteAllText(_savePath, "{ this is not valid json !!!");
            var save = new SaveManager(_savePath, usePlayerPrefsBackup: false, defaultStartingCoins: 100);

            Assert.IsTrue(save.WasRecoveredFromCorruption);
            Assert.AreEqual(SaveData.CurrentSchemaVersion, save.Data.schemaVersion);
            Assert.AreEqual(1, save.Data.highestUnlockedLevel);
            Assert.AreEqual(100, save.Data.totalCoins);

            // Outdated / invalid numeric fields get sanitized automatically
            File.WriteAllText(_savePath, "{\"schemaVersion\":0,\"currentLevelNumber\":-5,\"highestUnlockedLevel\":0,\"totalCoins\":-99}");
            var sanitizedSave = new SaveManager(_savePath, usePlayerPrefsBackup: false, defaultStartingCoins: 100);
            Assert.GreaterOrEqual(sanitizedSave.Data.highestUnlockedLevel, 1);
            Assert.GreaterOrEqual(sanitizedSave.Data.currentLevelNumber, 1);
            Assert.GreaterOrEqual(sanitizedSave.Data.totalCoins, 0);
        }

        [Test]
        public void SaveManager_DailyRewardRespectsUtcDateConstraint()
        {
            var save = new SaveManager(_savePath, usePlayerPrefsBackup: false);
            var day1 = new DateTime(2026, 6, 10, 10, 0, 0, DateTimeKind.Utc);
            var day1Evening = new DateTime(2026, 6, 10, 23, 30, 0, DateTimeKind.Utc);
            var day2 = new DateTime(2026, 6, 11, 8, 0, 0, DateTimeKind.Utc);

            Assert.IsTrue(save.CanClaimDailyReward(day1));
            Assert.IsTrue(save.TryClaimDailyReward(day1, 100));
            Assert.IsFalse(save.CanClaimDailyReward(day1Evening));
            Assert.IsFalse(save.TryClaimDailyReward(day1Evening, 100));

            Assert.IsTrue(save.CanClaimDailyReward(day2));
            Assert.IsTrue(save.TryClaimDailyReward(day2, 100));
            Assert.AreEqual(2, save.Data.dailyRewardStreak);
        }

        [Test]
        public void LevelManager_LoadsAuthoredAndGeneratesInfiniteValidLevels()
        {
            var db = AssetDatabase.LoadAssetAtPath<LevelDatabase>("Assets/Data/Levels/LevelDatabase.asset");
            var cfg = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/Data/Config/LevelConfig.asset");
            var pal = AssetDatabase.LoadAssetAtPath<LiquidPaletteConfig>("Assets/Data/Config/LiquidPaletteConfig.asset");
            var save = new SaveManager(_savePath, usePlayerPrefsBackup: false);
            var mgr = new LevelManager(db, cfg, pal, save);

            Assert.AreEqual(60, mgr.MaxAuthoredLevelCount);

            for (int lvl = 1; lvl <= 60; lvl += 10)
            {
                Assert.IsTrue(mgr.TryLoadLevel(lvl, out LevelData data, out PuzzleState state, out string err), err);
                Assert.IsNotNull(data);
                Assert.IsTrue(PuzzleRules.ValidateState(state, out string ruleErr), ruleErr);
            }

            // Test procedural overflow level beyond authored database (Level 65)
            Assert.IsTrue(mgr.TryLoadLevel(65, out LevelData procData, out PuzzleState procState, out string procErr), procErr);
            Assert.IsTrue(PuzzleRules.ValidateState(procState, out string valErr), valErr);
            Assert.IsFalse(PuzzleRules.IsSolved(procState));
        }
    }
}
