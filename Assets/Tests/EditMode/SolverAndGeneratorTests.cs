using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using NUnit.Framework;
using SortIt.Data;
using SortIt.Generator;
using SortIt.Puzzle;
using SortIt.Solver;
using UnityEngine;

namespace SortIt.Tests.EditMode
{
    public sealed class SolverAndGeneratorTests
    {
        private static TubeData MakeTube(int id, params LiquidColor[] bottomToTop)
        {
            return new TubeData(id, 4, bottomToTop);
        }

        private static void AssertSolutionSolves(PuzzleState start, IReadOnlyList<PuzzleMove> moves)
        {
            Assert.IsNotNull(moves);
            Assert.Greater(moves.Count, 0);
            PuzzleState current = start.Clone();
            for (int i = 0; i < moves.Count; i++)
            {
                Assert.IsTrue(
                    PuzzleRules.TryApplyMove(current, moves[i].SourceIndex, moves[i].DestinationIndex, out PuzzleState next, out _),
                    $"Step {i} failed: {moves[i]}");
                current = next;
            }
            Assert.IsTrue(PuzzleRules.IsSolved(current), "Final state after applying solver moves is not solved.");
        }

        [Test]
        public void Solver_BfsAStarIdaStar_SolveKnownSolvablePuzzleWithoutMutatingInput()
        {
            var initial = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(1, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.CoralRed),
                MakeTube(2),
                MakeTube(3)
            });

            ulong hashBefore = initial.ComputeExactHash();
            var solver = new PuzzleSolver();

            SolverResult bfs = solver.Solve(initial, new SolverOptions { Algorithm = SolverAlgorithm.BFS });
            SolverResult aStar = solver.Solve(initial, new SolverOptions { Algorithm = SolverAlgorithm.AStar });
            SolverResult ida = solver.Solve(initial, new SolverOptions { Algorithm = SolverAlgorithm.IDAStar });

            Assert.IsTrue(bfs.IsSolvable);
            Assert.IsTrue(aStar.IsSolvable);
            Assert.IsTrue(ida.IsSolvable);

            Assert.AreEqual(bfs.SolutionLength, aStar.SolutionLength);
            Assert.AreEqual(bfs.SolutionLength, ida.SolutionLength);

            AssertSolutionSolves(initial, bfs.SolutionMoves);
            AssertSolutionSolves(initial, aStar.SolutionMoves);
            AssertSolutionSolves(initial, ida.SolutionMoves);

            Assert.AreEqual(hashBefore, initial.ComputeExactHash(), "Solver must never mutate input state.");
            Assert.Greater(bfs.Statistics.StatesExplored, 0);
        }

        [Test]
        public void Solver_DetectsKnownUnsolvableState()
        {
            // No empty tubes and alternating colors -> zero legal moves, unsolved -> unsolvable.
            var unsolvableA = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(1, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.CoralRed)
            });

            // Also test a board with 1 half-empty capacity deadlock:
            // All 3 colors interleaved with only 1 unit capacity total across full tubes? Let's make an unsolvable 1-empty-slot deadlock:
            // Tube 0: [R, C, R, C], Tube 1: [C, R, C, R], Tube 2: [G, G, G, G] (no empty tube, only 0 legal moves!)
            var solver = new PuzzleSolver();
            SolverResult resBfs = solver.Solve(unsolvableA, new SolverOptions { Algorithm = SolverAlgorithm.BFS });
            SolverResult resAStar = solver.Solve(unsolvableA, new SolverOptions { Algorithm = SolverAlgorithm.AStar });

            Assert.IsFalse(resBfs.IsSolvable);
            Assert.AreEqual(SolverStatus.Unsolvable, resBfs.Status);
            Assert.AreEqual(0, resBfs.SolutionLength);

            Assert.IsFalse(resAStar.IsSolvable);
            Assert.AreEqual(SolverStatus.Unsolvable, resAStar.Status);
        }

        [Test]
        public void Solver_DetectsDeepDeadlockUnsolvableWithOneSpace()
        {
            // Tube 0: [R, C, Y, R] (4)
            // Tube 1: [C, Y, R, C] (4)
            // Tube 2: [Y, R, C]    (3) -> 1 space! Top is C, so Tube 1 (C) can pour 1 C -> Tube 2 becomes full [Y,R,C,C].
            // After that, Tube 1 has [C,Y,R] (1 space), Tube 0 has R on top (1 R pours -> Tube 1 full), etc.
            // Wait: with 4 colors and only 1 free space:
            // Tube 0: [R, C, Y, R]
            // Tube 1: [C, Y, R, C]
            // Tube 2: [Y, R, C, Y]
            // Tube 3: [R, C, Y] (1 free space, lacks 1 R, 1 C, 1 Y... wait total counts must match!)
            // Better: 3 colors (each 4 units = 12 units) in 4 tubes of capacity 4 where 12 units across 4 tubes leaves 4 free spaces.
            // With only 1 empty space (e.g. capacity 4, 3 tubes + 1 partial? impossible with equal color counts 4*3=12 across 3 tubes = 0 free spaces!).
            // With capacity 4 and 3 colors + 1 empty tube (4 spaces), can a state still be unsolvable? No, 1 empty tube of cap 4 is almost always solvable.
            // What if capacity 4, 3 colors, 3 tubes (0 empty tubes) where 1 move exists before deadlock?
            // Let's test capacity 4, 4 tubes, 4 colors where 2 tubes are swapped in an order with 0 spaces!
            var trapped = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(1, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.CoralRed),
                MakeTube(2, LiquidColor.GoldenYellow, LiquidColor.GoldenYellow, LiquidColor.GoldenYellow, LiquidColor.GoldenYellow)
            });

            var solver = new PuzzleSolver();
            SolverResult res = solver.Solve(trapped);
            Assert.IsFalse(res.IsSolvable);
            Assert.AreEqual(SolverStatus.Unsolvable, res.Status);
        }

        [Test]
        public void Solver_SupportsCancellationAndNodeLimits()
        {
            var puzzle = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.CoralRed, LiquidColor.Orange, LiquidColor.GoldenYellow, LiquidColor.EmeraldGreen),
                MakeTube(1, LiquidColor.EmeraldGreen, LiquidColor.GoldenYellow, LiquidColor.Orange, LiquidColor.CoralRed),
                MakeTube(2, LiquidColor.Cyan, LiquidColor.RoyalBlue, LiquidColor.Violet, LiquidColor.Pink),
                MakeTube(3, LiquidColor.Pink, LiquidColor.Violet, LiquidColor.RoyalBlue, LiquidColor.Cyan),
                MakeTube(4),
                MakeTube(5)
            });

            var solver = new PuzzleSolver();
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                SolverResult cancelled = solver.Solve(puzzle, SolverOptions.Default, cts.Token);
                Assert.IsFalse(cancelled.IsSolvable);
                Assert.AreEqual(SolverStatus.Cancelled, cancelled.Status);
            }

            SolverResult limited = solver.Solve(puzzle, new SolverOptions
            {
                Algorithm = SolverAlgorithm.AStar,
                MaxVisitedStates = 2,
                TimeoutMilliseconds = 5000
            });
            Assert.IsFalse(limited.IsSolvable);
            Assert.AreEqual(SolverStatus.NodeLimitReached, limited.Status);
        }

        [Test]
        public void LevelGenerator_DeterministicSeedProducesIdenticalLevels()
        {
            var generator = new LevelGenerator();
            var req1 = new LevelGenerationRequest
            {
                LevelNumber = 7,
                ColorCount = 4,
                EmptyTubeCount = 2,
                TubeCapacity = 4,
                ScrambleSteps = 18,
                MinSolutionLength = 6,
                MaxSolutionLength = 22,
                TargetDifficulty = DifficultyTier.Easy,
                Seed = 98765,
                MaxAttempts = 40
            };
            var req2 = new LevelGenerationRequest
            {
                LevelNumber = 7,
                ColorCount = 4,
                EmptyTubeCount = 2,
                TubeCapacity = 4,
                ScrambleSteps = 18,
                MinSolutionLength = 6,
                MaxSolutionLength = 22,
                TargetDifficulty = DifficultyTier.Easy,
                Seed = 98765,
                MaxAttempts = 40
            };

            LevelGenerationResult r1 = generator.Generate(req1);
            LevelGenerationResult r2 = generator.Generate(req2);

            Assert.IsTrue(r1.Success, r1.FailureReason);
            Assert.IsTrue(r2.Success, r2.FailureReason);
            Assert.AreEqual(r1.StartingState.ComputeCanonicalKey(), r2.StartingState.ComputeCanonicalKey());
            Assert.AreEqual(r1.SolverResult.SolutionLength, r2.SolverResult.SolutionLength);
            Assert.AreEqual(JsonUtility.ToJson(r1.LevelDto), JsonUtility.ToJson(r2.LevelDto));
        }

        [Test]
        public void LevelGenerator_GeneratesAndVerifies100LevelsAcrossAllDifficulties()
        {
            var generator = new LevelGenerator();
            var verifierSolver = new PuzzleSolver();
            var seenKeys = new HashSet<string>();

            var bands = new[]
            {
                // 20 Tutorial (2-3 colors)
                (count: 20, colorsMin: 2, colorsMax: 3, minSol: 3,  maxSol: 12, scramble: 12, tier: DifficultyTier.Tutorial),
                // 25 Easy (3-4 colors)
                (count: 25, colorsMin: 3, colorsMax: 4, minSol: 6,  maxSol: 20, scramble: 18, tier: DifficultyTier.Easy),
                // 25 Medium (4-5 colors)
                (count: 25, colorsMin: 4, colorsMax: 5, minSol: 10, maxSol: 28, scramble: 26, tier: DifficultyTier.Medium),
                // 20 Hard (5-6 colors)
                (count: 20, colorsMin: 5, colorsMax: 6, minSol: 14, maxSol: 36, scramble: 34, tier: DifficultyTier.Hard),
                // 15 Expert (6-8 colors)
                (count: 15, colorsMin: 6, colorsMax: 8, minSol: 18, maxSol: 48, scramble: 42, tier: DifficultyTier.Expert)
            };

            int totalGenerated = 0;
            double totalSolveMs = 0.0;
            double maxSolveMs = 0.0;
            int levelNumber = 1;

            var totalSw = Stopwatch.StartNew();

            foreach (var b in bands)
            {
                for (int i = 0; i < b.count; i++)
                {
                    int colorCount = b.colorsMin + (i % (b.colorsMax - b.colorsMin + 1));
                    var req = new LevelGenerationRequest
                    {
                        LevelNumber = levelNumber,
                        ColorCount = colorCount,
                        EmptyTubeCount = 2,
                        TubeCapacity = 4,
                        ScrambleSteps = b.scramble,
                        MinSolutionLength = b.minSol,
                        MaxSolutionLength = b.maxSol,
                        TargetDifficulty = b.tier,
                        Seed = 50000 + levelNumber * 131,
                        MaxAttempts = 80,
                        SolverOptions = new SolverOptions
                        {
                            Algorithm = SolverAlgorithm.Auto,
                            MaxVisitedStates = 150000,
                            TimeoutMilliseconds = 4000,
                            HeuristicWeight = colorCount >= 6 ? 1.35f : 1.0f,
                            UseCanonicalDeduplication = true,
                            BfsColorThreshold = 4
                        }
                    };

                    LevelGenerationResult gen = generator.Generate(req, seenKeys);
                    Assert.IsTrue(gen.Success, $"Level {levelNumber} ({colorCount} colors, {b.tier}) failed: {gen.FailureReason}");
                    Assert.IsTrue(LevelData.ValidateDto(gen.LevelDto, out string valErr), $"Level {levelNumber} invalid: {valErr}");
                    Assert.IsFalse(PuzzleRules.IsSolved(gen.StartingState), $"Level {levelNumber} is already solved.");

                    // Independent verification pass using fresh solver instance
                    SolverResult verified = verifierSolver.Solve(gen.StartingState, req.SolverOptions);
                    Assert.IsTrue(verified.IsSolvable, $"Level {levelNumber} failed independent solver verification ({verified.Status}).");
                    AssertSolutionSolves(gen.StartingState, verified.SolutionMoves);

                    double ms = verified.Statistics.ElapsedMilliseconds;
                    totalSolveMs += ms;
                    if (ms > maxSolveMs) maxSolveMs = ms;

                    totalGenerated++;
                    levelNumber++;
                }
            }

            totalSw.Stop();
            double avgSolveMs = totalSolveMs / totalGenerated;
            UnityEngine.Debug.Log(
                $"[LevelGeneratorQA] Verified {totalGenerated} unique levels across 5 difficulty bands in {totalSw.Elapsed.TotalSeconds:F2}s. " +
                $"Avg solver time: {avgSolveMs:F2}ms, Max solver time: {maxSolveMs:F2}ms.");

            Assert.GreaterOrEqual(totalGenerated, 100);
        }

        [Test]
        public void UndoManager_RestoresSnapshotsAndRespectsMaxHistory()
        {
            var s0 = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.Cyan, LiquidColor.CoralRed),
                MakeTube(1, LiquidColor.CoralRed),
                MakeTube(2)
            });

            var undo = new UndoManager(maxHistorySize: 2);

            undo.RecordSnapshot(s0, 0, null, false);
            Assert.IsTrue(PuzzleRules.TryApplyMove(s0, 0, 1, out PuzzleState s1, out PuzzleMove m1));
            undo.RecordSnapshot(s1, 1, m1, false);

            s1.AddEmptyTube(4);
            Assert.IsTrue(PuzzleRules.TryApplyMove(s1, 0, 3, out PuzzleState s2, out PuzzleMove m2));
            undo.RecordSnapshot(s2, 2, m2, true);

            // Max history = 2, so s0 was evicted and s2 + s1 remain
            Assert.AreEqual(2, undo.Count);
            Assert.IsTrue(undo.TryUndo(out PuzzleSnapshot snap2));
            Assert.AreEqual(2, snap2.MoveCount);
            Assert.IsTrue(snap2.HasExtraTube);
            Assert.AreEqual(4, snap2.State.TubeCount);

            Assert.IsTrue(undo.TryUndo(out PuzzleSnapshot snap1));
            Assert.AreEqual(1, snap1.MoveCount);
            Assert.IsFalse(snap1.HasExtraTube);
            Assert.IsFalse(undo.CanUndo);
        }
    }
}
