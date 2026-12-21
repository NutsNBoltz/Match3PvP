using System;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Swappable low-glare geometric background presets for Match3PvP menus and 8x8 duel board.
    /// Visual-only in View/; never referenced by Core/.
    /// </summary>
    public enum BackgroundStyle
    {
        SlateGrid = 0,
        WarmHexTable = 1,
        DraftChevrons = 2
    }

    [Serializable]
    public struct BackgroundPresetSettings
    {
        public BackgroundStyle Style;
        public string DisplayName;
        public Color CenterColor;
        public Color EdgeColor;
        public Color LineColor;
        [Range(0.01f, 0.14f)] public float LineAlpha;
        [Range(2f, 16f)] public float GridScale;
        [Range(0f, 1.5f)] public float VignetteStrength;
        [Range(0f, 0.35f)] public float CenterSpotlightStrength;
        public Vector2 DriftSpeed;

        public static BackgroundPresetSettings GetDefault(BackgroundStyle style)
        {
            switch (style)
            {
                case BackgroundStyle.WarmHexTable:
                    return new BackgroundPresetSettings
                    {
                        Style = BackgroundStyle.WarmHexTable,
                        DisplayName = "WARM HEX",
                        CenterColor = new Color32(0x24, 0x1C, 0x1A, 0xFF), // #241C1A
                        EdgeColor = new Color32(0x12, 0x0F, 0x10, 0xFF),   // #120F10
                        LineColor = new Color32(0xDF, 0xC8, 0xA8, 0xFF),   // Subtle warm parchment wireframe
                        LineAlpha = 0.055f,
                        GridScale = 5.5f,
                        VignetteStrength = 0.90f,
                        CenterSpotlightStrength = 0.08f,
                        DriftSpeed = new Vector2(0.006f, 0.004f)
                    };

                case BackgroundStyle.DraftChevrons:
                    return new BackgroundPresetSettings
                    {
                        Style = BackgroundStyle.DraftChevrons,
                        DisplayName = "DRAFT CHEVRONS",
                        CenterColor = new Color32(0x1D, 0x24, 0x2C, 0xFF), // Architectural slate
                        EdgeColor = new Color32(0x0D, 0x11, 0x16, 0xFF),
                        LineColor = new Color32(0xC8, 0xD6, 0xE5, 0xFF),
                        LineAlpha = 0.050f,
                        GridScale = 6.5f,
                        VignetteStrength = 0.88f,
                        CenterSpotlightStrength = 0.22f, // Soft center spotlight behind 8x8 tray
                        DriftSpeed = new Vector2(0.009f, 0.005f)
                    };

                case BackgroundStyle.SlateGrid:
                default:
                    return new BackgroundPresetSettings
                    {
                        Style = BackgroundStyle.SlateGrid,
                        DisplayName = "SLATE GRID",
                        CenterColor = new Color32(0x1A, 0x1F, 0x27, 0xFF), // #1A1F27
                        EdgeColor = new Color32(0x0E, 0x11, 0x16, 0xFF),   // #0E1116
                        LineColor = new Color32(0xC6, 0xD4, 0xE4, 0xFF),   // Crisp low-glare blueprint line
                        LineAlpha = 0.058f,
                        GridScale = 6.0f,
                        VignetteStrength = 0.92f,
                        CenterSpotlightStrength = 0.06f,
                        DriftSpeed = new Vector2(0.007f, 0.004f)
                    };
            }
        }
    }

    /// <summary>
    /// Optional ScriptableObject asset allowing custom designer overrides for any BackgroundStyle.
    /// </summary>
    [CreateAssetMenu(fileName = "BackgroundPreset", menuName = "Match3PvP/Background Preset")]
    public sealed class BackgroundPresetAsset : ScriptableObject
    {
        public BackgroundPresetSettings Settings = BackgroundPresetSettings.GetDefault(BackgroundStyle.SlateGrid);
    }
}
