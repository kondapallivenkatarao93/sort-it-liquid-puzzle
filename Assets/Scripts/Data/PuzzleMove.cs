using System;

namespace SortIt.Data
{
    /// <summary>
    /// Immutable move descriptor between a source tube index and destination tube index.
    /// </summary>
    [Serializable]
    public readonly struct PuzzleMove : IEquatable<PuzzleMove>
    {
        public readonly int SourceIndex;
        public readonly int DestinationIndex;
        public readonly int Amount;
        public readonly LiquidColor Color;

        public PuzzleMove(int sourceIndex, int destinationIndex, int amount = 0, LiquidColor color = LiquidColor.None)
        {
            SourceIndex = sourceIndex;
            DestinationIndex = destinationIndex;
            Amount = amount;
            Color = color;
        }

        public bool Equals(PuzzleMove other)
        {
            return SourceIndex == other.SourceIndex
                && DestinationIndex == other.DestinationIndex
                && Amount == other.Amount
                && Color == other.Color;
        }

        public override bool Equals(object obj) => obj is PuzzleMove other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = SourceIndex;
                hash = (hash * 397) ^ DestinationIndex;
                hash = (hash * 397) ^ Amount;
                hash = (hash * 397) ^ (int)Color;
                return hash;
            }
        }

        public static bool operator ==(PuzzleMove left, PuzzleMove right) => left.Equals(right);
        public static bool operator !=(PuzzleMove left, PuzzleMove right) => !left.Equals(right);

        public override string ToString() => $"Move({SourceIndex} -> {DestinationIndex}, {Amount}x {Color})";
    }
}
