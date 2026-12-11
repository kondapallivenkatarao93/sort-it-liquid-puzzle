using System.Collections;
using NUnit.Framework;
using SortIt.Animation;
using SortIt.Core;
using SortIt.Data;
using SortIt.Puzzle;
using SortIt.Solver;
using SortIt.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SortIt.Tests.PlayMode
{
    public sealed class GameplayFlowPlayModeTests
    {
        private string _savedPrefsBackup;
        private bool _hadPrefsBackup;

        [OneTimeSetUp]
        public void BackupSaveState()
        {
            const string key = "SortIt_SaveData_Json_v1";
            _hadPrefsBackup = PlayerPrefs.HasKey(key);
            if (_hadPrefsBackup)
                _savedPrefsBackup = PlayerPrefs.GetString(key);
        }

        [OneTimeTearDown]
        public void RestoreSaveState()
        {
            const string key = "SortIt_SaveData_Json_v1";
            if (_hadPrefsBackup)
                PlayerPrefs.SetString(key, _savedPrefsBackup);
            else
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator MainMenu_ToLevelSelect_ToGameplay_NavigationAndUIWork()
        {
            yield return SceneManager.LoadSceneAsync(SceneNavigator.MainMenuScene, LoadSceneMode.Single);
            yield return null;

            var menu = Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(menu);
            GameBootstrapper.Instance.SaveManager.ResetSave();
            menu.RefreshUI();

            // Claim daily reward button updates coins cleanly
            var dailyBtn = GameObject.Find("DailyRewardButton")?.GetComponent<Button>();
            Assert.IsNotNull(dailyBtn);
            int coinsBefore = GameBootstrapper.Instance.SaveManager.Data.totalCoins;
            dailyBtn.onClick.Invoke();
            yield return null;
            Assert.Greater(GameBootstrapper.Instance.SaveManager.Data.totalCoins, coinsBefore);
            Assert.IsFalse(dailyBtn.interactable);

            // Navigate to LevelSelect and verify 60 grid tiles populated with Level 1 unlocked
            var levelsBtn = GameObject.Find("LevelsButton")?.GetComponent<Button>();
            Assert.IsNotNull(levelsBtn);
            levelsBtn.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.AreEqual(SceneNavigator.LevelSelectScene, SceneManager.GetActiveScene().name);
            var tiles = Object.FindObjectsByType<LevelSelectTileView>(FindObjectsInactive.Exclude);
            System.Array.Sort(tiles, (a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
            Assert.GreaterOrEqual(tiles.Length, 60);
            Assert.IsTrue(tiles[0].GetComponent<Button>().interactable);
            Assert.IsFalse(tiles[1].GetComponent<Button>().interactable);
        }

        [UnityTest]
        public IEnumerator Gameplay_PourLocksInput_RapidClicksIgnored_RestartInterruptsSafely()
        {
            yield return SceneManager.LoadSceneAsync(SceneNavigator.GameplayScene, LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameBootstrapper.Instance.SaveManager.ResetSave();
            var context = Object.FindAnyObjectByType<GameplayContext>();
            var presenter = Object.FindAnyObjectByType<TubeBoardPresenter>();
            var hud = Object.FindAnyObjectByType<GameplayHUDController>();
            Assert.IsNotNull(context);
            Assert.IsNotNull(presenter);
            Assert.IsNotNull(hud);

            GameSession session = context.Session;
            session.StartLevel(1);
            yield return new WaitForSeconds(0.15f);

            // Verify tubes spawned and screen-space hit selection works
            TubeController srcTube = null;
            TubeController emptyTube = null;
            PuzzleState state = session.CurrentState;
            for (int i = 0; i < state.TubeCount; i++)
            {
                if (srcTube == null && !state.GetTube(i).IsEmpty)
                    srcTube = presenter.GetTubeView(i);
                else if (emptyTube == null && state.GetTube(i).IsEmpty)
                    emptyTube = presenter.GetTubeView(i);
            }
            Assert.IsNotNull(srcTube);
            Assert.IsNotNull(emptyTube);

            Camera cam = Camera.main;
            Vector2 srcScreen = cam.WorldToScreenPoint(srcTube.RestPosition);
            Vector2 dstScreen = cam.WorldToScreenPoint(emptyTube.RestPosition);

            // First click selects source tube via screen-space input test
            Assert.IsTrue(presenter.SelectionController.TrySelectAtScreenPosition(srcScreen));
            Assert.AreEqual(srcTube.TubeIndex, session.SelectedTubeIndex);

            // Second click starts real DOTween pour
            Assert.IsTrue(presenter.SelectionController.TrySelectAtScreenPosition(dstScreen));
            Assert.IsTrue(session.IsPourAnimating);
            Assert.IsTrue(presenter.PourController.IsPouring);
            Assert.IsTrue(presenter.SelectionController.IsInputLocked, "Input must lock while pouring");

            // Rapid repeated clicks during pour must be rejected cleanly with zero state corruption
            for (int c = 0; c < 6; c++)
            {
                Assert.IsFalse(presenter.SelectionController.TrySelectAtScreenPosition(srcScreen));
                session.HandleTubeTapped(srcTube.TubeIndex);
                session.HandleTubeTapped(emptyTube.TubeIndex);
            }
            Assert.IsTrue(session.IsPourAnimating);

            // Wait until pour animation finishes naturally
            float timeout = Time.realtimeSinceStartup + 3.0f;
            while (session.IsPourAnimating && Time.realtimeSinceStartup < timeout)
                yield return null;

            Assert.IsFalse(session.IsPourAnimating);
            Assert.IsFalse(presenter.SelectionController.IsInputLocked);
            Assert.AreEqual(1, session.MoveCount, "Move count must advance strictly once after rapid clicks");

            // Test interrupted pour followed immediately by Restart
            int nextSrc = FindLegalSource(session.CurrentState);
            int nextDst = FindLegalDest(session.CurrentState, nextSrc);
            session.HandleTubeTapped(nextSrc);
            session.HandleTubeTapped(nextDst);
            Assert.IsTrue(session.IsPourAnimating);

            yield return new WaitForSeconds(0.14f); // Interrupt mid-tilt
            session.RestartLevel();
            yield return null;

            Assert.IsFalse(session.IsPourAnimating);
            Assert.IsFalse(presenter.PourController.IsPouring);
            Assert.IsFalse(presenter.SelectionController.IsInputLocked);
            Assert.AreEqual(0, session.MoveCount);
            Assert.AreEqual(Quaternion.identity, presenter.GetTubeView(nextSrc).transform.localRotation);
            Assert.AreEqual(0f, presenter.GetTubeView(nextSrc).Liquid.CurrentTiltAngle, 0.01f);
        }

        [UnityTest]
        public IEnumerator Gameplay_AddTube_Undo_SolveToWin_UnlocksNextLevel()
        {
            yield return SceneManager.LoadSceneAsync(SceneNavigator.GameplayScene, LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameBootstrapper.Instance.SaveManager.ResetSave();
            var context = Object.FindAnyObjectByType<GameplayContext>();
            var presenter = Object.FindAnyObjectByType<TubeBoardPresenter>();
            var winPopup = Object.FindAnyObjectByType<LevelCompletePopupController>(FindObjectsInactive.Include);
            Assert.IsNotNull(winPopup);

            GameSession session = context.Session;
            session.StartLevel(1);
            yield return null;

            int baseTubes = session.CurrentState.TubeCount;
            Assert.IsTrue(session.TryAddExtraTube());
            Assert.AreEqual(baseTubes + 1, presenter.ActiveTubes.Count);

            // Solve current puzzle dynamically using PuzzleSolver
            var solver = new PuzzleSolver();
            SolverResult sol = solver.Solve(session.CurrentState);
            Assert.IsTrue(sol.IsSolvable);
            Assert.Greater(sol.SolutionMoves.Count, 0);

            // Play first move cleanly via Undo verification, then Undo & verify extra tube stays
            PuzzleMove m0 = sol.SolutionMoves[0];
            session.HandleTubeTapped(m0.SourceIndex);
            session.HandleTubeTapped(m0.DestinationIndex);
            while (session.IsPourAnimating) yield return null;

            Assert.AreEqual(1, session.MoveCount);
            Assert.IsTrue(session.TryUndo());
            Assert.AreEqual(0, session.MoveCount);
            Assert.AreEqual(baseTubes + 1, session.CurrentState.TubeCount);

            // Execute complete solver path cleanly to win
            foreach (PuzzleMove mv in sol.SolutionMoves)
            {
                session.HandleTubeTapped(mv.SourceIndex);
                session.HandleTubeTapped(mv.DestinationIndex);
                while (session.IsPourAnimating) yield return null;
            }

            Assert.IsTrue(session.IsLevelWon);
            Assert.IsTrue(PuzzleRules.IsSolved(session.CurrentState));
            Assert.IsTrue(winPopup.gameObject.activeSelf, "LevelCompletePopup must display on level win");
            Assert.IsTrue(GameBootstrapper.Instance.SaveManager.IsLevelUnlocked(2), "Completing Level 1 must unlock Level 2");
        }

        [UnityTest]
        public IEnumerator Gameplay_UndoMidPour_LevelCompleteStatsHome_And_LevelSelectHighlight()
        {
            yield return SceneManager.LoadSceneAsync(SceneNavigator.GameplayScene, LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameBootstrapper.Instance.SaveManager.ResetSave();
            var context = Object.FindAnyObjectByType<GameplayContext>();
            var presenter = Object.FindAnyObjectByType<TubeBoardPresenter>();
            var winPopup = Object.FindAnyObjectByType<LevelCompletePopupController>(FindObjectsInactive.Include);
            Assert.IsNotNull(context);
            Assert.IsNotNull(presenter);
            Assert.IsNotNull(winPopup);

            GameSession session = context.Session;
            session.StartLevel(1);
            yield return new WaitForSeconds(0.15f);

            // Start pour and interrupt cleanly mid-pour with Undo
            int src = FindLegalSource(session.CurrentState);
            int dst = FindLegalDest(session.CurrentState, src);
            string prePourCanon = session.CurrentState.ComputeCanonicalKey();

            session.HandleTubeTapped(src);
            session.HandleTubeTapped(dst);
            Assert.IsTrue(session.IsPourAnimating);
            yield return new WaitForSeconds(0.16f);

            Assert.IsTrue(session.CanUndo);
            Assert.IsTrue(session.TryUndo());
            yield return null;

            Assert.IsFalse(session.IsPourAnimating);
            Assert.IsFalse(presenter.PourController.IsPouring);
            Assert.IsFalse(presenter.SelectionController.IsInputLocked);
            Assert.AreEqual(0, session.MoveCount);
            Assert.AreEqual(prePourCanon, session.CurrentState.ComputeCanonicalKey());
            Assert.AreEqual(Quaternion.identity, presenter.GetTubeView(src).transform.localRotation);

            // Now solve Level 1 completely and inspect LevelComplete celebration + stats + Home transition
            var solver = new PuzzleSolver();
            SolverResult sol = solver.Solve(session.CurrentState);
            Assert.IsTrue(sol.IsSolvable);
            foreach (PuzzleMove mv in sol.SolutionMoves)
            {
                session.HandleTubeTapped(mv.SourceIndex);
                session.HandleTubeTapped(mv.DestinationIndex);
                while (session.IsPourAnimating) yield return null;
            }

            Assert.IsTrue(winPopup.gameObject.activeSelf);
            yield return new WaitForSecondsRealtime(0.85f);

            var perfStatsTmp = GameObject.Find("PerformanceStatsText")?.GetComponent<TMPro.TMP_Text>();
            var rewardTmp = GameObject.Find("RewardCoinsText")?.GetComponent<TMPro.TMP_Text>();
            Assert.IsNotNull(perfStatsTmp);
            Assert.IsNotNull(rewardTmp);
            Assert.IsTrue(perfStatsTmp.text.Contains("Best:"));
            Assert.IsTrue(rewardTmp.text.Contains("Coins"));

            var homeBtn = winPopup.transform.Find("ModalCard/SecondaryActions/HomeButton")?.GetComponent<Button>();
            Assert.IsNotNull(homeBtn, "Expected HomeButton on LevelCompletePopup");
            homeBtn.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.AreEqual(SceneNavigator.MainMenuScene, SceneManager.GetActiveScene().name);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            // Transition to LevelSelect and inspect completed / current highlight / locked states
            var levelsBtn = GameObject.Find("LevelsButton")?.GetComponent<Button>();
            Assert.IsNotNull(levelsBtn);
            levelsBtn.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.AreEqual(SceneNavigator.LevelSelectScene, SceneManager.GetActiveScene().name);
            var scroll = Object.FindAnyObjectByType<ScrollRect>();
            Assert.IsNotNull(scroll);
            Assert.AreEqual(1f, scroll.verticalNormalizedPosition, 0.02f, "Row 1 must stay visible cleanly at top");

            var tiles = Object.FindObjectsByType<LevelSelectTileView>(FindObjectsInactive.Exclude);
            System.Array.Sort(tiles, (a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
            Assert.IsFalse(tiles[0].transform.Find("CurrentHighlightRing").gameObject.activeSelf);
            Assert.IsTrue(tiles[1].transform.Find("CurrentHighlightRing").gameObject.activeSelf, "Current unlocked Level 2 must show highlight ring");
            Assert.IsFalse(tiles[2].transform.Find("CurrentHighlightRing").gameObject.activeSelf);
        }

        private static int FindLegalSource(PuzzleState s)
        {
            for (int i = 0; i < s.TubeCount; i++)
                if (FindLegalDest(s, i) >= 0) return i;
            return -1;
        }

        private static int FindLegalDest(PuzzleState s, int src)
        {
            for (int j = 0; j < s.TubeCount; j++)
                if (PuzzleRules.CanPour(s, src, j)) return j;
            return -1;
        }
    }
}
