#if UNITY_EDITOR
using Match3PvP.Core;
using Match3PvP.UI;
using Match3PvP.View;
using UnityEditor;
using UnityEngine;

namespace Match3PvP.Editor
{
    /// <summary>
    /// One-click Editor helper to wire BoardView and Timber Camp sprites into the active scene
    /// without manually dragging 9 sprite references in the Inspector.
    /// </summary>
    public static class BoardPreviewSetup
    {
        private const string CellAssetPath = "Assets/Art/Arenas/TimberCamp/BoardCell_Square.png";
        private const string FrameAssetPath = "Assets/Art/Arenas/TimberCamp/BoardFrame_TimberCamp.png";
        private const string HighlightAssetPath = "Assets/Art/Arenas/TimberCamp/TileHighlight_Ring.png";
        private const string SolidSquareAssetPath = "Assets/Art/Arenas/TimberCamp/SolidSquare.png";
        private const string ShockwaveRingAssetPath = "Assets/Art/Arenas/TimberCamp/ShockwaveRing.png";
        private const string HudCardAssetPath = "Assets/Art/Arenas/TimberCamp/HudCard_Rounded.png";
        private const string SilhouetteAssetPath = "Assets/Art/Arenas/TimberCamp/PlayerSilhouette.png";
        private const string MovePipAssetPath = "Assets/Art/Arenas/TimberCamp/MovePip_Circle.png";
        private const string ExtraMoveP1AssetPath = "Assets/Art/Arenas/TimberCamp/ExtraMove_Sticker_P1.png";
        private const string ExtraMoveP2AssetPath = "Assets/Art/Arenas/TimberCamp/ExtraMove_Sticker_P2.png";
        private const string TurnStickerP1AssetPath = "Assets/Art/Arenas/TimberCamp/TurnSticker_P1.png";
        private const string TurnStickerP2AssetPath = "Assets/Art/Arenas/TimberCamp/TurnSticker_P2.png";
        private const string BoosterCrossCutBluePath = "Assets/Art/Arenas/TimberCamp/BoosterDiagram_CrossCut_Blue.png";
        private const string BoosterCrossCutRedPath = "Assets/Art/Arenas/TimberCamp/BoosterDiagram_CrossCut.png";
        private const string BoosterLineHPath = "Assets/Art/Arenas/TimberCamp/BoosterDiagram_LineH.png";
        private const string BoosterLineVPath = "Assets/Art/Arenas/TimberCamp/BoosterDiagram_LineV.png";
        private const string HomeStoneBgAssetPath = "Assets/Art/Arenas/TimberCamp/HomeStoneTiles_Bg.png";

        private const string SfxSwapPath = "Assets/Audio/sfx_swap.wav";
        private const string SfxInvalidSwapPath = "Assets/Audio/sfx_swap_invalid.wav";
        private const string SfxMatchClearPath = "Assets/Audio/sfx_match_clear.wav";
        private const string SfxTileLandPath = "Assets/Audio/sfx_tile_land.wav";
        private const string SfxLineSweepPath = "Assets/Audio/sfx_line_sweep.wav";
        private const string SfxBombBlastPath = "Assets/Audio/sfx_bomb_blast.wav";
        private const string SfxBoltZapPath = "Assets/Audio/sfx_bolt_zap.wav";
        private const string SfxExtraMovePath = "Assets/Audio/sfx_extra_move.wav";
        private const string SfxTurnSwitchPath = "Assets/Audio/sfx_turn_switch.wav";
        private const string SfxMatchWinPath = "Assets/Audio/sfx_match_win.wav";

        [MenuItem("Match3PvP/Setup Timber Camp 8x8 Board in Current Scene")]
        public static void SetupBoardInScene()
        {
            AssetDatabase.Refresh();

            BoardView existing = Object.FindAnyObjectByType<BoardView>();
            GameObject boardGo = existing != null ? existing.gameObject : new GameObject("BoardRoot");
            BoardView boardView = existing != null ? existing : boardGo.AddComponent<BoardView>();

            boardGo.transform.position = Vector3.zero;

            var serialized = new SerializedObject(boardView);

            // Bind all 30 pre-sliced 256x256 PNGs in Assets/Art/Tokens/Sliced/ into TokenSpriteSet_Default.asset
            TokenSpriteSet spriteSet = BuildTokenSpriteSetFromSlicedPngs();
            serialized.FindProperty("_tokenSpriteSet").objectReferenceValue = spriteSet;

            EnsureSpriteImport(CellAssetPath, pixelsPerUnit: 128f);
            EnsureSpriteImport(FrameAssetPath, pixelsPerUnit: 512f);
            EnsureSpriteImport(HighlightAssetPath, pixelsPerUnit: 128f);
            EnsureSpriteImport(SolidSquareAssetPath, pixelsPerUnit: 16f);
            EnsureSpriteImport(ShockwaveRingAssetPath, pixelsPerUnit: 128f);
            EnsureSpriteImport(HudCardAssetPath, pixelsPerUnit: 128f, border: new Vector4(24f, 24f, 24f, 24f));
            EnsureSpriteImport(SilhouetteAssetPath, pixelsPerUnit: 128f);
            EnsureSpriteImport(MovePipAssetPath, pixelsPerUnit: 64f);
            EnsureSpriteImport(ExtraMoveP1AssetPath, pixelsPerUnit: 256f);
            EnsureSpriteImport(ExtraMoveP2AssetPath, pixelsPerUnit: 256f);
            EnsureSpriteImport(TurnStickerP1AssetPath, pixelsPerUnit: 256f);
            EnsureSpriteImport(TurnStickerP2AssetPath, pixelsPerUnit: 256f);
            EnsureSpriteImport(BoosterCrossCutBluePath, pixelsPerUnit: 128f);
            EnsureSpriteImport(BoosterCrossCutRedPath, pixelsPerUnit: 128f);
            EnsureSpriteImport(BoosterLineHPath, pixelsPerUnit: 128f);
            EnsureSpriteImport(BoosterLineVPath, pixelsPerUnit: 128f);
            EnsureSpriteImport(HomeStoneBgAssetPath, pixelsPerUnit: 128f);

            serialized.FindProperty("_cellSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(CellAssetPath);
            serialized.FindProperty("_boardFrameSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(FrameAssetPath);
            serialized.FindProperty("_tileHighlightSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(HighlightAssetPath);
            serialized.FindProperty("_solidSquareSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(SolidSquareAssetPath);
            serialized.FindProperty("_shockwaveRingSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(ShockwaveRingAssetPath);
            serialized.FindProperty("_blastDiscSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(MovePipAssetPath);
            serialized.FindProperty("_targetCamera").objectReferenceValue = Camera.main;
            serialized.FindProperty("_lockSeedForDebugging").boolValue = false;
            serialized.FindProperty("_waitForStartMenu").boolValue = true;
            serialized.FindProperty("_showTokens").boolValue = true;
            serialized.FindProperty("_horizontalPaddingCells").floatValue = 0.45f;
            serialized.FindProperty("_verticalPaddingCells").floatValue = 1.50f;

            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(boardView);

            GeometricBackgroundView geometricBg = boardGo.GetComponent<GeometricBackgroundView>();
            if (geometricBg == null)
            {
                geometricBg = boardGo.AddComponent<GeometricBackgroundView>();
            }

            var bgSerialized = new SerializedObject(geometricBg);
            bgSerialized.FindProperty("_targetCamera").objectReferenceValue = Camera.main;
            bgSerialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(geometricBg);

            MobileViewportFrame mobileFrame = boardGo.GetComponent<MobileViewportFrame>();
            if (mobileFrame == null)
            {
                mobileFrame = boardGo.AddComponent<MobileViewportFrame>();
            }

            var frameSerialized = new SerializedObject(mobileFrame);
            frameSerialized.FindProperty("_targetCamera").objectReferenceValue = Camera.main;
            frameSerialized.FindProperty("_boardView").objectReferenceValue = boardView;
            frameSerialized.FindProperty("_geometricBackground").objectReferenceValue = geometricBg;
            frameSerialized.FindProperty("_solidSquareSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(SolidSquareAssetPath);
            frameSerialized.FindProperty("_sideMarginUnits").floatValue = 0.26f;
            frameSerialized.FindProperty("_boardVerticalOffset").floatValue = -0.25f;
            frameSerialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(mobileFrame);

            AnimationQueue animQueue = boardGo.GetComponent<AnimationQueue>();
            if (animQueue == null)
            {
                animQueue = boardGo.AddComponent<AnimationQueue>();
            }

            InputHandler inputHandler = boardGo.GetComponent<InputHandler>();
            if (inputHandler == null)
            {
                inputHandler = boardGo.AddComponent<InputHandler>();
            }

            BotController botController = Object.FindAnyObjectByType<BotController>();
            if (botController == null)
            {
                botController = boardGo.AddComponent<BotController>();
            }

            var botSerialized = new SerializedObject(botController);
            botSerialized.FindProperty("_boardView").objectReferenceValue = boardView;
            botSerialized.FindProperty("_botEnabled").boolValue = true;
            botSerialized.FindProperty("_botPlayerIndex").intValue = 1;
            botSerialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(botController);

            var inputSerialized = new SerializedObject(inputHandler);
            inputSerialized.FindProperty("_boardView").objectReferenceValue = boardView;
            inputSerialized.FindProperty("_botController").objectReferenceValue = botController;
            inputSerialized.FindProperty("_targetCamera").objectReferenceValue = Camera.main;
            inputSerialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(inputHandler);

            MatchHudView hudView = Object.FindAnyObjectByType<MatchHudView>();
            if (hudView == null)
            {
                hudView = boardGo.AddComponent<MatchHudView>();
            }

            var hudSerialized = new SerializedObject(hudView);
            hudSerialized.FindProperty("_boardView").objectReferenceValue = boardView;
            hudSerialized.FindProperty("_geometricBackground").objectReferenceValue = geometricBg;
            hudSerialized.FindProperty("_cardSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(HudCardAssetPath);
            hudSerialized.FindProperty("_silhouetteSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(SilhouetteAssetPath);
            hudSerialized.FindProperty("_pipSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(MovePipAssetPath);
            hudSerialized.FindProperty("_extraMoveStickerP1").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(ExtraMoveP1AssetPath);
            hudSerialized.FindProperty("_extraMoveStickerP2").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(ExtraMoveP2AssetPath);
            hudSerialized.FindProperty("_turnStickerP1").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(TurnStickerP1AssetPath);
            hudSerialized.FindProperty("_turnStickerP2").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(TurnStickerP2AssetPath);
            hudSerialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(hudView);

            BoosterDockView boosterDock = Object.FindAnyObjectByType<BoosterDockView>();
            if (boosterDock == null)
            {
                boosterDock = boardGo.AddComponent<BoosterDockView>();
            }

            var dockSerialized = new SerializedObject(boosterDock);
            dockSerialized.FindProperty("_boardView").objectReferenceValue = boardView;
            dockSerialized.FindProperty("_botController").objectReferenceValue = botController;
            dockSerialized.FindProperty("_cardSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(HudCardAssetPath);
            Sprite blueDiagram = AssetDatabase.LoadAssetAtPath<Sprite>(BoosterCrossCutBluePath);
            Sprite redDiagram = AssetDatabase.LoadAssetAtPath<Sprite>(BoosterCrossCutRedPath);
            if (blueDiagram == null || redDiagram == null)
            {
                Debug.LogWarning("[Match3PvP] Booster diagram sprites were null on first pass; forcing AssetDatabase refresh.");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                blueDiagram = AssetDatabase.LoadAssetAtPath<Sprite>(BoosterCrossCutBluePath);
                redDiagram = AssetDatabase.LoadAssetAtPath<Sprite>(BoosterCrossCutRedPath);
            }

            dockSerialized.FindProperty("_crossCutBlueDiagramSprite").objectReferenceValue = blueDiagram;
            dockSerialized.FindProperty("_crossCutRedDiagramSprite").objectReferenceValue = redDiagram;
            dockSerialized.FindProperty("_lineHorizontalDiagramSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(BoosterLineHPath);
            dockSerialized.FindProperty("_lineVerticalDiagramSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(BoosterLineVPath);
            dockSerialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(boosterDock);

            StartMenuView startMenu = Object.FindAnyObjectByType<StartMenuView>();
            if (startMenu == null)
            {
                startMenu = boardGo.AddComponent<StartMenuView>();
            }

            Sprite homeBgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HomeStoneBgAssetPath);
            if (homeBgSprite == null)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                EnsureSpriteImport(HomeStoneBgAssetPath, pixelsPerUnit: 128f);
                homeBgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HomeStoneBgAssetPath);
            }

            var menuSerialized = new SerializedObject(startMenu);
            menuSerialized.FindProperty("_boardView").objectReferenceValue = boardView;
            menuSerialized.FindProperty("_botController").objectReferenceValue = botController;
            menuSerialized.FindProperty("_homeBackgroundSprite").objectReferenceValue = homeBgSprite;
            menuSerialized.FindProperty("_cardSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(HudCardAssetPath);
            menuSerialized.FindProperty("_silhouetteSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(SilhouetteAssetPath);
            menuSerialized.FindProperty("_pipSprite").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Sprite>(MovePipAssetPath);
            menuSerialized.FindProperty("_crossCutBlueDiagramSprite").objectReferenceValue = blueDiagram;
            menuSerialized.FindProperty("_crossCutRedDiagramSprite").objectReferenceValue = redDiagram;
            menuSerialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(startMenu);

            AudioView audioView = boardGo.GetComponent<AudioView>();
            if (audioView == null)
            {
                audioView = boardGo.AddComponent<AudioView>();
            }

            var audioSerialized = new SerializedObject(audioView);
            audioSerialized.FindProperty("_swapClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxSwapPath);
            audioSerialized.FindProperty("_invalidSwapClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxInvalidSwapPath);
            audioSerialized.FindProperty("_matchClearClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxMatchClearPath);
            audioSerialized.FindProperty("_tileLandClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxTileLandPath);
            audioSerialized.FindProperty("_lineSweepClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxLineSweepPath);
            audioSerialized.FindProperty("_bombBlastClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxBombBlastPath);
            audioSerialized.FindProperty("_boltZapClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxBoltZapPath);
            audioSerialized.FindProperty("_extraMoveClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxExtraMovePath);
            audioSerialized.FindProperty("_turnSwitchClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxTurnSwitchPath);
            audioSerialized.FindProperty("_matchWinClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxMatchWinPath);
            audioSerialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(audioView);

            Selection.activeGameObject = boardGo;

            Debug.Log("[Match3PvP] Timber Camp 8x8 BoardRoot + MobileViewportFrame + AnimationQueue + InputHandler + MatchHudView + AudioView wired cleanly. Press Play!");
        }

        private static TokenSpriteSet BuildTokenSpriteSetFromSlicedPngs()
        {
            const string slicedFolder = "Assets/Art/Tokens/Sliced";
            const string spriteSetAssetPath = "Assets/Art/Tokens/TokenSpriteSet_Default.asset";

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            TokenSpriteSet spriteSet = AssetDatabase.LoadAssetAtPath<TokenSpriteSet>(spriteSetAssetPath);
            if (spriteSet == null)
            {
                spriteSet = ScriptableObject.CreateInstance<TokenSpriteSet>();
                AssetDatabase.CreateAsset(spriteSet, spriteSetAssetPath);
            }

            string[] colorNames = { "Crimson", "Blue", "Green", "Gold", "Violet", "Orange" };
            TokenColor[] coreColors =
            {
                TokenColor.Red,
                TokenColor.Blue,
                TokenColor.Green,
                TokenColor.Yellow,
                TokenColor.Purple,
                TokenColor.Orange
            };

            string[] typeNames = { "Base", "Bomb", "RayV", "RayH", "Compass" };
            SpecialType[] coreSpecials =
            {
                SpecialType.None,
                SpecialType.Bomb,
                SpecialType.LineVertical,
                SpecialType.LineHorizontal,
                SpecialType.Bolt
            };

            for (int r = 0; r < typeNames.Length; r++)
            {
                for (int c = 0; c < colorNames.Length; c++)
                {
                    string assetPath = $"{slicedFolder}/Token_{colorNames[c]}_{typeNames[r]}.png";
                    EnsureSpriteImport(assetPath, pixelsPerUnit: 256f);

                    Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                    if (sprite == null)
                    {
                        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                        sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                    }

                    if (sprite != null)
                    {
                        spriteSet.SetSprite(coreColors[c], coreSpecials[r], sprite);
                    }
                    else
                    {
                        Debug.LogError($"[Match3PvP] Missing sliced token sprite at {assetPath}.");
                    }
                }
            }

            EditorUtility.SetDirty(spriteSet);
            AssetDatabase.SaveAssets();
            return spriteSet;
        }

        private static void EnsureSpriteImport(string assetPath, float pixelsPerUnit, Vector4 border = default)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }

            if (!Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit))
            {
                importer.spritePixelsPerUnit = pixelsPerUnit;
                dirty = true;
            }

            if (importer.spriteBorder != border)
            {
                importer.spriteBorder = border;
                dirty = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }

            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }
        }
    }
}
#endif
