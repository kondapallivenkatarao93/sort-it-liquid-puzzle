using System;
using System.Collections.Generic;
using System.Text;

namespace SortIt.Data
{
    /// <summary>
    /// Represents a complete puzzle board state with deterministic cloning and canonical hashing.
    /// </summary>
    public sealed class PuzzleState : IEquatable<PuzzleState>
    {
        private readonly List<TubeData> _tubes;
        public int MoveCount { get; set; }
        public int TubeCount => _tubes.Count;
        public IReadOnlyList<TubeData> Tubes => _tubes;

        public PuzzleState(IEnumerable<TubeData> tubes, int moveCount = 0)
        {
            if (tubes == null)
                throw new ArgumentNullException(nameof(tubes));

            _tubes = new List<TubeData>();
            foreach (TubeData tube in tubes)
            {
                if (tube == null)
                    throw new ArgumentException("PuzzleState cannot contain a null tube.", nameof(tubes));
                _tubes.Add(tube.Clone());
            }
            MoveCount = moveCount;
        }

        private PuzzleState(List<TubeData> clonedTubes, int moveCount)
        {
            _tubes = clonedTubes;
            MoveCount = moveCount;
        }

        public TubeData GetTube(int index)
        {
            return _tubes[index];
        }

        public bool TryGetTube(int index, out TubeData tube)
        {
            if ((uint)index < (uint)_tubes.Count)
            {
                tube = _tubes[index];
                return true;
            }
            tube = null;
            return false;
        }

        /// <summary>
        /// Adds one empty tube (e.g., Add-a-Tube power-up) and returns its new index.
        /// </summary>
        public int AddEmptyTube(int capacity = 4)
        {
            int maxId = -1;
            for (int i = 0; i < _tubes.Count; i++)
            {
                if (_tubes[i].TubeId > maxId)
                    maxId = _tubes[i].TubeId;
            }
            int newId = maxId + 1;
            _tubes.Add(new TubeData(newId, capacity));
            return _tubes.Count - 1;
        }

        public PuzzleState Clone()
        {
            var cloned = new List<TubeData>(_tubes.Count);
            for (int i = 0; i < _tubes.Count; i++)
            {
                cloned.Add(_tubes[i].Clone());
            }
            return new PuzzleState(cloned, MoveCount);
        }

        /// <summary>
        /// Order-sensitive 64-bit FNV-1a hash of the exact tube array (lossless for any capacity).
        /// </summary>
        public ulong ComputeExactHash()
        {
            const ulong fnvOffset = 14695981039346656037UL;
            const ulong fnvPrime = 1099511628211UL;

            ulong hash = fnvOffset;
            hash = (hash ^ (ulong)_tubes.Count) * fnvPrime;
            for (int i = 0; i < _tubes.Count; i++)
            {
                TubeData t = _tubes[i];
                ulong code = t.CanPackIn64Bits() ? t.PackCanonicalCode() : t.ComputeFullHash64();
                hash = (hash ^ code) * fnvPrime;
            }
            return hash;
        }

        /// <summary>
        /// Permutation-invariant 64-bit hash over sorted canonical tube signatures.
        /// Equivalent tube arrangements always yield the exact same hash.
        /// </summary>
        public ulong ComputeCanonicalHash()
        {
            int n = _tubes.Count;
            ulong[] codes = new ulong[n];
            for (int i = 0; i < n; i++)
            {
                TubeData t = _tubes[i];
                codes[i] = t.CanPackIn64Bits() ? t.PackCanonicalCode() : t.ComputeFullHash64();
            }
            Array.Sort(codes);

            const ulong fnvOffset = 14695981039346656037UL;
            const ulong fnvPrime = 1099511628211UL;

            ulong hash = fnvOffset;
            hash = (hash ^ (ulong)n) * fnvPrime;
            for (int i = 0; i < n; i++)
            {
                hash = (hash ^ codes[i]) * fnvPrime;
            }
            return hash;
        }

        /// <summary>
        /// Exact collision-free canonical key string for duplicate state detection.
        /// Sorts tubes canonically so equivalent tube permutations produce identical keys.
        /// </summary>
        public string ComputeCanonicalKey()
        {
            int n = _tubes.Count;
            bool allPackable = true;
            for (int i = 0; i < n; i++)
            {
                if (!_tubes[i].CanPackIn64Bits())
                {
                    allPackable = false;
                    break;
                }
            }

            if (allPackable)
            {
                ulong[] codes = new ulong[n];
                for (int i = 0; i < n; i++)
                    codes[i] = _tubes[i].PackCanonicalCode();
                Array.Sort(codes);

                var sbFast = new StringBuilder(n * 17);
                for (int i = 0; i < n; i++)
                {
                    if (i > 0) sbFast.Append('|');
                    sbFast.Append(codes[i].ToString("X"));
                }
                return sbFast.ToString();
            }

            // Lossless canonical fallback for large capacities (> 14) or extended color enums
            var sorted = new TubeData[n];
            for (int i = 0; i < n; i++) sorted[i] = _tubes[i];
            Array.Sort(sorted);

            var sb = new StringBuilder(n * 32);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append('|');
                sorted[i].AppendExactSignature(sb);
            }
            return sb.ToString();
        }

        public bool Equals(PuzzleState other)
        {
            if (other == null || _tubes.Count != other._tubes.Count)
                return false;

            for (int i = 0; i < _tubes.Count; i++)
            {
                if (!_tubes[i].Equals(other._tubes[i]))
                    return false;
            }
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as PuzzleState);

        public override int GetHashCode()
        {
            unchecked
            {
                ulong h = ComputeExactHash();
                return (int)(h ^ (h >> 32));
            }
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"PuzzleState (Tubes: {_tubes.Count}, Moves: {MoveCount}):");
            for (int i = 0; i < _tubes.Count; i++)
            {
                sb.Append("  ").AppendLine(_tubes[i].ToString());
            }
            return sb.ToString();
        }
    }
}
