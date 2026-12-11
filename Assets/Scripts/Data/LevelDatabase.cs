using System.Collections.Generic;
using UnityEngine;

namespace SortIt.Data
{
    /// <summary>
    /// Ordered collection of authored LevelData ScriptableObjects and optional JSON overrides.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelDatabase", menuName = "Sort It/Level Database")]
    public sealed class LevelDatabase : ScriptableObject
    {
        [SerializeField] private List<LevelData> levels = new List<LevelData>();
        [SerializeField] private List<TextAsset> jsonLevels = new List<TextAsset>();

        public IReadOnlyList<LevelData> Levels => levels;
        public IReadOnlyList<TextAsset> JsonLevels => jsonLevels;
        public int Count => levels != null ? levels.Count : 0;

        public LevelData GetLevel(int levelNumber)
        {
            if (levels == null) return null;
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i] != null && levels[i].LevelNumber == levelNumber)
                    return levels[i];
            }
            return null;
        }

        public void SetLevels(List<LevelData> newLevels)
        {
            levels = newLevels ?? new List<LevelData>();
        }
    }
}
