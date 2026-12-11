using System;

namespace SortIt.Data
{
    /// <summary>
    /// Immutable snapshot of a puzzle state and move metadata used for Undo/Redo.
    /// </summary>
    public sealed class PuzzleSnapshot
    {
        public PuzzleState State { get; }
        public int MoveCount { get; }
        public PuzzleMove? LastMove { get; }
        public bool HasExtraTube { get; }

        public PuzzleSnapshot(PuzzleState state, int moveCount, PuzzleMove? lastMove = null, bool hasExtraTube = false)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));

            State = state.Clone();
            State.MoveCount = moveCount;
            MoveCount = moveCount;
            LastMove = lastMove;
            HasExtraTube = hasExtraTube;
        }
    }
}
