using System.Collections.Generic;
using System.IO;
using SortIt.Data;
using SortIt.Generator;
using UnityEditor;
using UnityEngine;

namespace SortIt.Editor
{
    public static class LevelAssetGenerator
    {
        public const string PaletteConfigPath = "Assets/Data/Config/LiquidPaletteConfig.asset";
        public const string LevelConfigPath = "Assets/Data/Config/LevelConfig.asset";
        public const string LevelDatabasePath = "Assets/Data/Levels/LevelDatabase.asset";
        public const string LevelsFolder = "Assets/Data/Levels";
        public const string JsonLevelsFolder = "Assets/Data/Levels/Json";

        [MenuItem("Sort It/Generate Configs And 60 Verified Levels")]
        public static void GenerateAll()
        {
            EnsureFolders();
            LiquidPaletteConfig palette = GetOrCreatePaletteConfig();
            LevelConfig config = GetOrCreateLevelConfig();
            LevelDatabase database = GetOrCreateLevelDatabase();

            var generator = new LevelGenerator();
            var seenKeys = new HashSet<string>();
            var levelAssets = new List<LevelData>(60);
            var jsonAssets = new List<TextAsset>(60);

            for (int levelNum = 1; levelNum <= 60; levelNum++)
            {
                LevelGenerationRequest req = LevelGenerator.BuildRequestForLevel(levelNum, config, baseSeed: 20260);
                // Ensure tutorial progression starts gently with 2 colors on levels 1-3, 3 colors on 4-5
                if (levelNum <= 3) req.ColorCount = 2;
                else if (levelNum <= 5) req.ColorCount = 3;

                LevelGenerationResult res = generator.Generate(req, seenKeys);
                if (!res.Success)
                {
                    // Fallback with slightly wider solution length bounds so generation never stalls
                    req.MinSolutionLength = Mathf.Max(2, req.MinSolutionLength - 2);
                    req.MaxSolutionLength += 6;
                    req.MaxAttempts = 120;
                    res = generator.Generate(req, seenKeys);
                }

                if (!res.Success)
                {
                    Debug.LogError($"[LevelAssetGenerator] Failed to generate Level {levelNum}: {res.FailureReason}");
                    continue;
                }

                string assetPath = $"{LevelsFolder}/Level_{levelNum:000}.asset";
                LevelData asset = AssetDatabase.LoadAssetAtPath<LevelData>(assetPath);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<LevelData>();
                    AssetDatabase.CreateAsset(asset, assetPath);
                }

                asset.ApplyDto(res.LevelDto);
                EditorUtility.SetDirty(asset);
                levelAssets.Add(asset);

                string jsonPath = $"{JsonLevelsFolder}/Level_{levelNum:000}.json";
                File.WriteAllText(jsonPath, asset.ToJson(true));
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            for (int levelNum = 1; levelNum <= 60; levelNum++)
            {
                string jsonPath = $"{JsonLevelsFolder}/Level_{levelNum:000}.json";
                TextAsset ta = AssetDatabase.LoadAssetAtPath<TextAsset>(jsonPath);
                if (ta != null)
                    jsonAssets.Add(ta);
            }

            database.SetLevels(levelAssets);
            SerializedObject dbSo = new SerializedObject(database);
            SerializedProperty jsonProp = dbSo.FindProperty("jsonLevels");
            jsonProp.ClearArray();
            for (int i = 0; i < jsonAssets.Count; i++)
            {
                jsonProp.InsertArrayElementAtIndex(i);
                jsonProp.GetArrayElementAtIndex(i).objectReferenceValue = jsonAssets[i];
            }
            dbSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(database);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[LevelAssetGenerator] Generated {levelAssets.Count} verified LevelData assets and JSON files. Palette={palette.name}, Config={config.name}.");
        }

        public static LiquidPaletteConfig GetOrCreatePaletteConfig()
        {
            LiquidPaletteConfig asset = AssetDatabase.LoadAssetAtPath<LiquidPaletteConfig>(PaletteConfigPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<LiquidPaletteConfig>();
                AssetDatabase.CreateAsset(asset, PaletteConfigPath);
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        public static LevelConfig GetOrCreateLevelConfig()
        {
            LevelConfig asset = AssetDatabase.LoadAssetAtPath<LevelConfig>(LevelConfigPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<LevelConfig>();
                AssetDatabase.CreateAsset(asset, LevelConfigPath);
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        public static LevelDatabase GetOrCreateLevelDatabase()
        {
            LevelDatabase asset = AssetDatabase.LoadAssetAtPath<LevelDatabase>(LevelDatabasePath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<LevelDatabase>();
                AssetDatabase.CreateAsset(asset, LevelDatabasePath);
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                "Assets/Data",
                "Assets/Data/Config",
                "Assets/Data/Levels",
                JsonLevelsFolder
            };
            foreach (string f in folders)
            {
                if (!Directory.Exists(f))
                    Directory.CreateDirectory(f);
            }
        }
    }
}
