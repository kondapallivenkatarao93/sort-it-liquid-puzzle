using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using SortIt.Data;
using SortIt.Puzzle;
using SortIt.Solver;
using UnityEngine;

namespace SortIt.Tests.EditMode
{
    public sealed class PuzzleEngineAuditTests
    {
        private static TubeData MakeTube(int id, int capacity, params LiquidColor[] bottomToTop)
        {
            return new TubeData(id, capacity, bottomToTop);
        }

        private static Dictionary<LiquidColor, int> SnapshotColorHistogram(PuzzleState state)
        {
            var counts = new Dictionary<LiquidColor, int>();
            for (int i = 0; i < state.TubeCount; i++)
            {
                TubeData t = state.GetTube(i);
                for (int u = 0; u < t.FillCount; u++)
                {
                    LiquidColor c = t.GetUnitAt(u);
                    counts.TryGetValue(c, out int cur);
                    counts[c] = cur + 1;
                }
            }
            return counts;
        }

        private static int CountTotalUnits(PuzzleState state)
        {
            int sum = 0;
            for (int i = 0; i < state.TubeCount; i++)
                sum += state.GetTube(i).FillCount;
            return sum;
        }

        private static void AssertColorHistogramAndCapacities(PuzzleState state, Dictionary<LiquidColor, int> expected)
        {
            var actual = SnapshotColorHistogram(state);
            Assert.AreEqual(expected.Count, actual.Count, "Distinct color count mutated unexpectedly.");
            foreach (var kv in expected)
            {
                Assert.IsTrue(actual.TryGetValue(kv.Key, out int count), $"Missing color {kv.Key} after move.");
                Assert.AreEqual(kv.Value, count, $"Color conservation violated for {kv.Key}.");
            }
            for (int i = 0; i < state.TubeCount; i++)
            {
                TubeData t = state.GetTube(i);
                Assert.LessOrEqual(t.FillCount, t.Capacity, $"Tube {i} exceeded capacity.");
                Assert.GreaterOrEqual(t.FillCount, 0);
            }
        }

        private static void AssertValidOptimalSolution(PuzzleState initial, SolverResult res, string label)
        {
            Assert.IsNotNull(res, $"{label}: null SolverResult.");
            Assert.IsTrue(res.IsSolvable, $"{label}: expected Solvable, got {res.Status}.");

            Dictionary<LiquidColor, int> expectedHist = SnapshotColorHistogram(initial);
            int expectedTotal = CountTotalUnits(initial);
            PuzzleState cursor = initial.Clone();

            for (int i = 0; i < res.SolutionMoves.Count; i++)
            {
                PuzzleMove mv = res.SolutionMoves[i];
                Assert.IsTrue(
                    PuzzleRules.CanPour(cursor, mv.SourceIndex, mv.DestinationIndex),
                    $"{label}: step {i} move {mv} is not legal.");

                int calcAmount = PuzzleRules.CalculatePourAmount(cursor.GetTube(mv.SourceIndex), cursor.GetTube(mv.DestinationIndex));
                LiquidColor topColor = PuzzleRules.GetTopColor(cursor.GetTube(mv.SourceIndex));
                Assert.AreEqual(calcAmount, mv.Amount, $"{label}: step {i} move amount mismatch.");
                Assert.AreEqual(topColor, mv.Color, $"{label}: step {i} move color mismatch.");

                Assert.IsTrue(PuzzleRules.TryApplyMove(cursor, mv.SourceIndex, mv.DestinationIndex, out PuzzleState next, out _));
                cursor = next;

                Assert.AreEqual(expectedTotal, CountTotalUnits(cursor), $"{label}: total liquid units changed at step {i}.");
                AssertColorHistogramAndCapacities(cursor, expectedHist);
            }

            Assert.IsTrue(PuzzleRules.IsSolved(cursor), $"{label}: final state after replaying solution is not solved.");
        }

        [Test]
        public void Representation_BottomToTopOrderingAndCloneIsolationHold()
        {
            var t = MakeTube(7, 4, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.Violet);
            Assert.AreEqual(7, t.TubeId);
            Assert.AreEqual(4, t.Capacity);
            Assert.AreEqual(3, t.FillCount);
            Assert.AreEqual(1, t.AvailableCapacity);
            Assert.AreEqual(LiquidColor.CoralRed, t.GetUnitAt(0));
            Assert.AreEqual(LiquidColor.Cyan, t.GetUnitAt(1));
            Assert.AreEqual(LiquidColor.Violet, t.GetUnitAt(2));
            Assert.AreEqual(LiquidColor.Violet, t.GetTopColor());

            // Modifying cloned state does not affect source
            var state = new PuzzleState(new[] { t, MakeTube(8, 4) }, moveCount: 3);
            PuzzleState clone = state.Clone();
            clone.GetTube(0).PopUnits(1);
            clone.MoveCount = 99;

            Assert.AreEqual(3, state.GetTube(0).FillCount);
            Assert.AreEqual(LiquidColor.Violet, state.GetTube(0).GetTopColor());
            Assert.AreEqual(3, state.MoveCount);

            // Overflow/underflow throw explicitly
            Assert.Throws<InvalidOperationException>(() => MakeTube(0, 4, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan).PushUnits(LiquidColor.Cyan, 2));
            Assert.Throws<InvalidOperationException>(() => MakeTube(0, 4, LiquidColor.Cyan).PopUnits(2));
        }

        [Test]
        public void CoreScenarios_EmptySource_FullDest_MatchingAndDifferentColors_PartialAndMultiContiguous()
        {
            var empty = MakeTube(0, 4);
            var full = MakeTube(1, 4, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed);
            var threePinkTop = MakeTube(2, 4, LiquidColor.Cyan, LiquidColor.Pink, LiquidColor.Pink, LiquidColor.Pink);
            var partialPinkTop = MakeTube(3, 4, LiquidColor.Violet, LiquidColor.Pink);
            var blueTop = MakeTube(4, 4, LiquidColor.RoyalBlue);

            // 1. Empty source
            Assert.IsFalse(PuzzleRules.CanPour(empty, partialPinkTop));
            Assert.AreEqual(0, PuzzleRules.CalculatePourAmount(empty, partialPinkTop));

            // 2. Full destination
            Assert.IsFalse(PuzzleRules.CanPour(threePinkTop, full));
            Assert.AreEqual(0, PuzzleRules.CalculatePourAmount(threePinkTop, full));

            // 3. Different destination color
            Assert.IsFalse(PuzzleRules.CanPour(threePinkTop, blueTop));
            Assert.AreEqual(0, PuzzleRules.CalculatePourAmount(threePinkTop, blueTop));

            // 4. Matching destination + partial capacity (3 contiguous Pink -> space 2 => transfer 2)
            Assert.IsTrue(PuzzleRules.CanPour(threePinkTop, partialPinkTop));
            Assert.AreEqual(3, PuzzleRules.GetTopContiguousColorCount(threePinkTop));
            Assert.AreEqual(2, PuzzleRules.GetAvailableCapacity(partialPinkTop));
            Assert.AreEqual(2, PuzzleRules.CalculatePourAmount(threePinkTop, partialPinkTop));

            // 5. Multiple contiguous liquid units into empty destination (all 3 move, bottom Cyan remains)
            var state = new PuzzleState(new[] { threePinkTop, MakeTube(5, 4) });
            Assert.IsTrue(PuzzleRules.TryApplyMove(state, 0, 1, out PuzzleState afterMulti, out PuzzleMove mv));
            Assert.AreEqual(3, mv.Amount);
            Assert.AreEqual(LiquidColor.Pink, mv.Color);
            Assert.AreEqual(1, afterMulti.GetTube(0).FillCount);
            Assert.AreEqual(LiquidColor.Cyan, afterMulti.GetTube(0).GetTopColor());
            Assert.AreEqual(3, afterMulti.GetTube(1).FillCount);
        }

        [Test]
        public void WinCondition_OneColorCompletedTube_MultipleEmptyTubes_DuplicateColorRejected()
        {
            var singleCompletedWithTwoEmpty = new PuzzleState(new[]
            {
                MakeTube(0, 4, LiquidColor.EmeraldGreen, LiquidColor.EmeraldGreen, LiquidColor.EmeraldGreen, LiquidColor.EmeraldGreen),
                MakeTube(1, 4),
                MakeTube(2, 4)
            });
            Assert.IsTrue(PuzzleRules.IsSolved(singleCompletedWithTwoEmpty));

            // Two full tubes containing the SAME color violates grouping each color in its own single tube
            var duplicateCompletedColor = new PuzzleState(new[]
            {
                MakeTube(0, 4, LiquidColor.EmeraldGreen, LiquidColor.EmeraldGreen, LiquidColor.EmeraldGreen, LiquidColor.EmeraldGreen),
                MakeTube(1, 4, LiquidColor.EmeraldGreen, LiquidColor.EmeraldGreen, LiquidColor.EmeraldGreen, LiquidColor.EmeraldGreen),
                MakeTube(2, 4)
            });
            Assert.IsFalse(PuzzleRules.IsSolved(duplicateCompletedColor));

            // Already solved puzzle returns 0 moves from solver without mutating input
            ulong exactBefore = singleCompletedWithTwoEmpty.ComputeExactHash();
            var solver = new PuzzleSolver();
            SolverResult solvedRes = solver.Solve(singleCompletedWithTwoEmpty, new SolverOptions { Algorithm = SolverAlgorithm.AStar });
            Assert.IsTrue(solvedRes.IsSolvable);
            Assert.AreEqual(SolverStatus.Solved, solvedRes.Status);
            Assert.AreEqual(0, solvedRes.SolutionLength);
            Assert.AreEqual(exactBefore, singleCompletedWithTwoEmpty.ComputeExactHash());
        }

        [Test]
        public void InvalidStatesAndMismatchedMoveDescriptors_AreRejectedWithoutMutation()
        {
            // Non-uniform tube capacities rejected
            var mixedCaps = new PuzzleState(new[]
            {
                MakeTube(0, 4, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed),
                MakeTube(1, 6, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan),
                MakeTube(2, 4)
            });
            Assert.IsFalse(PuzzleRules.ValidateState(mixedCaps, out string capErr));
            StringAssert.Contains("capacity", capErr);

            // Unbalanced color unit counts rejected
            var badCounts = new PuzzleState(new[]
            {
                MakeTube(0, 4, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed),
                MakeTube(1, 4, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan)
            });
            Assert.IsFalse(PuzzleRules.ValidateState(badCounts, out _));

            // Out-of-range color enum rejected safely
            var invalidEnumState = new PuzzleState(new[]
            {
                MakeTube(0, 4, (LiquidColor)99, (LiquidColor)99, (LiquidColor)99, (LiquidColor)99),
                MakeTube(1, 4)
            });
            Assert.IsFalse(PuzzleRules.ValidateState(invalidEnumState, out _));

            // LevelData DTO validation rejects already-solved board
            var dto = new LevelDataDto
            {
                levelNumber = 1,
                numberOfColors = 2,
                tubeCapacity = 4,
                emptyTubes = 1,
                tubes = new[]
                {
                    new SerializedTubeData { tubeId = 0, capacity = 4, units = new[] { LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed } },
                    new SerializedTubeData { tubeId = 1, capacity = 4, units = new[] { LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan } },
                    new SerializedTubeData { tubeId = 2, capacity = 4, units = Array.Empty<LiquidColor>() }
                }
            };
            Assert.IsFalse(LevelData.ValidateDto(dto, out _));

            // Mismatched explicit PuzzleMove color or amount leaves state unchanged
            var validState = new PuzzleState(new[]
            {
                MakeTube(0, 4, LiquidColor.Cyan, LiquidColor.CoralRed),
                MakeTube(1, 4)
            });
            ulong hashBefore = validState.ComputeExactHash();
            PuzzleState wrongColorRes = PuzzleRules.ApplyMove(validState, new PuzzleMove(0, 1, 1, LiquidColor.Violet));
            PuzzleState wrongAmountRes = PuzzleRules.ApplyMove(validState, new PuzzleMove(0, 1, 3, LiquidColor.CoralRed));
            Assert.AreEqual(hashBefore, wrongColorRes.ComputeExactHash());
            Assert.AreEqual(0, wrongColorRes.MoveCount);
            Assert.AreEqual(hashBefore, wrongAmountRes.ComputeExactHash());
            Assert.AreEqual(0, wrongAmountRes.MoveCount);
            Assert.AreEqual(hashBefore, validState.ComputeExactHash());
        }

        [Test]
        public void ColorConservationAndCapacityInvariant_HoldOverMultiStepLegalPlay()
        {
            var initial = new PuzzleState(new[]
            {
                MakeTube(0, 4, LiquidColor.CoralRed, LiquidColor.Orange, LiquidColor.Cyan, LiquidColor.Violet),
                MakeTube(1, 4, LiquidColor.Violet, LiquidColor.Cyan, LiquidColor.Orange, LiquidColor.CoralRed),
                MakeTube(2, 4, LiquidColor.Orange, LiquidColor.Violet, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(3, 4, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Violet, LiquidColor.Orange),
                MakeTube(4, 4),
                MakeTube(5, 4)
            });

            Dictionary<LiquidColor, int> expectedHist = SnapshotColorHistogram(initial);
            int expectedTotal = CountTotalUnits(initial);
            var rng = new System.Random(2026);
            PuzzleState cur = initial.Clone();
            var legalMoves = new List<PuzzleMove>();

            for (int step = 0; step < 60 && !PuzzleRules.IsSolved(cur); step++)
            {
                PuzzleRules.GetLegalMoves(cur, legalMoves);
                if (legalMoves.Count == 0)
                    break;

                // Verify GetLegalMoves never contradicts CanPour & CalculatePourAmount
                foreach (PuzzleMove lm in legalMoves)
                {
                    Assert.IsTrue(PuzzleRules.CanPour(cur, lm.SourceIndex, lm.DestinationIndex));
                    Assert.AreEqual(
                        PuzzleRules.CalculatePourAmount(cur.GetTube(lm.SourceIndex), cur.GetTube(lm.DestinationIndex)),
                        lm.Amount);
                    Assert.AreEqual(PuzzleRules.GetTopColor(cur.GetTube(lm.SourceIndex)), lm.Color);
                }

                PuzzleMove chosen = legalMoves[rng.Next(legalMoves.Count)];
                cur = PuzzleRules.ApplyMove(cur, chosen);

                Assert.AreEqual(expectedTotal, CountTotalUnits(cur));
                AssertColorHistogramAndCapacities(cur, expectedHist);
            }
        }

        [Test]
        public void StateHashing_HandlesEquivalentPermutationsAndLargeCapacitiesWithoutCollision()
        {
            // Canonical vs exact hash across permuted tubes & multiple empty tubes
            var p1 = new PuzzleState(new[]
            {
                MakeTube(0, 4, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(1, 4),
                MakeTube(2, 4, LiquidColor.Violet, LiquidColor.Orange, LiquidColor.Pink),
                MakeTube(3, 4)
            });
            var p2 = new PuzzleState(new[]
            {
                MakeTube(10, 4, LiquidColor.Violet, LiquidColor.Orange, LiquidColor.Pink),
                MakeTube(11, 4),
                MakeTube(12, 4),
                MakeTube(13, 4, LiquidColor.CoralRed, LiquidColor.Cyan)
            });

            Assert.AreNotEqual(p1.ComputeExactHash(), p2.ComputeExactHash());
            Assert.AreEqual(p1.ComputeCanonicalHash(), p2.ComputeCanonicalHash());
            Assert.AreEqual(p1.ComputeCanonicalKey(), p2.ComputeCanonicalKey());

            // Large capacities (> 14) must not truncate or wrap bits (16 != 0, 15th unit distinct)
            var unitsA = new LiquidColor[16];
            var unitsB = new LiquidColor[16];
            for (int i = 0; i < 16; i++)
            {
                unitsA[i] = LiquidColor.CoralRed;
                unitsB[i] = i == 15 ? LiquidColor.Cyan : LiquidColor.CoralRed;
            }
            var bigA = new PuzzleState(new[] { MakeTube(0, 16, unitsA) });
            var bigB = new PuzzleState(new[] { MakeTube(0, 16, unitsB) });

            Assert.AreNotEqual(bigA.ComputeExactHash(), bigB.ComputeExactHash());
            Assert.AreNotEqual(bigA.ComputeCanonicalHash(), bigB.ComputeCanonicalHash());
            Assert.AreNotEqual(bigA.ComputeCanonicalKey(), bigB.ComputeCanonicalKey());
        }

        [Test]
        public void Solvers_BfsAStarIdaStar_MatchOptimalLengthsAcrossPermutedAndMultiEmptyBoards()
        {
            // 4-color puzzle with 2 empty tubes (solvable, non-trivial)
            var board4 = new PuzzleState(new[]
            {
                MakeTube(0, 4, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.Orange, LiquidColor.Violet),
                MakeTube(1, 4, LiquidColor.Violet, LiquidColor.Orange, LiquidColor.Cyan, LiquidColor.CoralRed),
                MakeTube(2, 4, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Violet, LiquidColor.Orange),
                MakeTube(3, 4, LiquidColor.Orange, LiquidColor.Violet, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(4, 4),
                MakeTube(5, 4)
            });

            // Canonical permutation of board4 with an extra 3rd empty tube (simulating Add-a-Tube)
            var board4PermutedExtraEmpty = new PuzzleState(new[]
            {
                MakeTube(0, 4),
                MakeTube(1, 4, LiquidColor.Orange, LiquidColor.Violet, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(2, 4),
                MakeTube(3, 4, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.Orange, LiquidColor.Violet),
                MakeTube(4, 4, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Violet, LiquidColor.Orange),
                MakeTube(5, 4),
                MakeTube(6, 4, LiquidColor.Violet, LiquidColor.Orange, LiquidColor.Cyan, LiquidColor.CoralRed)
            });

            var solver = new PuzzleSolver();
            ulong origHash = board4.ComputeExactHash();

            SolverResult bfsCanon = solver.Solve(board4, new SolverOptions { Algorithm = SolverAlgorithm.BFS, UseCanonicalDeduplication = true, MaxVisitedStates = 200000 });
            SolverResult bfsExact = solver.Solve(board4, new SolverOptions { Algorithm = SolverAlgorithm.BFS, UseCanonicalDeduplication = false, MaxVisitedStates = 200000 });
            SolverResult aStarOpt = solver.Solve(board4, new SolverOptions { Algorithm = SolverAlgorithm.AStar, HeuristicWeight = 1.0f, UseCanonicalDeduplication = true, MaxVisitedStates = 200000 });
            SolverResult idaOpt = solver.Solve(board4, new SolverOptions { Algorithm = SolverAlgorithm.IDAStar, HeuristicWeight = 1.0f, UseCanonicalDeduplication = true, MaxVisitedStates = 200000 });

            AssertValidOptimalSolution(board4, bfsCanon, "BFS(Canonical)");
            AssertValidOptimalSolution(board4, bfsExact, "BFS(Exact)");
            AssertValidOptimalSolution(board4, aStarOpt, "A*(W=1)");
            AssertValidOptimalSolution(board4, idaOpt, "IDA*(W=1)");

            // All optimal configurations must agree strictly on minimum move count
            Assert.AreEqual(bfsExact.SolutionLength, bfsCanon.SolutionLength, "Canonical pruning diverged from exact BFS optimal length.");
            Assert.AreEqual(bfsCanon.SolutionLength, aStarOpt.SolutionLength, "Optimal A* diverged from BFS shortest length.");
            Assert.AreEqual(bfsCanon.SolutionLength, idaOpt.SolutionLength, "Optimal IDA* diverged from BFS shortest length.");
            Assert.AreEqual(origHash, board4.ComputeExactHash(), "Original state mutated during solver benchmark.");

            // Test permuted board with 3 empty tubes across A* & IDA* & Async solver
            SolverResult aStarPerm = solver.Solve(board4PermutedExtraEmpty, new SolverOptions { Algorithm = SolverAlgorithm.AStar, HeuristicWeight = 1.0f });
            SolverResult idaPerm = solver.Solve(board4PermutedExtraEmpty, new SolverOptions { Algorithm = SolverAlgorithm.IDAStar, HeuristicWeight = 1.0f });
            SolverResult asyncRes = solver.SolveAsync(board4PermutedExtraEmpty, SolverOptions.Default).GetAwaiter().GetResult();

            AssertValidOptimalSolution(board4PermutedExtraEmpty, aStarPerm, "A*(3 Empty Permuted)");
            AssertValidOptimalSolution(board4PermutedExtraEmpty, idaPerm, "IDA*(3 Empty Permuted)");
            AssertValidOptimalSolution(board4PermutedExtraEmpty, asyncRes, "SolveAsync");
            Assert.AreEqual(aStarPerm.SolutionLength, idaPerm.SolutionLength);

            UnityEngine.Debug.Log(
                $"[AuditBenchmark] 4-Color OptimalLen={bfsCanon.SolutionLength} | " +
                $"BFS(Canon)={bfsCanon.Statistics.StatesExplored} states ({bfsCanon.Statistics.ElapsedMilliseconds:F2}ms), " +
                $"BFS(Exact)={bfsExact.Statistics.StatesExplored} states ({bfsExact.Statistics.ElapsedMilliseconds:F2}ms), " +
                $"A*(W=1)={aStarOpt.Statistics.StatesExplored} states ({aStarOpt.Statistics.ElapsedMilliseconds:F2}ms), " +
                $"IDA*(W=1)={idaOpt.Statistics.StatesExplored} states ({idaOpt.Statistics.ElapsedMilliseconds:F2}ms)");
        }
    }
}
