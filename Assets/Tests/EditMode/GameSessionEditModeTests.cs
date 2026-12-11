using System;
using System.IO;
using NUnit.Framework;
using SortIt.Core;
using SortIt.Data;
using SortIt.Save;
using UnityEditor;

namespace SortIt.Tests.EditMode
{
    public sealed class GameSessionEditModeTests
    {
        private string _tempDir;
        private SaveManager _save;
        private LevelManager _levelMgr;
        private GameSession _session;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "SortItSessionTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _save = new SaveManager(Path.Combine(_tempDir, "save.json"), usePlayerPrefsBackup: false);

            var db = AssetDatabase.LoadAssetAtPath<LevelDatabase>("Assets/Data/Levels/LevelDatabase.asset");
            var cfg = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/Data/Config/LevelConfig.asset");
            var pal = AssetDatabase.LoadAssetAtPath<LiquidPaletteConfig>("Assets/Data/Config/LiquidPaletteConfig.asset");

            _levelMgr = new LevelManager(db, cfg, pal, _save);
            _session = new GameSession(_levelMgr, hasVisualAnimator: false);
            _session.StartLevel(1);
        }

        [TearDown]
        public void TearDown()
        {
            _session?.CancelHintSearch();
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, true);
        }

        [Test]
        public void AddATube_PersistsDuringUndoAndResetsOnRestart()
        {
            int initialTubes = _session.CurrentState.TubeCount;
            int nonEmptyIdx = FindFirstNonEmptyTube(_session.CurrentState);
            int emptyIdx = FindFirstEmptyTube(_session.CurrentState);
            Assert.GreaterOrEqual(nonEmptyIdx, 0);
            Assert.GreaterOrEqual(emptyIdx, 0);

            // Make move 1 BEFORE adding extra tube
            _session.HandleTubeTapped(nonEmptyIdx);
            Assert.AreEqual(nonEmptyIdx, _session.SelectedTubeIndex);
            _session.HandleTubeTapped(emptyIdx);
            Assert.AreEqual(1, _session.MoveCount);

            // Activate Add-a-Tube
            Assert.IsTrue(_session.CanAddExtraTube);
            Assert.IsTrue(_session.TryAddExtraTube());
            Assert.IsFalse(_session.CanAddExtraTube, "Limit per attempt should lock duplicate Add-a-Tube");
            int extraIdx = _session.CurrentState.TubeCount - 1;
            Assert.AreEqual(initialTubes + 1, _session.CurrentState.TubeCount);

            // Pour directly into the newly added extra tube immediately
            int src2 = FindFirstNonEmptyTube(_session.CurrentState);
            _session.HandleTubeTapped(src2);
            _session.HandleTubeTapped(extraIdx);
            Assert.AreEqual(2, _session.MoveCount);
            Assert.Greater(_session.CurrentState.GetTube(extraIdx).FillCount, 0);

            // Undo move 2: liquids roll back, extra tube remains
            Assert.IsTrue(_session.TryUndo());
            Assert.AreEqual(1, _session.MoveCount);
            Assert.AreEqual(0, _session.CurrentState.GetTube(extraIdx).FillCount);
            Assert.AreEqual(initialTubes + 1, _session.CurrentState.TubeCount);

            // Undo move 1 (even though move 1 occurred BEFORE Add-a-Tube): temporary extra tube remains consistently!
            Assert.IsTrue(_session.TryUndo());
            Assert.AreEqual(0, _session.MoveCount);
            Assert.AreEqual(initialTubes + 1, _session.CurrentState.TubeCount);

            // Restart restores original tube count cleanly and re-enables Add-a-Tube power-up
            _session.RestartLevel();
            Assert.AreEqual(0, _session.MoveCount);
            Assert.AreEqual(initialTubes, _session.CurrentState.TubeCount);
            Assert.IsTrue(_session.CanAddExtraTube);
        }

        [Test]
        public void Selection_AndInvalidMoves_DoNotCorruptState()
        {
            int emptyIdx = FindFirstEmptyTube(_session.CurrentState);
            ulong hashBefore = _session.CurrentState.ComputeExactHash();

            // Selecting an empty tube first fails safely
            _session.HandleTubeTapped(emptyIdx);
            Assert.AreEqual(-1, _session.SelectedTubeIndex);
            Assert.AreEqual(0, _session.MoveCount);

            // Selecting then tapping same tube deselects
            int nonEmptyIdx = FindFirstNonEmptyTube(_session.CurrentState);
            _session.HandleTubeTapped(nonEmptyIdx);
            Assert.AreEqual(nonEmptyIdx, _session.SelectedTubeIndex);
            _session.HandleTubeTapped(nonEmptyIdx);
            Assert.AreEqual(-1, _session.SelectedTubeIndex);
            Assert.AreEqual(hashBefore, _session.CurrentState.ComputeExactHash());
        }

        private static int FindFirstNonEmptyTube(PuzzleState s)
        {
            for (int i = 0; i < s.TubeCount; i++)
                if (!s.GetTube(i).IsEmpty) return i;
            return -1;
        }

        private static int FindFirstEmptyTube(PuzzleState s)
        {
            for (int i = 0; i < s.TubeCount; i++)
                if (s.GetTube(i).IsEmpty) return i;
            return -1;
        }
    }
}
