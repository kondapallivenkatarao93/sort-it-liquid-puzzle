using System;
using System.Collections.Generic;
using SortIt.Data;

namespace SortIt.Puzzle
{
    /// <summary>
    /// Bounded snapshot stack for puzzle undo support.
    /// </summary>
    public sealed class UndoManager
    {
        private readonly List<PuzzleSnapshot> _history;
        public int MaxHistorySize { get; private set; }
        public int Count => _history.Count;
        public bool CanUndo => _history.Count > 0;

        public UndoManager(int maxHistorySize = 25)
        {
            MaxHistorySize = Math.Max(1, maxHistorySize);
            _history = new List<PuzzleSnapshot>(MaxHistorySize);
        }

        public void ConfigureMaxHistory(int maxHistorySize)
        {
            MaxHistorySize = Math.Max(1, maxHistorySize);
            while (_history.Count > MaxHistorySize)
            {
                _history.RemoveAt(0);
            }
        }

        public void RecordSnapshot(PuzzleState state, int moveCount, PuzzleMove? lastMove = null, bool hasExtraTube = false)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));

            if (_history.Count >= MaxHistorySize)
            {
                _history.RemoveAt(0);
            }
            _history.Add(new PuzzleSnapshot(state, moveCount, lastMove, hasExtraTube));
        }

        public bool TryUndo(out PuzzleSnapshot snapshot)
        {
            if (_history.Count == 0)
            {
                snapshot = null;
                return false;
            }

            int lastIndex = _history.Count - 1;
            snapshot = _history[lastIndex];
            _history.RemoveAt(lastIndex);
            return true;
        }

        public PuzzleSnapshot Peek()
        {
            return _history.Count > 0 ? _history[_history.Count - 1] : null;
        }

        public void Clear()
        {
            _history.Clear();
        }
    }
}
