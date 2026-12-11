using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortIt.Data
{
    /// <summary>
    /// Palette configuration mapping each LiquidColor to visual shader/UI colors.
    /// </summary>
    [CreateAssetMenu(fileName = "LiquidPaletteConfig", menuName = "Sort It/Config/Liquid Palette")]
    public sealed class LiquidPaletteConfig : ScriptableObject
    {
        [Serializable]
        public struct ColorEntry
        {
            public LiquidColor colorId;
            public string displayName;
            public Color baseColor;
            public Color topGradientColor;
            public Color bottomGradientColor;
            public Color rimHighlightColor;
        }

        [SerializeField]
        private ColorEntry[] entries = new ColorEntry[]
        {
            MakeEntry(LiquidColor.CoralRed,     "Coral Red",     "#FF3366", "#FF6E91", "#C40E3F", "#FFC7D6"),
            MakeEntry(LiquidColor.Orange,       "Orange",        "#FF8C1A", "#FFC44D", "#CC4E00", "#FFE3A3"),
            MakeEntry(LiquidColor.GoldenYellow, "Golden Yellow", "#FFD426", "#FFF275", "#D98800", "#FFFBD1"),
            MakeEntry(LiquidColor.EmeraldGreen, "Emerald Green", "#1FD97A", "#69F7AA", "#098A49", "#C4FFE0"),
            MakeEntry(LiquidColor.Cyan,         "Cyan",          "#16D4EE", "#7BF4FF", "#0086B3", "#CCF9FF"),
            MakeEntry(LiquidColor.RoyalBlue,    "Royal Blue",    "#2D74FF", "#75AEFF", "#0F3BC2", "#C4DCFF"),
            MakeEntry(LiquidColor.Violet,       "Violet",        "#9B4DFF", "#C88FFF", "#5918C4", "#E7D4FF"),
            MakeEntry(LiquidColor.Pink,         "Pink",          "#FF57C4", "#FF99DC", "#B81884", "#FFD4F2")
        };

        public IReadOnlyList<ColorEntry> Entries => entries;

        public void ApplyDefaultEntries()
        {
            entries = new ColorEntry[]
            {
                GetDefaultEntry(LiquidColor.CoralRed),
                GetDefaultEntry(LiquidColor.Orange),
                GetDefaultEntry(LiquidColor.GoldenYellow),
                GetDefaultEntry(LiquidColor.EmeraldGreen),
                GetDefaultEntry(LiquidColor.Cyan),
                GetDefaultEntry(LiquidColor.RoyalBlue),
                GetDefaultEntry(LiquidColor.Violet),
                GetDefaultEntry(LiquidColor.Pink)
            };
        }

        public ColorEntry GetEntry(LiquidColor color)
        {
            if (entries != null)
            {
                for (int i = 0; i < entries.Length; i++)
                {
                    if (entries[i].colorId == color)
                        return entries[i];
                }
            }
            return GetDefaultEntry(color);
        }

        public Color GetBaseColor(LiquidColor color)
        {
            return GetEntry(color).baseColor;
        }

        public static ColorEntry GetDefaultEntry(LiquidColor color)
        {
            switch (color)
            {
                case LiquidColor.CoralRed:     return MakeEntry(color, "Coral Red",     "#FF3366", "#FF6E91", "#C40E3F", "#FFC7D6");
                case LiquidColor.Orange:       return MakeEntry(color, "Orange",        "#FF8C1A", "#FFC44D", "#CC4E00", "#FFE3A3");
                case LiquidColor.GoldenYellow: return MakeEntry(color, "Golden Yellow", "#FFD426", "#FFF275", "#D98800", "#FFFBD1");
                case LiquidColor.EmeraldGreen: return MakeEntry(color, "Emerald Green", "#1FD97A", "#69F7AA", "#098A49", "#C4FFE0");
                case LiquidColor.Cyan:         return MakeEntry(color, "Cyan",          "#16D4EE", "#7BF4FF", "#0086B3", "#CCF9FF");
                case LiquidColor.RoyalBlue:    return MakeEntry(color, "Royal Blue",    "#2D74FF", "#75AEFF", "#0F3BC2", "#C4DCFF");
                case LiquidColor.Violet:       return MakeEntry(color, "Violet",        "#9B4DFF", "#C88FFF", "#5918C4", "#E7D4FF");
                case LiquidColor.Pink:         return MakeEntry(color, "Pink",          "#FF57C4", "#FF99DC", "#B81884", "#FFD4F2");
                default:
                    return new ColorEntry
                    {
                        colorId = LiquidColor.None,
                        displayName = "Empty",
                        baseColor = Color.clear,
                        topGradientColor = Color.clear,
                        bottomGradientColor = Color.clear,
                        rimHighlightColor = Color.white
                    };
            }
        }

        private static ColorEntry MakeEntry(LiquidColor id, string name, string baseHex, string topHex, string bottomHex, string rimHex)
        {
            ColorUtility.TryParseHtmlString(baseHex, out Color baseC);
            ColorUtility.TryParseHtmlString(topHex, out Color topC);
            ColorUtility.TryParseHtmlString(bottomHex, out Color bottomC);
            ColorUtility.TryParseHtmlString(rimHex, out Color rimC);
            return new ColorEntry
            {
                colorId = id,
                displayName = name,
                baseColor = baseC,
                topGradientColor = topC,
                bottomGradientColor = bottomC,
                rimHighlightColor = rimC
            };
        }
    }
}
