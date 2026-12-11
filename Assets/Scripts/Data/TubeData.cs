using System;
using System.Collections.Generic;
using System.Text;

namespace SortIt.Data
{
    /// <summary>
    /// Represents a single liquid tube with fixed capacity and bottom-to-top ordered color units.
    /// Index 0 is the bottom-most unit; FillCount - 1 is the top-most unit.
    /// </summary>
    [Serializable]
    public sealed class TubeData : IEquatable<TubeData>, IComparable<TubeData>
    {
        private readonly int _tubeId;
        private readonly int _capacity;
        private readonly LiquidColor[] _units;
        private int _fillCount;

        public int TubeId => _tubeId;
        public int Capacity => _capacity;
        public int FillCount => _fillCount;
        public int AvailableCapacity => _capacity - _fillCount;
        public bool IsEmpty => _fillCount == 0;
        public bool IsFull => _fillCount >= _capacity;

        /// <summary>
        /// Bottom-to-top view of occupied units (index 0 = bottom).
        /// </summary>
        public IReadOnlyList<LiquidColor> Units
        {
            get
            {
                var copy = new LiquidColor[_fillCount];
                Array.Copy(_units, copy, _fillCount);
                return copy;
            }
        }

        public TubeData(int tubeId, int capacity = 4)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity), "Tube capacity must be positive.");

            _tubeId = tubeId;
            _capacity = capacity;
            _units = new LiquidColor[capacity];
            _fillCount = 0;
        }

        public TubeData(int tubeId, int capacity, IReadOnlyList<LiquidColor> bottomToTopUnits)
            : this(tubeId, capacity)
        {
            if (bottomToTopUnits == null)
                return;

            if (bottomToTopUnits.Count > capacity)
                throw new ArgumentException($"Unit count ({bottomToTopUnits.Count}) exceeds tube capacity ({capacity}).", nameof(bottomToTopUnits));

            for (int i = 0; i < bottomToTopUnits.Count; i++)
            {
                if (bottomToTopUnits[i] == LiquidColor.None)
                    throw new ArgumentException($"Tube unit at index {i} cannot be LiquidColor.None.", nameof(bottomToTopUnits));
                _units[i] = bottomToTopUnits[i];
            }
            _fillCount = bottomToTopUnits.Count;
        }

        private TubeData(TubeData source)
        {
            _tubeId = source._tubeId;
            _capacity = source._capacity;
            _units = new LiquidColor[_capacity];
            _fillCount = source._fillCount;
            if (_fillCount > 0)
                Array.Copy(source._units, _units, _fillCount);
        }

        public LiquidColor GetUnitAt(int index)
        {
            if ((uint)index >= (uint)_fillCount)
                throw new ArgumentOutOfRangeException(nameof(index));
            return _units[index];
        }

        public LiquidColor GetTopColor()
        {
            return _fillCount > 0 ? _units[_fillCount - 1] : LiquidColor.None;
        }

        public int GetTopContiguousCount()
        {
            if (_fillCount == 0)
                return 0;

            LiquidColor top = _units[_fillCount - 1];
            int count = 1;
            for (int i = _fillCount - 2; i >= 0; i--)
            {
                if (_units[i] == top)
                    count++;
                else
                    break;
            }
            return count;
        }

        public bool IsAllSameColor()
        {
            if (_fillCount == 0)
                return false;

            LiquidColor first = _units[0];
            for (int i = 1; i < _fillCount; i++)
            {
                if (_units[i] != first)
                    return false;
            }
            return true;
        }

        public bool IsSolvedTube()
        {
            return IsEmpty || (IsFull && IsAllSameColor());
        }

        public void PushUnits(LiquidColor color, int count)
        {
            if (color == LiquidColor.None)
                throw new ArgumentException("Cannot push LiquidColor.None.", nameof(color));
            if (count <= 0)
                throw new ArgumentOutOfRangeException(nameof(count), "Push count must be positive.");
            if (_fillCount + count > _capacity)
                throw new InvalidOperationException($"Tube {_tubeId} overflow: {_fillCount} + {count} > {_capacity}.");

            for (int i = 0; i < count; i++)
            {
                _units[_fillCount++] = color;
            }
        }

        public LiquidColor PopUnits(int count)
        {
            if (count <= 0)
                throw new ArgumentOutOfRangeException(nameof(count), "Pop count must be positive.");
            if (count > _fillCount)
                throw new InvalidOperationException($"Tube {_tubeId} underflow: cannot pop {count} from {_fillCount}.");

            LiquidColor top = _units[_fillCount - 1];
            for (int i = 0; i < count; i++)
            {
                _units[--_fillCount] = LiquidColor.None;
            }
            return top;
        }

        public void CopyUnitsTo(LiquidColor[] destinationBuffer)
        {
            Array.Clear(destinationBuffer, 0, destinationBuffer.Length);
            if (_fillCount > 0)
                Array.Copy(_units, destinationBuffer, _fillCount);
        }

        public TubeData Clone()
        {
            return new TubeData(this);
        }

        public bool CanPackIn64Bits()
        {
            if (_capacity > 14 || _fillCount > 14)
                return false;
            for (int i = 0; i < _fillCount; i++)
            {
                if ((byte)_units[i] > 15)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Packs tube contents (capacity + units bottom-to-top) into a 64-bit key
        /// when capacity &lt;= 14 and color values &lt;= 15.
        /// Used for fast canonical sorting and hashing.
        /// </summary>
        public ulong PackCanonicalCode()
        {
            ulong code = ((ulong)_capacity & 0xF) << 60 | ((ulong)_fillCount & 0xF) << 56;
            int count = Math.Min(_fillCount, 14);
            for (int i = 0; i < count; i++)
            {
                code |= ((ulong)_units[i] & 0xF) << (i * 4);
            }
            return code;
        }

        /// <summary>
        /// Computes a full-precision 64-bit FNV-1a hash of capacity, fill count, and all color units
        /// (never truncates even when Capacity &gt; 14).
        /// </summary>
        public ulong ComputeFullHash64()
        {
            const ulong fnvOffset = 14695981039346656037UL;
            const ulong fnvPrime = 1099511628211UL;

            ulong hash = fnvOffset;
            hash = (hash ^ (ulong)_capacity) * fnvPrime;
            hash = (hash ^ (ulong)_fillCount) * fnvPrime;
            for (int i = 0; i < _fillCount; i++)
            {
                hash = (hash ^ (ulong)(byte)_units[i]) * fnvPrime;
            }
            return hash;
        }

        /// <summary>
        /// Appends a lossless, collision-free string signature of this tube's capacity and bottom-to-top units.
        /// </summary>
        public void AppendExactSignature(StringBuilder sb)
        {
            sb.Append(_capacity).Append(':');
            for (int i = 0; i < _fillCount; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append((int)_units[i]);
            }
        }

        public int CompareTo(TubeData other)
        {
            if (other == null) return 1;
            int capCmp = _capacity.CompareTo(other._capacity);
            if (capCmp != 0) return capCmp;
            int fillCmp = _fillCount.CompareTo(other._fillCount);
            if (fillCmp != 0) return fillCmp;
            for (int i = 0; i < _fillCount; i++)
            {
                int unitCmp = ((byte)_units[i]).CompareTo((byte)other._units[i]);
                if (unitCmp != 0) return unitCmp;
            }
            return 0;
        }

        public bool Equals(TubeData other)
        {
            if (other == null || _capacity != other._capacity || _fillCount != other._fillCount)
                return false;

            for (int i = 0; i < _fillCount; i++)
            {
                if (_units[i] != other._units[i])
                    return false;
            }
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as TubeData);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + _capacity;
                hash = hash * 31 + _fillCount;
                for (int i = 0; i < _fillCount; i++)
                    hash = hash * 31 + (int)_units[i];
                return hash;
            }
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append($"Tube[{_tubeId}]({_fillCount}/{_capacity}): [");
            for (int i = 0; i < _fillCount; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(_units[i]);
            }
            sb.Append(']');
            return sb.ToString();
        }
    }
}
