using System;
using System.Collections.Generic;
using SortIt.Data;

namespace SortIt.Puzzle
{
    /// <summary>
    /// Deterministic rule engine shared by gameplay, solver, and procedural level generator.
    /// </summary>
    public static class PuzzleRules
    {
        public static bool CanPour(TubeData source, TubeData destination)
        {
            if (source == null || destination == null)
                return false;
            if (ReferenceEquals(source, destination))
                return false;
            if (source.IsEmpty)
                return false;
            if (GetAvailableCapacity(destination) <= 0)
                return false;
            if (destination.IsEmpty)
                return true;

            return GetTopColor(source) == GetTopColor(destination);
        }

        public static bool CanPour(PuzzleState state, int sourceIndex, int destinationIndex)
        {
            if (state == null || sourceIndex == destinationIndex)
                return false;
            if ((uint)sourceIndex >= (uint)state.TubeCount || (uint)destinationIndex >= (uint)state.TubeCount)
                return false;

            return CanPour(state.GetTube(sourceIndex), state.GetTube(destinationIndex));
        }

        public static LiquidColor GetTopColor(TubeData tube)
        {
            return tube != null ? tube.GetTopColor() : LiquidColor.None;
        }

        public static int GetTopContiguousColorCount(TubeData tube)
        {
            return tube != null ? tube.GetTopContiguousCount() : 0;
        }

        public static int GetAvailableCapacity(TubeData tube)
        {
            return tube != null ? Math.Max(0, tube.AvailableCapacity) : 0;
        }

        public static int CalculatePourAmount(TubeData source, TubeData destination)
        {
            if (!CanPour(source, destination))
                return 0;

            int contiguous = GetTopContiguousColorCount(source);
            int available = GetAvailableCapacity(destination);
            return Math.Min(contiguous, available);
        }

        /// <summary>
        /// Returns a new PuzzleState with the move applied if valid.
        /// Never mutates the input state; invalid moves return an unchanged clone.
        /// </summary>
        public static PuzzleState ApplyMove(PuzzleState state, PuzzleMove move)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));

            PuzzleState next = state.Clone();
            if (!CanPour(next, move.SourceIndex, move.DestinationIndex))
                return next;

            TubeData src = next.GetTube(move.SourceIndex);
            TubeData dst = next.GetTube(move.DestinationIndex);
            LiquidColor topColor = GetTopColor(src);
            if (move.Color != LiquidColor.None && move.Color != topColor)
                return next;

            int amount = CalculatePourAmount(src, dst);
            if (amount <= 0)
                return next;
            if (move.Amount > 0 && move.Amount != amount)
                return next;

            LiquidColor color = src.PopUnits(amount);
            dst.PushUnits(color, amount);
            next.MoveCount = state.MoveCount + 1;
            return next;
        }

        /// <summary>
        /// Attempts to apply a move from sourceIndex to destinationIndex without mutating state.
        /// Returns false and outputs null nextState when the move is invalid.
        /// </summary>
        public static bool TryApplyMove(
            PuzzleState state,
            int sourceIndex,
            int destinationIndex,
            out PuzzleState nextState,
            out PuzzleMove appliedMove)
        {
            nextState = null;
            appliedMove = default;

            if (!CanPour(state, sourceIndex, destinationIndex))
                return false;

            TubeData src = state.GetTube(sourceIndex);
            TubeData dst = state.GetTube(destinationIndex);
            int amount = CalculatePourAmount(src, dst);
            if (amount <= 0)
                return false;

            LiquidColor topColor = GetTopColor(src);
            appliedMove = new PuzzleMove(sourceIndex, destinationIndex, amount, topColor);
            nextState = state.Clone();

            TubeData nextSrc = nextState.GetTube(sourceIndex);
            TubeData nextDst = nextState.GetTube(destinationIndex);
            nextSrc.PopUnits(amount);
            nextDst.PushUnits(topColor, amount);
            nextState.MoveCount = state.MoveCount + 1;
            return true;
        }

        /// <summary>
        /// Applies a valid move directly in-place on a mutable cloned state (used internally by high-speed solver/generator).
        /// </summary>
        public static bool ApplyMoveInPlace(PuzzleState mutableState, int sourceIndex, int destinationIndex, out PuzzleMove appliedMove)
        {
            appliedMove = default;
            if (!CanPour(mutableState, sourceIndex, destinationIndex))
                return false;

            TubeData src = mutableState.GetTube(sourceIndex);
            TubeData dst = mutableState.GetTube(destinationIndex);
            int amount = CalculatePourAmount(src, dst);
            if (amount <= 0)
                return false;

            LiquidColor color = src.PopUnits(amount);
            dst.PushUnits(color, amount);
            mutableState.MoveCount++;
            appliedMove = new PuzzleMove(sourceIndex, destinationIndex, amount, color);
            return true;
        }

        public static bool IsSolved(PuzzleState state)
        {
            if (state == null || state.TubeCount == 0)
                return false;

            bool hasAnyFilledTube = false;
            int completedColorMask = 0;

            for (int i = 0; i < state.TubeCount; i++)
            {
                TubeData tube = state.GetTube(i);
                if (tube == null)
                    return false;
                if (tube.IsEmpty)
                    continue;

                hasAnyFilledTube = true;
                if (!tube.IsFull || !tube.IsAllSameColor())
                    return false;

                int colorBit = 1 << (int)tube.GetTopColor();
                if ((completedColorMask & colorBit) != 0)
                    return false; // Each color must occupy only one completed tube
                completedColorMask |= colorBit;
            }
            return hasAnyFilledTube;
        }

        public static List<PuzzleMove> GetLegalMoves(PuzzleState state)
        {
            var moves = new List<PuzzleMove>();
            GetLegalMoves(state, moves);
            return moves;
        }

        public static void GetLegalMoves(PuzzleState state, List<PuzzleMove> results)
        {
            if (results == null)
                throw new ArgumentNullException(nameof(results));

            results.Clear();
            if (state == null)
                return;

            int count = state.TubeCount;
            for (int src = 0; src < count; src++)
            {
                TubeData srcTube = state.GetTube(src);
                if (srcTube.IsEmpty)
                    continue;

                LiquidColor topColor = GetTopColor(srcTube);
                int contiguous = GetTopContiguousColorCount(srcTube);

                for (int dst = 0; dst < count; dst++)
                {
                    if (src == dst)
                        continue;

                    TubeData dstTube = state.GetTube(dst);
                    if (!CanPour(srcTube, dstTube))
                        continue;

                    int amount = Math.Min(contiguous, GetAvailableCapacity(dstTube));
                    results.Add(new PuzzleMove(src, dst, amount, topColor));
                }
            }
        }

        /// <summary>
        /// Structural validation verifying capacities, valid non-None colors, and color unit counts.
        /// </summary>
        public static bool ValidateState(PuzzleState state, out string error)
        {
            if (state == null || state.TubeCount == 0)
            {
                error = "PuzzleState is null or contains no tubes.";
                return false;
            }

            TubeData firstTube = state.GetTube(0);
            if (firstTube == null || firstTube.Capacity <= 0)
            {
                error = "Tube 0 is null or has non-positive capacity.";
                return false;
            }

            int expectedCapacity = firstTube.Capacity;
            var colorCounts = new Dictionary<LiquidColor, int>();

            for (int i = 0; i < state.TubeCount; i++)
            {
                TubeData tube = state.GetTube(i);
                if (tube == null)
                {
                    error = $"Tube {i} is null.";
                    return false;
                }
                if (tube.Capacity <= 0)
                {
                    error = $"Tube {i} has non-positive capacity {tube.Capacity}.";
                    return false;
                }
                if (tube.Capacity != expectedCapacity)
                {
                    error = $"Tube {i} capacity ({tube.Capacity}) does not match uniform board capacity ({expectedCapacity}).";
                    return false;
                }
                if (tube.FillCount > tube.Capacity)
                {
                    error = $"Tube {i} exceeds capacity ({tube.FillCount}/{tube.Capacity}).";
                    return false;
                }

                for (int u = 0; u < tube.FillCount; u++)
                {
                    LiquidColor c = tube.GetUnitAt(u);
                    if (c == LiquidColor.None || !Enum.IsDefined(typeof(LiquidColor), c))
                    {
                        error = $"Tube {i} has invalid color {c} at slot {u}.";
                        return false;
                    }
                    colorCounts.TryGetValue(c, out int cur);
                    colorCounts[c] = cur + 1;
                }
            }

            if (colorCounts.Count == 0)
            {
                error = "PuzzleState contains no liquid units.";
                return false;
            }

            foreach (var kv in colorCounts)
            {
                if (kv.Value != expectedCapacity)
                {
                    error = $"Color {kv.Key} has {kv.Value} units, expected {expectedCapacity}.";
                    return false;
                }
            }

            error = null;
            return true;
        }
    }
}
