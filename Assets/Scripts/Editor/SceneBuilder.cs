using System.Collections.Generic;
using System.IO;
using SortIt.Animation;
using SortIt.Core;
using SortIt.Data;
using SortIt.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SortIt.Editor
{
    /// <summary>
    /// Deterministically generates MainMenu.unity, Gameplay.unity, LevelSelect.unity,
    /// shared UI prefabs, logo emblem art, and updates Build Settings.
    /// </summary>
    public static class SceneBuilder
    {
        public const string MainMenuPath = "Assets/Scenes/MainMenu.unity";
        public const string GameplayPath = "Assets/Scenes/Gameplay.unity";
        public const string LevelSelectPath = "Assets/Scenes/LevelSelect.unity";
        public const string LevelTilePrefabPath = "Assets/Prefabs/UI/LevelTilePrefab.prefab";
        public const string LogoEmblemPath = "Assets/Art/Sprites/SortItLogoEmblem.png";

        private static TMP_FontAsset _fontAsset;
        private static Sprite _buttonSprite;
        private static Sprite _panelSprite;
        private static Sprite _circleSprite;
        private static Sprite _bgSprite;
        private static Sprite _logoEmblemSprite;

        [MenuItem("Sort It/Scenes/Build All Game Scenes")]
        public static void BuildAllScenes()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Prefabs/UI");

            GenerateLogoEmblemAsset();
            LoadSharedAssets();
            BuildLevelTilePrefab();

            BuildMainMenuScene();
            BuildGameplayScene();
            BuildLevelSelectScene();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainMenuPath, true),
                new EditorBuildSettingsScene(GameplayPath, true),
                new EditorBuildSettingsScene(LevelSelectPath, true)
            };

            // Open MainMenu as default scene in editor
            EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            Debug.Log("[SceneBuilder] Built MainMenu, Gameplay, LevelSelect scenes and updated Build Settings.");
        }

        private static void GenerateLogoEmblemAsset()
        {
            const int w = 512, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];

            // Draw stylized crystal emblem: 3 fanned glowing test tubes inside soft cyan-violet halo
            Color cyan = new Color(0.21f, 0.85f, 0.91f, 1f);
            Color coral = new Color(1.0f, 0.33f, 0.44f, 1f);
            Color gold = new Color(1.0f, 0.85f, 0.24f, 1f);
            Color violet = new Color(0.65f, 0.42f, 1.0f, 1f);

            for (int py = 0; py < h; py++)
            {
                float y = (py + 0.5f) / h * 2f - 1f; // -1..1
                for (int pxIdx = 0; pxIdx < w; pxIdx++)
                {
                    float x = (pxIdx + 0.5f) / w * 2f - 1f; // -1..1
                    float aspectX = x * 2f;

                    float radial = Mathf.Sqrt(aspectX * aspectX * 0.45f + y * y);
                    float halo = Mathf.Exp(-radial * radial * 2.4f) * 0.55f;
                    Color col = new Color(0.25f, 0.72f, 1.0f, halo);

                    // Draw 3 tilted mini tubes at angles (-18, 0, +18 deg)
                    col = BlendMiniEmblemTube(col, aspectX + 0.55f, y + 0.05f, 16f, coral, gold);
                    col = BlendMiniEmblemTube(col, aspectX - 0.55f, y + 0.05f, -16f, violet, cyan);
                    col = BlendMiniEmblemTube(col, aspectX, y - 0.06f, 0f, cyan, new Color(0.26f, 0.85f, 0.61f, 1f));

                    px[py * w + pxIdx] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(LogoEmblemPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(LogoEmblemPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
        }

        private static Color BlendMiniEmblemTube(Color dst, float lx, float ly, float angleDeg, Color bottomC, Color topC)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            float rx = lx * cos - ly * sin;
            float ry = lx * sin + ly * cos;

            const float r = 0.22f;
            const float cY = -0.34f;
            const float topY = 0.58f;

            float sd = ry < cY
                ? Mathf.Sqrt(rx * rx + (ry - cY) * (ry - cY)) - r
                : Mathf.Max(Mathf.Abs(rx) - r, ry - topY);

            float fillMask = 1f - SmoothStep(-0.02f, 0.02f, sd);
            if (fillMask <= 0.001f)
                return dst;

            // Liquid bottom & top half
            float liqSd = ry < cY
                ? Mathf.Sqrt(rx * rx + (ry - cY) * (ry - cY)) - (r - 0.045f)
                : Mathf.Max(Mathf.Abs(rx) - (r - 0.045f), ry - 0.28f);
            float liqMask = (1f - SmoothStep(-0.015f, 0.015f, liqSd)) * (ry <= 0.28f ? 1f : 0f);
            Color liqCol = ry < -0.10f ? bottomC : topC;

            // White crystal glass border + highlight
            float rimMask = 1f - SmoothStep(0.015f, 0.045f, Mathf.Abs(sd));
            Color glassBg = new Color(0.84f, 0.95f, 1.0f, 0.24f * fillMask);
            Color res = AlphaBlend(dst, glassBg);
            res = AlphaBlend(res, new Color(liqCol.r, liqCol.g, liqCol.b, 0.95f * liqMask));
            res = AlphaBlend(res, new Color(0.95f, 0.99f, 1.0f, 0.85f * rimMask));

            // Gloss streak
            float streak = Mathf.Exp(-Mathf.Pow((rx + r * 0.45f) / 0.04f, 2f)) * (ry > -0.35f && ry < 0.48f ? 0.5f : 0f);
            res = AlphaBlend(res, new Color(1f, 1f, 1f, streak * fillMask));
            return res;
        }

        private static void LoadSharedAssets()
        {
            _fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            _buttonSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Sprites/GlossyRoundedButton.png");
            _panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Sprites/GlossyDarkPanel.png");
            _circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Sprites/CircleBadge.png");
            _bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Backgrounds/AlchemyLabBackground.png");
            _logoEmblemSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LogoEmblemPath);
        }

        private static Sprite LoadIcon(string iconFileName)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Icons/{iconFileName}");
        }

        private static void BuildLevelTilePrefab()
        {
            var root = new GameObject("LevelTilePrefab", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonAnimator), typeof(LevelSelectTileView));
            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(194f, 210f);

            var bgImg = root.GetComponent<Image>();
            bgImg.sprite = _buttonSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.32f, 0.45f, 0.85f, 1f);

            var highlightGo = new GameObject("CurrentHighlightRing", typeof(RectTransform), typeof(Image));
            highlightGo.transform.SetParent(root.transform, false);
            var hRt = highlightGo.GetComponent<RectTransform>();
            hRt.anchorMin = Vector2.zero;
            hRt.anchorMax = Vector2.one;
            hRt.offsetMin = new Vector2(-8f, -8f);
            hRt.offsetMax = new Vector2(8f, 8f);
            var highlightImg = highlightGo.GetComponent<Image>();
            highlightImg.sprite = _panelSprite;
            highlightImg.type = Image.Type.Sliced;
            highlightImg.color = new Color(0.38f, 0.96f, 1f, 0.92f);
            highlightImg.raycastTarget = false;
            highlightGo.transform.SetAsFirstSibling();
            highlightGo.SetActive(false);

            var btn = root.GetComponent<Button>();
            btn.targetGraphic = bgImg;

            var numGo = CreateTmpText("LevelNumber", root.transform, "1", 52, TextAlignmentOptions.Center, FontStyles.Bold);
            var numRt = numGo.GetComponent<RectTransform>();
            numRt.anchorMin = new Vector2(0.05f, 0.30f);
            numRt.anchorMax = new Vector2(0.95f, 0.90f);
            numRt.offsetMin = Vector2.zero;
            numRt.offsetMax = Vector2.zero;

            var lockImg = CreateImage("LockIcon", root.transform, LoadIcon("Icon_Lock.png"), new Color(0.85f, 0.88f, 1f, 0.9f));
            var lockRt = lockImg.GetComponent<RectTransform>();
            lockRt.anchorMin = new Vector2(0.5f, 0.55f);
            lockRt.anchorMax = new Vector2(0.5f, 0.55f);
            lockRt.sizeDelta = new Vector2(76f, 76f);
            lockImg.gameObject.SetActive(false);

            var starsRow = new GameObject("StarsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            starsRow.transform.SetParent(root.transform, false);
            var rowRt = starsRow.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0.12f, 0.08f);
            rowRt.anchorMax = new Vector2(0.88f, 0.34f);
            rowRt.offsetMin = Vector2.zero;
            rowRt.offsetMax = Vector2.zero;
            var hlg = starsRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            var starImgs = new List<Image>(3);
            Sprite emptyStar = LoadIcon("Icon_StarEmpty.png");
            for (int i = 0; i < 3; i++)
            {
                var st = CreateImage($"Star_{i}", starsRow.transform, emptyStar, Color.white);
                st.GetComponent<RectTransform>().sizeDelta = new Vector2(36f, 36f);
                starImgs.Add(st);
            }

            var tile = root.GetComponent<LevelSelectTileView>();
            SetPrivateField(tile, "button", btn);
            SetPrivateField(tile, "backgroundImage", bgImg);
            SetPrivateField(tile, "currentHighlightRing", highlightImg);
            SetPrivateField(tile, "levelNumberText", numGo);
            SetPrivateField(tile, "lockIconImage", lockImg);
            SetPrivateListField(tile, "starImages", starImgs);
            SetPrivateField(tile, "starFilledSprite", LoadIcon("Icon_StarFilled.png"));
            SetPrivateField(tile, "starEmptySprite", emptyStar);

            PrefabUtility.SaveAsPrefabAsset(root, LevelTilePrefabPath);
            Object.DestroyImmediate(root);
        }

        private static void BuildMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Camera cam = CreateCamera(new Color(0.06f, 0.09f, 0.24f, 1f), 7.2f);
            CreateEventSystem();
            GameBootstrapper boot = CreateBootstrapperWithAudio();

            Canvas canvas = CreateScreenCanvas("MainMenuCanvas", cam);
            CreateFullCoverBackgroundImage(canvas.transform);

            RectTransform safe = CreateSafeAreaRoot(canvas.transform);

            // Top Resource Bar
            GameObject topBar = CreateUiRect("TopBar", safe, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1f), new Vector2(0, -28), new Vector2(-64, 108));
            TMP_Text coinsText = CreatePillCounter("CoinsPill", topBar.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(120f, 0f), new Vector2(240f, 84f), LoadIcon("Icon_StarFilled.png"), new Color(1f, 0.82f, 0.22f, 1f), "150");
            TMP_Text starsText = CreatePillCounter("StarsPill", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-120f, 0f), new Vector2(240f, 84f), LoadIcon("Icon_StarFilled.png"), new Color(0.28f, 0.86f, 1f, 1f), "0");

            // Hero Logo Area (clean non-overlapping vertical band [0.56..0.87])
            var heroRoot = CreateUiRect("HeroLogoGroup", safe, new Vector2(0.08f, 0.56f), new Vector2(0.92f, 0.87f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var emblem = CreateImage("LogoEmblem", heroRoot.transform, _logoEmblemSprite, Color.white);
            emblem.preserveAspect = true;
            var emblemRt = emblem.GetComponent<RectTransform>();
            emblemRt.anchorMin = new Vector2(0.15f, 0.44f);
            emblemRt.anchorMax = new Vector2(0.85f, 0.98f);
            emblemRt.offsetMin = Vector2.zero;
            emblemRt.offsetMax = Vector2.zero;

            var titleTmp = CreateTmpText("GameTitle", heroRoot.transform, "SORT IT!", 112, TextAlignmentOptions.Center, FontStyles.Bold);
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 48f;
            titleTmp.fontSizeMax = 118f;
            titleTmp.color = Color.white;
            var titleRt = titleTmp.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.02f, 0.16f);
            titleRt.anchorMax = new Vector2(0.98f, 0.44f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;
            AddUiShadow(titleTmp.gameObject);

            var subtitleTmp = CreateTmpText("GameSubtitle", heroRoot.transform, "LIQUID PUZZLE", 34, TextAlignmentOptions.Center, FontStyles.Bold);
            subtitleTmp.enableAutoSizing = true;
            subtitleTmp.fontSizeMin = 18f;
            subtitleTmp.fontSizeMax = 36f;
            subtitleTmp.color = new Color(0.46f, 0.90f, 1f, 1f);
            subtitleTmp.characterSpacing = 10f;
            var subRt = subtitleTmp.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.05f, 0.00f);
            subRt.anchorMax = new Vector2(0.95f, 0.16f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;

            // Main Action Buttons Stack (clean non-overlapping vertical band [0.17..0.53])
            var ctaStack = CreateUiRect("ActionButtons", safe, new Vector2(0.10f, 0.17f), new Vector2(0.90f, 0.53f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var vlg = ctaStack.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 22f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;

            (Button playBtn, TMP_Text playTxt) = CreateGlossyButton("PlayButton", ctaStack.transform, new Vector2(600f, 132f), new Color(0.14f, 0.78f, 0.92f, 1f), LoadIcon("Icon_Play.png"), "PLAY LEVEL 1", 42);
            (Button levelsBtn, _) = CreateGlossyButton("LevelsButton", ctaStack.transform, new Vector2(500f, 102f), new Color(0.38f, 0.44f, 0.96f, 1f), LoadIcon("Icon_Levels.png"), "LEVELS", 34);
            (Button dailyBtn, TMP_Text dailyTxt) = CreateGlossyButton("DailyRewardButton", ctaStack.transform, new Vector2(420f, 88f), new Color(0.96f, 0.64f, 0.16f, 1f), LoadIcon("Icon_Check.png"), "DAILY +100", 28);

            // Bottom Circular Utility Row ([0.02..0.14])
            var utilRow = CreateUiRect("UtilityRow", safe, new Vector2(0.10f, 0.02f), new Vector2(0.90f, 0.14f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var hlg = utilRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 44f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            (Button soundBtn, Image soundIcon) = CreateCircleIconButton("SoundToggleButton", utilRow.transform, 116f, new Color(0.20f, 0.76f, 0.56f, 1f), LoadIcon("Icon_SoundOn.png"));
            (Button musicBtn, Image musicIcon) = CreateCircleIconButton("MusicToggleButton", utilRow.transform, 116f, new Color(0.32f, 0.62f, 0.96f, 1f), LoadIcon("Icon_MusicOn.png"));
            (Button settingsBtn, _) = CreateCircleIconButton("SettingsButton", utilRow.transform, 116f, new Color(0.45f, 0.44f, 0.85f, 1f), LoadIcon("Icon_Settings.png"));

            // Settings Popup Modal
            SettingsPopupController settingsPopup = BuildSettingsPopup(canvas.transform);

            // Wire MainMenuController
            var menuCtrl = canvas.gameObject.AddComponent<MainMenuController>();
            SetPrivateField(menuCtrl, "levelDatabase", boot.Database);
            SetPrivateField(menuCtrl, "levelConfig", boot.Config);
            SetPrivateField(menuCtrl, "paletteConfig", boot.Palette);
            SetPrivateField(menuCtrl, "logoTransform", heroRoot.GetComponent<RectTransform>());
            SetPrivateField(menuCtrl, "coinsText", coinsText);
            SetPrivateField(menuCtrl, "starsText", starsText);
            SetPrivateField(menuCtrl, "playLevelBadgeText", playTxt);
            SetPrivateField(menuCtrl, "playButton", playBtn);
            SetPrivateField(menuCtrl, "levelsButton", levelsBtn);
            SetPrivateField(menuCtrl, "settingsButton", settingsBtn);
            SetPrivateField(menuCtrl, "soundButton", soundBtn);
            SetPrivateField(menuCtrl, "soundIcon", soundIcon);
            SetPrivateField(menuCtrl, "soundOnSprite", LoadIcon("Icon_SoundOn.png"));
            SetPrivateField(menuCtrl, "soundOffSprite", LoadIcon("Icon_SoundOff.png"));
            SetPrivateField(menuCtrl, "musicButton", musicBtn);
            SetPrivateField(menuCtrl, "musicIcon", musicIcon);
            SetPrivateField(menuCtrl, "musicOnSprite", LoadIcon("Icon_MusicOn.png"));
            SetPrivateField(menuCtrl, "musicOffSprite", LoadIcon("Icon_MusicOff.png"));
            SetPrivateField(menuCtrl, "dailyRewardButton", dailyBtn);
            SetPrivateField(menuCtrl, "dailyRewardLabel", dailyTxt);
            SetPrivateField(menuCtrl, "settingsPopup", settingsPopup);

            EditorSceneManager.SaveScene(scene, MainMenuPath);
        }

        private static void BuildGameplayScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Camera cam = CreateCamera(new Color(0.06f, 0.09f, 0.24f, 1f), 7.2f);
            CreateEventSystem();

            // World-space Unlit Alchemy Lab Backdrop scaled cleanly for portrait & desktop WebGL viewports
            var backdrop = new GameObject("GameplayBackdrop");
            backdrop.transform.position = new Vector3(0f, 0f, 5f);
            var backdropSr = backdrop.AddComponent<SpriteRenderer>();
            backdropSr.sprite = _bgSprite;
            Shader unlitShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            Material bgMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Glass/UnlitBackdropMat.mat");
            if (bgMat == null)
            {
                bgMat = new Material(unlitShader);
                AssetDatabase.CreateAsset(bgMat, "Assets/Materials/Glass/UnlitBackdropMat.mat");
            }
            backdropSr.sharedMaterial = bgMat;
            backdropSr.sortingLayerName = "Background";
            backdropSr.sortingOrder = 0;
            var fit = backdrop.AddComponent<CameraFitSprite>();
            SetPrivateField(fit, "targetCamera", cam);
            fit.Fit();

            GameBootstrapper boot = CreateBootstrapperWithAudio();

            // Context + VFX + Board Presenter
            var contextGo = new GameObject("GameplayContext");
            var context = contextGo.AddComponent<GameplayContext>();
            SetPrivateField(context, "levelDatabase", boot.Database);
            SetPrivateField(context, "levelConfig", boot.Config);
            SetPrivateField(context, "paletteConfig", boot.Palette);

            var vfxGo = new GameObject("VFXManager");
            var vfxManager = vfxGo.AddComponent<VFXManager>();
            SetPrivateField(vfxManager, "poolRoot", vfxGo.transform);
            SetPrivateField(vfxManager, "splashPrefab", AssetDatabase.LoadAssetAtPath<ParticleSystem>(PrefabAndAudioBuilder.SplashVfxPath));
            SetPrivateField(vfxManager, "dropletPrefab", AssetDatabase.LoadAssetAtPath<ParticleSystem>(PrefabAndAudioBuilder.DropletVfxPath));
            SetPrivateField(vfxManager, "bubbleBurstPrefab", AssetDatabase.LoadAssetAtPath<ParticleSystem>(PrefabAndAudioBuilder.BubbleBurstVfxPath));
            SetPrivateField(vfxManager, "victoryConfettiPrefab", AssetDatabase.LoadAssetAtPath<ParticleSystem>(PrefabAndAudioBuilder.VictoryConfettiVfxPath));

            var streamPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAndAudioBuilder.PourStreamPrefabPath);
            var streamObj = (GameObject)PrefabUtility.InstantiatePrefab(streamPrefab);
            streamObj.name = "PourStream";
            var streamView = streamObj.GetComponent<LiquidStreamView>();

            var boardGo = new GameObject("TubesBoard");
            var selectionCtrl = boardGo.AddComponent<TubeSelectionController>();
            SetPrivateField(selectionCtrl, "gameplayCamera", cam);
            var layoutMgr = boardGo.AddComponent<TubeLayoutManager>();
            var pourCtrl = boardGo.AddComponent<PourController>();
            SetPrivateField(pourCtrl, "streamView", streamView);
            SetPrivateField(pourCtrl, "selectionController", selectionCtrl);

            var tubesRoot = new GameObject("TubesContainer");
            tubesRoot.transform.SetParent(boardGo.transform, false);

            var boardPresenter = boardGo.AddComponent<TubeBoardPresenter>();
            SetPrivateField(boardPresenter, "gameplayContext", context);
            SetPrivateField(boardPresenter, "tubePrefab", AssetDatabase.LoadAssetAtPath<TubeController>(PrefabAndAudioBuilder.TubePrefabPath));
            SetPrivateField(boardPresenter, "tubesContainer", tubesRoot.transform);
            SetPrivateField(boardPresenter, "layoutManager", layoutMgr);
            SetPrivateField(boardPresenter, "selectionController", selectionCtrl);
            SetPrivateField(boardPresenter, "pourController", pourCtrl);
            SetPrivateField(boardPresenter, "paletteConfig", boot.Palette);
            SetPrivateField(boardPresenter, "gameplayCamera", cam);

            // Gameplay Canvas & HUD
            Canvas canvas = CreateScreenCanvas("GameplayCanvas", cam);
            RectTransform safe = CreateSafeAreaRoot(canvas.transform);

            // Top HUD Bar
            var topBar = CreateUiRect("TopHUD", safe, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(-40f, 140f));
            var topPanelImg = topBar.AddComponent<Image>();
            topPanelImg.sprite = _panelSprite;
            topPanelImg.type = Image.Type.Sliced;
            topPanelImg.color = new Color(0.08f, 0.11f, 0.28f, 0.72f);

            (Button pauseBtn, _) = CreateCircleIconButton("PauseButton", topBar.transform, 102f, new Color(0.32f, 0.44f, 0.92f, 1f), LoadIcon("Icon_Pause.png"));
            var pauseRt = pauseBtn.GetComponent<RectTransform>();
            pauseRt.anchorMin = new Vector2(0f, 0.5f);
            pauseRt.anchorMax = new Vector2(0f, 0.5f);
            pauseRt.anchoredPosition = new Vector2(76f, 0f);

            var centerInfo = CreateUiRect("CenterLevelInfo", topBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 116f));
            TMP_Text levelNumTmp = CreateTmpText("LevelNumberText", centerInfo.transform, "LEVEL 1", 42, TextAlignmentOptions.Center, FontStyles.Bold);
            var lvlRt = levelNumTmp.GetComponent<RectTransform>();
            lvlRt.anchorMin = new Vector2(0f, 0.48f);
            lvlRt.anchorMax = new Vector2(1f, 0.96f);
            lvlRt.offsetMin = Vector2.zero;
            lvlRt.offsetMax = Vector2.zero;

            TMP_Text movesTmp = CreateTmpText("MovesText", centerInfo.transform, "MOVES 0 / 6", 26, TextAlignmentOptions.Center, FontStyles.Bold);
            movesTmp.color = new Color(0.58f, 0.92f, 1f, 1f);
            var movRt = movesTmp.GetComponent<RectTransform>();
            movRt.anchorMin = new Vector2(0f, 0.06f);
            movRt.anchorMax = new Vector2(1f, 0.48f);
            movRt.offsetMin = Vector2.zero;
            movRt.offsetMax = Vector2.zero;

            TMP_Text coinsTmp = CreatePillCounter("CoinsBadge", topBar.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-190f, 0f), new Vector2(190f, 76f), LoadIcon("Icon_StarFilled.png"), new Color(1f, 0.82f, 0.22f, 1f), "150");
            (Button debugBtn, _) = CreateGlossyButton("DebugButton", topBar.transform, new Vector2(96f, 74f), new Color(0.28f, 0.34f, 0.62f, 0.92f), null, "DBG", 24);
            var dbgRt = debugBtn.GetComponent<RectTransform>();
            dbgRt.anchorMin = new Vector2(1f, 0.5f);
            dbgRt.anchorMax = new Vector2(1f, 0.5f);
            dbgRt.anchoredPosition = new Vector2(-62f, 0f);

            // Hint Toast & Debug Overlay below TopHUD
            GameObject hintBanner = CreateUiRect("HintBanner", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(720f, 68f));
            var hintImg = hintBanner.AddComponent<Image>();
            hintImg.sprite = _panelSprite;
            hintImg.type = Image.Type.Sliced;
            hintImg.color = new Color(0.12f, 0.44f, 0.72f, 0.94f);
            TMP_Text hintTxt = CreateTmpText("HintBannerText", hintBanner.transform, "HINT: Tube 1 -> Tube 3", 28, TextAlignmentOptions.Center, FontStyles.Bold);
            StretchFill(hintTxt.GetComponent<RectTransform>(), 16f, 8f);
            hintBanner.SetActive(false);

            GameObject debugPanel = CreateUiRect("DebugSolverPanel", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -248f), new Vector2(880f, 132f));
            var dbgPanelImg = debugPanel.AddComponent<Image>();
            dbgPanelImg.sprite = _panelSprite;
            dbgPanelImg.type = Image.Type.Sliced;
            dbgPanelImg.color = new Color(0.05f, 0.08f, 0.18f, 0.88f);
            TMP_Text debugTxt = CreateTmpText("DebugStatsText", debugPanel.transform, "Solver stats...", 22, TextAlignmentOptions.Center, FontStyles.Normal);
            debugTxt.color = new Color(0.75f, 0.96f, 0.88f, 1f);
            StretchFill(debugTxt.GetComponent<RectTransform>(), 20f, 10f);
            debugPanel.SetActive(false);

            // Bottom Action Bar
            var bottomBar = CreateUiRect("BottomActions", safe, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(-40f, 172f));
            var bLayout = bottomBar.AddComponent<HorizontalLayoutGroup>();
            bLayout.spacing = 18f;
            bLayout.childAlignment = TextAnchor.MiddleCenter;
            bLayout.childControlWidth = false;
            bLayout.childControlHeight = false;

            (Button undoBtn, _) = CreateActionButtonWithLabel("UndoButton", bottomBar.transform, new Color(0.28f, 0.56f, 0.96f, 1f), LoadIcon("Icon_Undo.png"), "UNDO", out _);
            (Button addTubeBtn, TMP_Text addTubeBadge) = CreateActionButtonWithLabel("AddTubeButton", bottomBar.transform, new Color(0.18f, 0.78f, 0.62f, 1f), LoadIcon("Icon_AddTube.png"), "+1 TUBE", out _);
            (Button hintBtn, _) = CreateActionButtonWithLabel("HintButton", bottomBar.transform, new Color(0.95f, 0.64f, 0.16f, 1f), LoadIcon("Icon_Hint.png"), "HINT", out _);
            (Button restartBtn, _) = CreateActionButtonWithLabel("RestartButton", bottomBar.transform, new Color(0.88f, 0.34f, 0.48f, 1f), LoadIcon("Icon_Restart.png"), "RESTART", out _);

            // Modals
            SettingsPopupController settingsPopup = BuildSettingsPopup(canvas.transform);
            PausePopupController pausePopup = BuildPausePopup(canvas.transform, context, settingsPopup);
            LevelCompletePopupController winPopup = BuildLevelCompletePopup(canvas.transform, context);

            // Ensure Pause sits cleanly behind Settings when opened from Pause
            settingsPopup.transform.SetAsLastSibling();

            var hud = canvas.gameObject.AddComponent<GameplayHUDController>();
            SetPrivateField(hud, "gameplayContext", context);
            SetPrivateField(hud, "pausePopup", pausePopup);
            SetPrivateField(hud, "levelNumberText", levelNumTmp);
            SetPrivateField(hud, "movesCountText", movesTmp);
            SetPrivateField(hud, "coinsText", coinsTmp);
            SetPrivateField(hud, "pauseButton", pauseBtn);
            SetPrivateField(hud, "debugToggleButton", debugBtn);
            SetPrivateField(hud, "undoButton", undoBtn);
            SetPrivateField(hud, "restartButton", restartBtn);
            SetPrivateField(hud, "addTubeButton", addTubeBtn);
            SetPrivateField(hud, "hintButton", hintBtn);
            SetPrivateField(hud, "addTubeBadgeText", addTubeBadge);
            SetPrivateField(hud, "hintBannerRoot", hintBanner);
            SetPrivateField(hud, "hintBannerText", hintTxt);
            SetPrivateField(hud, "debugPanelRoot", debugPanel);
            SetPrivateField(hud, "debugStatsText", debugTxt);

            EditorSceneManager.SaveScene(scene, GameplayPath);
        }

        private static void BuildLevelSelectScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Camera cam = CreateCamera(new Color(0.06f, 0.09f, 0.24f, 1f), 7.2f);
            CreateEventSystem();
            GameBootstrapper boot = CreateBootstrapperWithAudio();

            Canvas canvas = CreateScreenCanvas("LevelSelectCanvas", cam);
            CreateFullCoverBackgroundImage(canvas.transform);
            RectTransform safe = CreateSafeAreaRoot(canvas.transform);

            // Header
            var header = CreateUiRect("Header", safe, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(-48f, 132f));
            var headerPanel = header.AddComponent<Image>();
            headerPanel.sprite = _panelSprite;
            headerPanel.type = Image.Type.Sliced;
            headerPanel.color = new Color(0.09f, 0.12f, 0.30f, 0.78f);

            (Button backBtn, _) = CreateCircleIconButton("BackButton", header.transform, 96f, new Color(0.32f, 0.44f, 0.92f, 1f), LoadIcon("Icon_Home.png"));
            var backRt = backBtn.GetComponent<RectTransform>();
            backRt.anchorMin = new Vector2(0f, 0.5f);
            backRt.anchorMax = new Vector2(0f, 0.5f);
            backRt.anchoredPosition = new Vector2(68f, 0f);

            var titleTmp = CreateTmpText("Title", header.transform, "LEVELS", 48, TextAlignmentOptions.Center, FontStyles.Bold);
            var titleRt = titleTmp.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.22f, 0f);
            titleRt.anchorMax = new Vector2(0.62f, 1f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;

            TMP_Text starsSummary = CreatePillCounter("StarsSummary", header.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-124f, 28f), new Vector2(224f, 52f), LoadIcon("Icon_StarFilled.png"), new Color(0.28f, 0.86f, 1f, 1f), "0 / 180");
            TMP_Text coinsSummary = CreatePillCounter("CoinsSummary", header.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-124f, -28f), new Vector2(224f, 52f), LoadIcon("Icon_StarFilled.png"), new Color(1f, 0.82f, 0.22f, 1f), "150");

            // ScrollRect + Grid using RectMask2D (clean zero-stencil-artifact masking)
            var scrollGo = CreateUiRect("LevelGridScroll", safe, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.offsetMin = new Vector2(24f, 28f);
            scrollRt.offsetMax = new Vector2(-24f, -172f);

            scrollGo.AddComponent<RectMask2D>();
            var scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;

            var viewport = scrollRt;
            scrollRect.viewport = viewport;

            var contentGo = CreateUiRect("GridContent", viewport, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(900f, 1200f));
            var contentRt = contentGo.GetComponent<RectTransform>();
            var grid = contentGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(194f, 210f);
            grid.spacing = new Vector2(18f, 20f);
            grid.padding = new RectOffset(18, 18, 24, 48);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.childAlignment = TextAnchor.UpperCenter;

            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scrollRect.content = contentRt;

            var ctrl = canvas.gameObject.AddComponent<LevelSelectController>();
            SetPrivateField(ctrl, "levelDatabase", boot.Database);
            SetPrivateField(ctrl, "levelConfig", boot.Config);
            SetPrivateField(ctrl, "paletteConfig", boot.Palette);
            SetPrivateField(ctrl, "scrollRect", scrollRect);
            SetPrivateField(ctrl, "gridContent", contentRt);
            SetPrivateField(ctrl, "tilePrefab", AssetDatabase.LoadAssetAtPath<LevelSelectTileView>(LevelTilePrefabPath));
            SetPrivateField(ctrl, "starsSummaryText", starsSummary);
            SetPrivateField(ctrl, "coinsSummaryText", coinsSummary);
            SetPrivateField(ctrl, "backButton", backBtn);
            SetPrivateField(ctrl, "starFilledSprite", LoadIcon("Icon_StarFilled.png"));
            SetPrivateField(ctrl, "starEmptySprite", LoadIcon("Icon_StarEmpty.png"));

            EditorSceneManager.SaveScene(scene, LevelSelectPath);
        }

        private static SettingsPopupController BuildSettingsPopup(Transform parent)
        {
            (GameObject root, CanvasGroup cg, RectTransform card, Button backdropBtn) = CreateModalShell("SettingsPopup", parent, new Vector2(760f, 640f), "SETTINGS");
            (Button closeBtn, _) = CreateCircleIconButton("CloseButton", card, 84f, new Color(0.88f, 0.34f, 0.44f, 1f), LoadIcon("Icon_Close.png"));
            var closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-46f, -46f);

            var rows = CreateUiRect("SettingsRows", card, new Vector2(0.5f, 0.45f), new Vector2(0.5f, 0.45f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 340f));
            var vlg = rows.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 36f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;

            (Button sndBtn, Image sndIcon) = CreateGlossyToggleRow("SoundRow", rows.transform, "SOUND EFFECTS", LoadIcon("Icon_SoundOn.png"), new Color(0.20f, 0.76f, 0.56f, 1f));
            (Button musBtn, Image musIcon) = CreateGlossyToggleRow("MusicRow", rows.transform, "MUSIC", LoadIcon("Icon_MusicOn.png"), new Color(0.32f, 0.62f, 0.96f, 1f));

            var ctrl = root.AddComponent<SettingsPopupController>();
            SetPrivateField(ctrl, "overlayGroup", cg);
            SetPrivateField(ctrl, "cardTransform", card);
            SetPrivateField(ctrl, "soundToggleButton", sndBtn);
            SetPrivateField(ctrl, "soundIconImage", sndIcon);
            SetPrivateField(ctrl, "soundOnSprite", LoadIcon("Icon_SoundOn.png"));
            SetPrivateField(ctrl, "soundOffSprite", LoadIcon("Icon_SoundOff.png"));
            SetPrivateField(ctrl, "musicToggleButton", musBtn);
            SetPrivateField(ctrl, "musicIconImage", musIcon);
            SetPrivateField(ctrl, "musicOnSprite", LoadIcon("Icon_MusicOn.png"));
            SetPrivateField(ctrl, "musicOffSprite", LoadIcon("Icon_MusicOff.png"));
            SetPrivateField(ctrl, "closeButton", closeBtn);
            SetPrivateField(ctrl, "backdropCloseButton", backdropBtn);
            return ctrl;
        }

        private static PausePopupController BuildPausePopup(Transform parent, GameplayContext context, SettingsPopupController settings)
        {
            (GameObject root, CanvasGroup cg, RectTransform card, _) = CreateModalShell("PausePopup", parent, new Vector2(740f, 760f), "PAUSED");

            var col = CreateUiRect("PauseButtons", card, new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 520f));
            var vlg = col.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 24f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;

            (Button resumeBtn, _) = CreateGlossyButton("ResumeButton", col.transform, new Vector2(520f, 108f), new Color(0.16f, 0.78f, 0.64f, 1f), LoadIcon("Icon_Play.png"), "RESUME", 36);
            (Button restartBtn, _) = CreateGlossyButton("RestartButton", col.transform, new Vector2(520f, 108f), new Color(0.95f, 0.62f, 0.16f, 1f), LoadIcon("Icon_Restart.png"), "RESTART", 36);
            (Button settingsBtn, _) = CreateGlossyButton("SettingsButton", col.transform, new Vector2(520f, 108f), new Color(0.32f, 0.54f, 0.96f, 1f), LoadIcon("Icon_Settings.png"), "SETTINGS", 36);
            (Button homeBtn, _) = CreateGlossyButton("HomeButton", col.transform, new Vector2(520f, 108f), new Color(0.56f, 0.40f, 0.86f, 1f), LoadIcon("Icon_Home.png"), "MAIN MENU", 36);

            var ctrl = root.AddComponent<PausePopupController>();
            SetPrivateField(ctrl, "gameplayContext", context);
            SetPrivateField(ctrl, "overlayGroup", cg);
            SetPrivateField(ctrl, "cardTransform", card);
            SetPrivateField(ctrl, "settingsPopup", settings);
            SetPrivateField(ctrl, "resumeButton", resumeBtn);
            SetPrivateField(ctrl, "restartButton", restartBtn);
            SetPrivateField(ctrl, "settingsButton", settingsBtn);
            SetPrivateField(ctrl, "homeButton", homeBtn);
            return ctrl;
        }

        private static LevelCompletePopupController BuildLevelCompletePopup(Transform parent, GameplayContext context)
        {
            (GameObject root, CanvasGroup cg, RectTransform card, _) = CreateModalShell("LevelCompletePopup", parent, new Vector2(780f, 940f), "LEVEL COMPLETE!");

            TMP_Text titleTmp = card.Find("ModalTitle").GetComponent<TMP_Text>();
            TMP_Text subtitleTmp = CreateTmpText("SubtitleText", card, "Level 1  •  Beginner  •  PERFECT CLEAR!", 28, TextAlignmentOptions.Center, FontStyles.Bold);
            subtitleTmp.color = new Color(0.56f, 0.92f, 1f, 1f);
            var subRt = subtitleTmp.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.06f, 0.78f);
            subRt.anchorMax = new Vector2(0.94f, 0.85f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;

            var starsBar = CreateUiRect("StarsBar", card, new Vector2(0.5f, 0.67f), new Vector2(0.5f, 0.67f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 150f));
            var hlg = starsBar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 32f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            var starImgs = new List<Image>(3);
            Sprite filled = LoadIcon("Icon_StarFilled.png");
            Sprite empty = LoadIcon("Icon_StarEmpty.png");
            for (int i = 0; i < 3; i++)
            {
                var st = CreateImage($"WinStar_{i}", starsBar.transform, filled, new Color(1f, 0.88f, 0.25f, 1f));
                st.GetComponent<RectTransform>().sizeDelta = i == 1 ? new Vector2(142f, 142f) : new Vector2(116f, 116f);
                starImgs.Add(st);
            }

            // Performance Statistics Card
            var statsPanel = CreateUiRect("PerformanceStatsCard", card, new Vector2(0.5f, 0.49f), new Vector2(0.5f, 0.49f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 140f));
            var statsImg = statsPanel.AddComponent<Image>();
            statsImg.sprite = _panelSprite;
            statsImg.type = Image.Type.Sliced;
            statsImg.color = new Color(0.09f, 0.12f, 0.34f, 0.86f);
            statsImg.raycastTarget = false;

            TMP_Text movesTmp = CreateTmpText("MovesUsedText", statsPanel.transform, "Moves: 6 / Par 6", 34, TextAlignmentOptions.Center, FontStyles.Bold);
            var movesRt = movesTmp.GetComponent<RectTransform>();
            movesRt.anchorMin = new Vector2(0.05f, 0.50f);
            movesRt.anchorMax = new Vector2(0.95f, 0.94f);
            movesRt.offsetMin = Vector2.zero;
            movesRt.offsetMax = Vector2.zero;

            TMP_Text perfTmp = CreateTmpText("PerformanceStatsText", statsPanel.transform, "Time: 00:08    |    Best: 6 Moves", 24, TextAlignmentOptions.Center, FontStyles.Normal);
            perfTmp.color = new Color(0.76f, 0.88f, 1f, 1f);
            var perfRt = perfTmp.GetComponent<RectTransform>();
            perfRt.anchorMin = new Vector2(0.05f, 0.08f);
            perfRt.anchorMax = new Vector2(0.95f, 0.48f);
            perfRt.offsetMin = Vector2.zero;
            perfRt.offsetMax = Vector2.zero;

            TMP_Text rewardTmp = CreateTmpText("RewardCoinsText", card, "+70 Coins", 40, TextAlignmentOptions.Center, FontStyles.Bold);
            rewardTmp.color = new Color(1f, 0.86f, 0.24f, 1f);
            var rewRt = rewardTmp.GetComponent<RectTransform>();
            rewRt.anchorMin = new Vector2(0.08f, 0.34f);
            rewRt.anchorMax = new Vector2(0.92f, 0.41f);
            rewRt.offsetMin = Vector2.zero;
            rewRt.offsetMax = Vector2.zero;

            (Button nextBtn, _) = CreateGlossyButton("NextLevelButton", card, new Vector2(580f, 120f), new Color(0.16f, 0.82f, 0.56f, 1f), LoadIcon("Icon_Play.png"), "NEXT LEVEL", 38);
            var nextRt = nextBtn.GetComponent<RectTransform>();
            nextRt.anchorMin = new Vector2(0.5f, 0.23f);
            nextRt.anchorMax = new Vector2(0.5f, 0.23f);

            var subRow = CreateUiRect("SecondaryActions", card, new Vector2(0.5f, 0.10f), new Vector2(0.5f, 0.10f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(610f, 94f));
            var subHlg = subRow.AddComponent<HorizontalLayoutGroup>();
            subHlg.spacing = 18f;
            subHlg.childAlignment = TextAnchor.MiddleCenter;
            subHlg.childControlWidth = false;
            subHlg.childControlHeight = false;

            (Button homeBtn, _) = CreateGlossyButton("HomeButton", subRow.transform, new Vector2(184f, 90f), new Color(0.45f, 0.36f, 0.86f, 1f), LoadIcon("Icon_Home.png"), "HOME", 24);
            (Button levelsBtn, _) = CreateGlossyButton("LevelsButton", subRow.transform, new Vector2(184f, 90f), new Color(0.32f, 0.50f, 0.94f, 1f), LoadIcon("Icon_Levels.png"), "LEVELS", 24);
            (Button replayBtn, _) = CreateGlossyButton("ReplayButton", subRow.transform, new Vector2(184f, 90f), new Color(0.94f, 0.60f, 0.18f, 1f), LoadIcon("Icon_Restart.png"), "REPLAY", 24);

            var ctrl = root.AddComponent<LevelCompletePopupController>();
            SetPrivateField(ctrl, "gameplayContext", context);
            SetPrivateField(ctrl, "overlayGroup", cg);
            SetPrivateField(ctrl, "cardTransform", card);
            SetPrivateField(ctrl, "titleText", titleTmp);
            SetPrivateField(ctrl, "subtitleText", subtitleTmp);
            SetPrivateField(ctrl, "movesText", movesTmp);
            SetPrivateField(ctrl, "performanceStatsText", perfTmp);
            SetPrivateField(ctrl, "rewardText", rewardTmp);
            SetPrivateListField(ctrl, "starImages", starImgs);
            SetPrivateField(ctrl, "starFilledSprite", filled);
            SetPrivateField(ctrl, "starEmptySprite", empty);
            SetPrivateField(ctrl, "nextLevelButton", nextBtn);
            SetPrivateField(ctrl, "homeButton", homeBtn);
            SetPrivateField(ctrl, "levelSelectButton", levelsBtn);
            SetPrivateField(ctrl, "replayButton", replayBtn);
            return ctrl;
        }

        private static GameBootstrapper CreateBootstrapperWithAudio()
        {
            var go = new GameObject("GameBootstrapper");
            var boot = go.AddComponent<GameBootstrapper>();
            var audioGo = new GameObject("AudioManager");
            audioGo.transform.SetParent(go.transform, false);
            var audio = audioGo.AddComponent<AudioManager>();

            SetPrivateField(audio, "tubeSelectClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_tube_select.wav"));
            SetPrivateField(audio, "tubeDeselectClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_tube_deselect.wav"));
            SetPrivateField(audio, "pourStartClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_pour_start.wav"));
            SetPrivateField(audio, "liquidFlowLoopClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_liquid_flow.wav"));
            SetPrivateField(audio, "liquidSplashClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_liquid_splash.wav"));
            SetPrivateField(audio, "invalidMoveClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_invalid_move.wav"));
            SetPrivateField(audio, "undoClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_undo.wav"));
            SetPrivateField(audio, "restartClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_restart.wav"));
            SetPrivateField(audio, "addTubeClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_add_tube.wav"));
            SetPrivateField(audio, "buttonClickClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_button_click.wav"));
            SetPrivateField(audio, "tubeCompleteClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_tube_complete.wav"));
            SetPrivateField(audio, "levelCompleteClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/sfx_level_complete.wav"));
            SetPrivateField(audio, "backgroundMusicClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Music/AmbientPuzzleLoop.wav"));

            LevelDatabase db = AssetDatabase.LoadAssetAtPath<LevelDatabase>("Assets/Data/Levels/LevelDatabase.asset");
            LevelConfig cfg = AssetDatabase.LoadAssetAtPath<LevelConfig>("Assets/Data/Config/LevelConfig.asset");
            LiquidPaletteConfig pal = AssetDatabase.LoadAssetAtPath<LiquidPaletteConfig>("Assets/Data/Config/LiquidPaletteConfig.asset");

            SetPrivateField(boot, "levelDatabase", db);
            SetPrivateField(boot, "levelConfig", cfg);
            SetPrivateField(boot, "paletteConfig", pal);
            SetPrivateField(boot, "audioManagerPrefabOrChild", audio);
            return boot;
        }

        private static Camera CreateCamera(Color clearColor, float orthoSize)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = orthoSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = clearColor;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();
            return cam;
        }

        private static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        private static Canvas CreateScreenCanvas(string name, Camera renderCam = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            if (renderCam != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = renderCam;
                canvas.planeDistance = 2f;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            canvas.sortingLayerName = "UI";
            canvas.sortingOrder = 0;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private static void CreateFullCoverBackgroundImage(Transform canvasTransform)
        {
            var bgGo = new GameObject("BackgroundImage", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            bgGo.transform.SetParent(canvasTransform, false);
            var img = bgGo.GetComponent<Image>();
            img.sprite = _bgSprite;
            img.raycastTarget = false;

            var fitter = bgGo.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 9f / 16f;
        }

        private static RectTransform CreateSafeAreaRoot(Transform parent)
        {
            var safeGo = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaFitter));
            safeGo.transform.SetParent(parent, false);
            var rt = safeGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static GameObject CreateUiRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return go;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color tint)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        private static TMP_Text CreateTmpText(string name, Transform parent, string text, float fontSize, TextAlignmentOptions align, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (_fontAsset != null) tmp.font = _fontAsset;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TMP_Text CreatePillCounter(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Sprite icon, Color iconTint, string initialText)
        {
            var pill = CreateUiRect(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), anchoredPos, size);
            var img = pill.AddComponent<Image>();
            img.sprite = _panelSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.11f, 0.16f, 0.42f, 0.85f);
            img.raycastTarget = false;

            var ic = CreateImage("Icon", pill.transform, icon, iconTint);
            var icRt = ic.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0f, 0.5f);
            icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.anchoredPosition = new Vector2(size.y * 0.48f, 0f);
            icRt.sizeDelta = new Vector2(size.y * 0.58f, size.y * 0.58f);

            var txt = CreateTmpText("Value", pill.transform, initialText, size.y * 0.42f, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            var txtRt = txt.GetComponent<RectTransform>();
            txtRt.anchorMin = new Vector2(0f, 0f);
            txtRt.anchorMax = new Vector2(1f, 1f);
            txtRt.offsetMin = new Vector2(size.y * 0.90f, 0f);
            txtRt.offsetMax = new Vector2(-12f, 0f);
            return txt;
        }

        private static (Button btn, TMP_Text txt) CreateGlossyButton(string name, Transform parent, Vector2 size, Color tint, Sprite icon, string label, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonAnimator));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.sprite = _buttonSprite;
            img.type = Image.Type.Sliced;
            img.color = tint;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            AddUiShadow(go);

            if (icon != null)
            {
                var ic = CreateImage("Icon", go.transform, icon, Color.white);
                var icRt = ic.GetComponent<RectTransform>();
                icRt.anchorMin = new Vector2(0f, 0.5f);
                icRt.anchorMax = new Vector2(0f, 0.5f);
                icRt.anchoredPosition = new Vector2(size.y * 0.46f, 0f);
                icRt.sizeDelta = new Vector2(size.y * 0.46f, size.y * 0.46f);
            }

            TMP_Text tmp = CreateTmpText("Label", go.transform, label, fontSize, TextAlignmentOptions.Center, FontStyles.Bold);
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 14f;
            tmp.fontSizeMax = fontSize;
            var tmpRt = tmp.GetComponent<RectTransform>();
            tmpRt.anchorMin = Vector2.zero;
            tmpRt.anchorMax = Vector2.one;
            tmpRt.offsetMin = new Vector2(icon != null ? size.y * 0.78f : 12f, 4f);
            tmpRt.offsetMax = new Vector2(-12f, -4f);

            return (btn, tmp);
        }

        private static (Button btn, Image iconImg) CreateCircleIconButton(string name, Transform parent, float diameter, Color tint, Sprite icon)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonAnimator));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(diameter, diameter);

            var bg = go.GetComponent<Image>();
            bg.sprite = _circleSprite;
            bg.color = tint;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            AddUiShadow(go);

            var ic = CreateImage("Icon", go.transform, icon, Color.white);
            var icRt = ic.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.5f, 0.5f);
            icRt.anchorMax = new Vector2(0.5f, 0.5f);
            icRt.sizeDelta = new Vector2(diameter * 0.52f, diameter * 0.52f);
            return (btn, ic);
        }

        private static (Button btn, TMP_Text badgeTxt) CreateActionButtonWithLabel(string name, Transform parent, Color tint, Sprite icon, string labelText, out TMP_Text titleTxt)
        {
            var container = CreateUiRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(188f, 146f));
            var bgImg = container.AddComponent<Image>();
            bgImg.sprite = _buttonSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = tint;

            var btn = container.AddComponent<Button>();
            btn.targetGraphic = bgImg;
            container.AddComponent<UIButtonAnimator>();
            AddUiShadow(container);

            var ic = CreateImage("Icon", container.transform, icon, Color.white);
            var icRt = ic.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.5f, 0.62f);
            icRt.anchorMax = new Vector2(0.5f, 0.62f);
            icRt.sizeDelta = new Vector2(64f, 64f);

            titleTxt = CreateTmpText("Label", container.transform, labelText, 24, TextAlignmentOptions.Center, FontStyles.Bold);
            var lblRt = titleTxt.GetComponent<RectTransform>();
            lblRt.anchorMin = new Vector2(0.05f, 0.08f);
            lblRt.anchorMax = new Vector2(0.95f, 0.36f);
            lblRt.offsetMin = Vector2.zero;
            lblRt.offsetMax = Vector2.zero;

            var badgeTxt = CreateTmpText("Badge", container.transform, string.Empty, 20, TextAlignmentOptions.Right, FontStyles.Bold);
            badgeTxt.color = new Color(1f, 0.96f, 0.56f, 1f);
            var badgeRt = badgeTxt.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0.55f, 0.72f);
            badgeRt.anchorMax = new Vector2(0.92f, 0.94f);
            badgeRt.offsetMin = Vector2.zero;
            badgeRt.offsetMax = Vector2.zero;

            return (btn, badgeTxt);
        }

        private static (Button btn, Image icon) CreateGlossyToggleRow(string name, Transform parent, string labelText, Sprite icon, Color btnColor)
        {
            var row = CreateUiRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 118f));
            var txt = CreateTmpText("Label", row.transform, labelText, 32, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            var txtRt = txt.GetComponent<RectTransform>();
            txtRt.anchorMin = new Vector2(0f, 0f);
            txtRt.anchorMax = new Vector2(0.68f, 1f);
            txtRt.offsetMin = new Vector2(12f, 0f);
            txtRt.offsetMax = Vector2.zero;

            (Button btn, Image icImg) = CreateCircleIconButton("ToggleBtn", row.transform, 108f, btnColor, icon);
            var bRt = btn.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.anchoredPosition = new Vector2(-64f, 0f);
            return (btn, icImg);
        }

        private static (GameObject root, CanvasGroup cg, RectTransform card, Button backdropBtn) CreateModalShell(string name, Transform parent, Vector2 cardSize, string title)
        {
            var root = CreateUiRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var cg = root.AddComponent<CanvasGroup>();

            var backdrop = CreateUiRect("Backdrop", root.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var bdImg = backdrop.AddComponent<Image>();
            bdImg.color = new Color(0.03f, 0.04f, 0.12f, 0.78f);
            var bdBtn = backdrop.AddComponent<Button>();
            bdBtn.transition = Selectable.Transition.None;

            var cardGo = CreateUiRect("ModalCard", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, cardSize);
            var cardImg = cardGo.AddComponent<Image>();
            cardImg.sprite = _panelSprite;
            cardImg.type = Image.Type.Sliced;
            cardImg.color = new Color(0.13f, 0.16f, 0.40f, 0.98f);
            AddUiShadow(cardGo);

            var titleTmp = CreateTmpText("ModalTitle", cardGo.transform, title, 48, TextAlignmentOptions.Center, FontStyles.Bold);
            var titleRt = titleTmp.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.08f, 0.84f);
            titleRt.anchorMax = new Vector2(0.92f, 0.96f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;

            return (root, cg, cardGo.GetComponent<RectTransform>(), bdBtn);
        }

        private static void AddUiShadow(GameObject target)
        {
            var sh = target.AddComponent<Shadow>();
            sh.effectColor = new Color(0.02f, 0.03f, 0.10f, 0.52f);
            sh.effectDistance = new Vector2(0f, -6f);
        }

        private static void StretchFill(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));
            return t * t * (3f - 2f * t);
        }

        private static Color AlphaBlend(Color dst, Color src)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0.0001f) return Color.clear;
            return new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA,
                outA);
        }

        private static void SetPrivateField(Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = value as Object;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetPrivateListField<T>(Object target, string fieldName, IList<T> items) where T : Object
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null && prop.isArray)
            {
                prop.arraySize = items.Count;
                for (int i = 0; i < items.Count; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
