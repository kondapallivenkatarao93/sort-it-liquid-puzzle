using System;

namespace SortIt.Data
{
    /// <summary>
    /// Supported liquid colors matching the vibrant chemistry palette.
    /// Zero represents an empty unit slot.
    /// </summary>
    public enum LiquidColor : byte
    {
        None = 0,
        CoralRed = 1,
        Orange = 2,
        GoldenYellow = 3,
        EmeraldGreen = 4,
        Cyan = 5,
        RoyalBlue = 6,
        Violet = 7,
        Pink = 8
    }

    /// <summary>
    /// Difficulty tier used for progression, level metadata, and generator targeting.
    /// </summary>
    public enum DifficultyTier
    {
        Tutorial = 0,
        Easy = 1,
        Medium = 2,
        Hard = 3,
        Expert = 4
    }
}
