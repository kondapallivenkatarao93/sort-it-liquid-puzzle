using System.Collections.Generic;
using NUnit.Framework;
using SortIt.Data;
using SortIt.Puzzle;

namespace SortIt.Tests.EditMode
{
    public sealed class PuzzleRulesTests
    {
        private static TubeData MakeTube(int id, params LiquidColor[] bottomToTop)
        {
            return new TubeData(id, 4, bottomToTop);
        }

        [Test]
        public void EmptySource_CannotPour()
        {
            var src = MakeTube(0);
            var dst = MakeTube(1, LiquidColor.CoralRed);

            Assert.IsFalse(PuzzleRules.CanPour(src, dst));
            Assert.AreEqual(0, PuzzleRules.CalculatePourAmount(src, dst));
            Assert.AreEqual(LiquidColor.None, PuzzleRules.GetTopColor(src));
            Assert.AreEqual(0, PuzzleRules.GetTopContiguousColorCount(src));
        }

        [Test]
        public void EmptyDestination_CanPourAndTransfersTopContiguous()
        {
            var src = MakeTube(0, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.CoralRed);
            var dst = MakeTube(1);

            Assert.IsTrue(PuzzleRules.CanPour(src, dst));
            Assert.AreEqual(4, PuzzleRules.GetAvailableCapacity(dst));
            Assert.AreEqual(2, PuzzleRules.GetTopContiguousColorCount(src));
            Assert.AreEqual(2, PuzzleRules.CalculatePourAmount(src, dst));
        }

        [Test]
        public void FullDestination_CannotPour()
        {
            var src = MakeTube(0, LiquidColor.CoralRed);
            var dst = MakeTube(1, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed);

            Assert.AreEqual(0, PuzzleRules.GetAvailableCapacity(dst));
            Assert.IsFalse(PuzzleRules.CanPour(src, dst));
            Assert.AreEqual(0, PuzzleRules.CalculatePourAmount(src, dst));
        }

        [Test]
        public void DifferentDestinationTopColor_CannotPour()
        {
            var src = MakeTube(0, LiquidColor.Cyan, LiquidColor.Orange);
            var dst = MakeTube(1, LiquidColor.Violet);

            Assert.IsFalse(PuzzleRules.CanPour(src, dst));
            Assert.AreEqual(0, PuzzleRules.CalculatePourAmount(src, dst));
        }

        [Test]
        public void MatchingDestinationTopColor_CanPour()
        {
            var src = MakeTube(0, LiquidColor.Cyan, LiquidColor.Orange);
            var dst = MakeTube(1, LiquidColor.Orange);

            Assert.IsTrue(PuzzleRules.CanPour(src, dst));
            Assert.AreEqual(1, PuzzleRules.CalculatePourAmount(src, dst));
        }

        [Test]
        public void PartialCapacity_LimitsTransferredContiguousUnits()
        {
            var src = MakeTube(0, LiquidColor.Cyan, LiquidColor.Orange, LiquidColor.Orange, LiquidColor.Orange);
            var dst = MakeTube(1, LiquidColor.RoyalBlue, LiquidColor.Orange);

            Assert.IsTrue(PuzzleRules.CanPour(src, dst));
            Assert.AreEqual(3, PuzzleRules.GetTopContiguousColorCount(src));
            Assert.AreEqual(2, PuzzleRules.GetAvailableCapacity(dst));
            Assert.AreEqual(2, PuzzleRules.CalculatePourAmount(src, dst));

            var state = new PuzzleState(new[] { src, dst });
            PuzzleState next = PuzzleRules.ApplyMove(state, new PuzzleMove(0, 1));

            // Original untouched
            Assert.AreEqual(4, state.GetTube(0).FillCount);
            Assert.AreEqual(2, state.GetTube(1).FillCount);
            Assert.AreEqual(0, state.MoveCount);

            // Cloned updated
            Assert.AreEqual(2, next.GetTube(0).FillCount);
            Assert.AreEqual(LiquidColor.Orange, next.GetTube(0).GetTopColor());
            Assert.AreEqual(4, next.GetTube(1).FillCount);
            Assert.AreEqual(1, next.MoveCount);
        }

        [Test]
        public void MultipleContiguousUnits_TransfersEntireGroupWhenSpacePermits()
        {
            var src = MakeTube(0, LiquidColor.EmeraldGreen, LiquidColor.Pink, LiquidColor.Pink, LiquidColor.Pink);
            var dst = MakeTube(1);

            var state = new PuzzleState(new[] { src, dst });
            bool ok = PuzzleRules.TryApplyMove(state, 0, 1, out PuzzleState next, out PuzzleMove move);

            Assert.IsTrue(ok);
            Assert.AreEqual(3, move.Amount);
            Assert.AreEqual(LiquidColor.Pink, move.Color);
            Assert.AreEqual(1, next.GetTube(0).FillCount);
            Assert.AreEqual(LiquidColor.EmeraldGreen, next.GetTube(0).GetTopColor());
            Assert.AreEqual(3, next.GetTube(1).FillCount);
        }

        [Test]
        public void InvalidMove_DoesNotMutatePuzzleState()
        {
            var state = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(1, LiquidColor.Violet)
            });

            ulong hashBefore = state.ComputeExactHash();

            Assert.IsFalse(PuzzleRules.TryApplyMove(state, 0, 1, out PuzzleState rejected, out _));
            Assert.IsNull(rejected);

            // Self pour
            Assert.IsFalse(PuzzleRules.TryApplyMove(state, 0, 0, out rejected, out _));
            Assert.IsNull(rejected);

            // Out-of-bounds
            Assert.IsFalse(PuzzleRules.TryApplyMove(state, -1, 1, out rejected, out _));
            Assert.IsFalse(PuzzleRules.TryApplyMove(state, 0, 99, out rejected, out _));

            // ApplyMove returns unchanged state clone
            PuzzleState unchanged = PuzzleRules.ApplyMove(state, new PuzzleMove(0, 1));
            Assert.AreEqual(hashBefore, state.ComputeExactHash());
            Assert.AreEqual(hashBefore, unchanged.ComputeExactHash());
            Assert.AreEqual(0, unchanged.MoveCount);
        }

        [Test]
        public void SolvedState_RequiresFullMonochromeOrEmptyTubes()
        {
            var solved = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed),
                MakeTube(1, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan),
                MakeTube(2)
            });
            Assert.IsTrue(PuzzleRules.IsSolved(solved));

            var partialMonochrome = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed),
                MakeTube(1, LiquidColor.CoralRed)
            });
            Assert.IsFalse(PuzzleRules.IsSolved(partialMonochrome));

            var mixedTube = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(1, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.CoralRed),
                MakeTube(2)
            });
            Assert.IsFalse(PuzzleRules.IsSolved(mixedTube));

            var allEmpty = new PuzzleState(new[] { MakeTube(0), MakeTube(1) });
            Assert.IsFalse(PuzzleRules.IsSolved(allEmpty));
        }

        [Test]
        public void GetLegalMoves_MatchesRuleEngine()
        {
            var state = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.Cyan, LiquidColor.CoralRed),
                MakeTube(1, LiquidColor.CoralRed, LiquidColor.CoralRed),
                MakeTube(2),
                MakeTube(3, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan, LiquidColor.Cyan)
            });

            List<PuzzleMove> moves = PuzzleRules.GetLegalMoves(state);
            // 0 -> 1 (1x CoralRed), 0 -> 2 (1x CoralRed)
            // 1 -> 0 (2x CoralRed), 1 -> 2 (2x CoralRed)
            // 3 -> 2 (4x Cyan)
            Assert.AreEqual(5, moves.Count);
        }

        [Test]
        public void StateHashing_CanonicalKeyIsPermutationInvariant()
        {
            var a = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(1, LiquidColor.GoldenYellow),
                MakeTube(2)
            });
            var b = new PuzzleState(new[]
            {
                MakeTube(0),
                MakeTube(1, LiquidColor.GoldenYellow),
                MakeTube(2, LiquidColor.CoralRed, LiquidColor.Cyan)
            });

            Assert.AreNotEqual(a.ComputeExactHash(), b.ComputeExactHash());
            Assert.AreEqual(a.ComputeCanonicalHash(), b.ComputeCanonicalHash());
            Assert.AreEqual(a.ComputeCanonicalKey(), b.ComputeCanonicalKey());
        }

        [Test]
        public void LevelDataJson_RoundTripAndValidation()
        {
            var state = new PuzzleState(new[]
            {
                MakeTube(0, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Cyan),
                MakeTube(1, LiquidColor.Cyan, LiquidColor.CoralRed, LiquidColor.Cyan, LiquidColor.CoralRed),
                MakeTube(2),
                MakeTube(3)
            });

            var level = UnityEngine.ScriptableObject.CreateInstance<LevelData>();
            level.Initialize(1, 2, 4, 2, DifficultyTier.Tutorial, 6, 5, 42, 2.5f, state);

            Assert.IsTrue(level.Validate(out string err), err);
            string json = level.ToJson(true);
            LevelDataDto parsed = LevelData.FromJson(json);

            Assert.AreEqual(1, parsed.levelNumber);
            Assert.AreEqual(2, parsed.numberOfColors);
            PuzzleState restored = LevelData.CreateStateFromDto(parsed);
            Assert.AreEqual(state.ComputeCanonicalKey(), restored.ComputeCanonicalKey());

            UnityEngine.Object.DestroyImmediate(level);
        }
    }
}
