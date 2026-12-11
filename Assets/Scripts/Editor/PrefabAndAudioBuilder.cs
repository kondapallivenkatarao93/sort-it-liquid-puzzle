using System.IO;
using SortIt.Animation;
using SortIt.Core;
using UnityEditor;
using UnityEngine;

namespace SortIt.Editor
{
    /// <summary>
    /// Deterministically constructs prefabs for Tube, PourStream, VFX particles, and Audio/VFX managers.
    /// </summary>
    public static class PrefabAndAudioBuilder
    {
        public const string TubePrefabPath = "Assets/Prefabs/Tube/TubePrefab.prefab";
        public const string PourStreamPrefabPath = "Assets/Prefabs/Liquid/PourStreamPrefab.prefab";
        public const string SplashVfxPath = "Assets/Prefabs/VFX/SplashVFX.prefab";
        public const string DropletVfxPath = "Assets/Prefabs/VFX/DropletVFX.prefab";
        public const string BubbleBurstVfxPath = "Assets/Prefabs/VFX/BubbleBurstVFX.prefab";
        public const string VictoryConfettiVfxPath = "Assets/Prefabs/VFX/VictoryConfettiVFX.prefab";

        [MenuItem("Sort It/Prefabs/Build Tube, Stream & VFX Prefabs")]
        public static void BuildAllPrefabsAndAudio()
        {
            Directory.CreateDirectory("Assets/Prefabs/Tube");
            Directory.CreateDirectory("Assets/Prefabs/Liquid");
            Directory.CreateDirectory("Assets/Prefabs/VFX");
            Directory.CreateDirectory("Assets/Prefabs/UI");

            ArtAssetGenerator.GenerateAll();
            AudioAssetGenerator.GenerateAll();

            BuildTubePrefab();
            BuildPourStreamPrefab();
            BuildVfxPrefabs();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[PrefabAndAudioBuilder] Built TubePrefab, PourStreamPrefab, VFX prefabs, and audio assets.");
        }

        public static GameObject BuildTubePrefab()
        {
            var root = new GameObject("TubePrefab");
            var collider = root.AddComponent<BoxCollider2D>();
            collider.offset = new Vector2(0f, -0.05f);
            collider.size = new Vector2(1.68f, 3.65f);

            var tubeView = root.AddComponent<TubeView>();
            var tubeController = root.AddComponent<TubeController>();

            var visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(root.transform, false);

            var shadowGo = CreateSpriteChild("Shadow", visualRoot.transform, new Vector3(0f, -1.86f, 0f),
                "Assets/Art/Tubes/TubeShadow.png", "Assets/Materials/Glass/TubeShadowMat.mat", "TubeGlass", 0);
            var glowGo = CreateSpriteChild("SelectionGlow", visualRoot.transform, Vector3.zero,
                "Assets/Art/Tubes/TubeSelectionGlow.png", "Assets/Materials/Glass/TubeSelectionGlowMat.mat", "TubeGlass", 1);
            var glowSr = glowGo.GetComponent<SpriteRenderer>();
            if (glowSr != null) glowSr.color = new Color(1f, 1f, 1f, 0f);

            var liquidGo = new GameObject("LiquidVisual");
            liquidGo.transform.SetParent(visualRoot.transform, false);
            liquidGo.AddComponent<MeshFilter>();
            var liquidMr = liquidGo.AddComponent<MeshRenderer>();
            Material liquidMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Liquid/LiquidMaterial.mat");
            if (liquidMat != null)
                liquidMr.sharedMaterial = liquidMat;
            liquidMr.sortingLayerName = "TubeGlass";
            liquidMr.sortingOrder = 2;

            var liqMatCtrl = liquidGo.AddComponent<LiquidMaterialController>();
            SetPrivateField(liqMatCtrl, "targetRenderer", liquidMr);
            var liqCtrl = liquidGo.AddComponent<LiquidController>();
            SetPrivateField(liqCtrl, "meshFilter", liquidGo.GetComponent<MeshFilter>());
            SetPrivateField(liqCtrl, "meshRenderer", liquidMr);
            SetPrivateField(liqCtrl, "materialController", liqMatCtrl);

            var bodyGo = CreateSpriteChild("GlassBody", visualRoot.transform, Vector3.zero,
                "Assets/Art/Tubes/TubeGlassBody.png", "Assets/Materials/Glass/GlassTubeBodyMat.mat", "TubeGlass", 3);
            var hiGo = CreateSpriteChild("GlassHighlights", visualRoot.transform, Vector3.zero,
                "Assets/Art/Tubes/TubeGlassHighlights.png", "Assets/Materials/Glass/GlassHighlightsMat.mat", "TubeGlass", 4);
            var rimGo = CreateSpriteChild("TopRim", visualRoot.transform, new Vector3(0f, 1.56f, 0f),
                "Assets/Art/Tubes/TubeTopRim.png", "Assets/Materials/Glass/GlassTubeBodyMat.mat", "TubeGlass", 5);

            var leftSpout = new GameObject("LeftPourSpout").transform;
            leftSpout.SetParent(visualRoot.transform, false);
            leftSpout.localPosition = new Vector3(-0.68f, 1.54f, 0f);

            var rightSpout = new GameObject("RightPourSpout").transform;
            rightSpout.SetParent(visualRoot.transform, false);
            rightSpout.localPosition = new Vector3(0.68f, 1.54f, 0f);

            var mouthCenter = new GameObject("MouthCenter").transform;
            mouthCenter.SetParent(visualRoot.transform, false);
            mouthCenter.localPosition = new Vector3(0f, 1.48f, 0f);

            SetPrivateField(tubeView, "visualRoot", visualRoot.transform);
            SetPrivateField(tubeView, "shadowRenderer", shadowGo.GetComponent<SpriteRenderer>());
            SetPrivateField(tubeView, "selectionGlowRenderer", glowSr);
            SetPrivateField(tubeView, "glassBodyRenderer", bodyGo.GetComponent<SpriteRenderer>());
            SetPrivateField(tubeView, "liquidRenderer", liquidMr);
            SetPrivateField(tubeView, "glassHighlightsRenderer", hiGo.GetComponent<SpriteRenderer>());
            SetPrivateField(tubeView, "topRimRenderer", rimGo.GetComponent<SpriteRenderer>());
            SetPrivateField(tubeView, "leftPourSpout", leftSpout);
            SetPrivateField(tubeView, "rightPourSpout", rightSpout);
            SetPrivateField(tubeView, "mouthCenter", mouthCenter);

            SetPrivateField(tubeController, "view", tubeView);
            SetPrivateField(tubeController, "liquidController", liqCtrl);
            SetPrivateField(tubeController, "hitCollider", collider);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, TubePrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        public static GameObject BuildPourStreamPrefab()
        {
            var root = new GameObject("PourStreamPrefab");
            root.AddComponent<MeshFilter>();
            var mr = root.AddComponent<MeshRenderer>();
            Material streamMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Liquid/PourStreamMaterial.mat")
                              ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Liquid/LiquidMaterial.mat");
            if (streamMat != null)
                mr.sharedMaterial = streamMat;
            mr.sortingLayerName = "PourStream";
            mr.sortingOrder = 4;

            var matCtrl = root.AddComponent<LiquidMaterialController>();
            SetPrivateField(matCtrl, "targetRenderer", mr);
            var streamView = root.AddComponent<LiquidStreamView>();
            SetPrivateField(streamView, "meshFilter", root.GetComponent<MeshFilter>());
            SetPrivateField(streamView, "meshRenderer", mr);
            SetPrivateField(streamView, "materialController", matCtrl);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PourStreamPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        public static void BuildVfxPrefabs()
        {
            Material particleMat = CreateParticleMaterial("Assets/Materials/Glass/VfxSplashParticleMat.mat", "Assets/Art/VFX/SplashRingSprite.png");
            Material dropletMat = CreateParticleMaterial("Assets/Materials/Glass/VfxDropletParticleMat.mat", "Assets/Art/VFX/DropletSprite.png");
            Material bubbleMat = CreateParticleMaterial("Assets/Materials/Glass/VfxBubbleParticleMat.mat", "Assets/Art/VFX/BubbleSprite.png");
            Material confettiMat = CreateParticleMaterial("Assets/Materials/Glass/VfxConfettiParticleMat.mat", "Assets/Art/VFX/ConfettiSprite.png");

            BuildSingleBurstVfx("SplashVFX", SplashVfxPath, particleMat, 1, 0.35f, 0.32f, 0.65f, 0f, 0.1f, false);
            BuildSingleBurstVfx("DropletVFX", DropletVfxPath, dropletMat, 6, 0.42f, 0.10f, 0.22f, 2.4f, 0.4f, true);
            BuildSingleBurstVfx("BubbleBurstVFX", BubbleBurstVfxPath, bubbleMat, 14, 0.72f, 0.14f, 0.28f, -0.55f, 0.15f, false);
            BuildConfettiVfx(confettiMat);
        }

        private static void BuildSingleBurstVfx(
            string name,
            string prefabPath,
            Material mat,
            int burstCount,
            float lifetime,
            float startSizeMin,
            float startSizeMax,
            float gravityMod,
            float shapeRadius,
            bool radialVelocity)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.sortingLayerName = "VFX";
            renderer.sortingOrder = 10;

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = lifetime;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
            main.startSize = new ParticleSystem.MinMaxCurve(startSizeMin, startSizeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, radialVelocity ? 2.4f : 1.6f);
            main.gravityModifier = gravityMod;
            main.maxParticles = Mathf.Max(16, burstCount * 2);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = shapeRadius;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, radialVelocity ? 1f : 0.4f),
                new Keyframe(1f, radialVelocity ? 0.15f : 1.5f)));

            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
        }

        private static void BuildConfettiVfx(Material mat)
        {
            var go = new GameObject("VictoryConfettiVFX");
            var ps = go.AddComponent<ParticleSystem>();
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.sortingLayerName = "VFX";
            renderer.sortingOrder = 30;

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 2.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.75f;
            main.maxParticles = 140;

            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.33f, 0.44f), 0f),
                    new GradientColorKey(new Color(1f, 0.85f, 0.24f), 0.25f),
                    new GradientColorKey(new Color(0.26f, 0.85f, 0.61f), 0.50f),
                    new GradientColorKey(new Color(0.21f, 0.85f, 0.91f), 0.75f),
                    new GradientColorKey(new Color(0.65f, 0.42f, 1f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad)
            {
                mode = ParticleSystemGradientMode.RandomColor
            };

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, 65),
                new ParticleSystem.Burst(0.25f, 45)
            });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(7.5f, 0.8f, 0.2f);

            var rotOverLifetime = ps.rotationOverLifetime;
            rotOverLifetime.enabled = true;
            rotOverLifetime.z = new ParticleSystem.MinMaxCurve(-5f, 5f);

            PrefabUtility.SaveAsPrefabAsset(go, VictoryConfettiVfxPath);
            Object.DestroyImmediate(go);
        }

        private static Material CreateParticleMaterial(string matPath, string texPath)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Particles/Standard Unlit")
                         ?? Shader.Find("Sprites/Default");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateSpriteChild(
            string name,
            Transform parent,
            Vector3 localPos,
            string spritePath,
            string matPath,
            string sortingLayer,
            int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (sprite != null) sr.sprite = sprite;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null) sr.sharedMaterial = mat;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
            return go;
        }

        public static void SetPrivateField(Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = value as Object;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
