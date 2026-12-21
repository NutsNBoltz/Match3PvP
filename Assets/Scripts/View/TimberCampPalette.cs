using Match3PvP.Core;
using UnityEngine;

namespace Match3PvP.View
{
    /// <summary>
    /// Low-glare Timber Camp palette tokens (MASTER_PLAN.md Section 2.4).
    /// Visual-only constants; never referenced by Core/.
    /// </summary>
    public static class TimberCampPalette
    {
        public static readonly Color SlateBackdrop = new Color32(0x1F, 0x28, 0x2B, 0xFF);   // #1F282B
        public static readonly Color WalnutTray = new Color32(0x2D, 0x24, 0x1E, 0xFF);      // #2D241E
        public static readonly Color WalnutCellDark = new Color32(0x27, 0x1F, 0x1A, 0xFF);  // -4% checkerboard
        public static readonly Color WalnutCellLight = new Color32(0x33, 0x29, 0x22, 0xFF); // +4% checkerboard
        public static readonly Color WoodFrame = new Color32(0x7D, 0x54, 0x32, 0xFF);       // #7D5432
        public static readonly Color MutedBrass = new Color32(0xB8, 0x8B, 0x4A, 0xFF);      // #B88B4A
        public static readonly Color ParchmentCard = new Color32(0xDF, 0xD3, 0xBC, 0xFF);   // #DFD3BC
        public static readonly Color AmberGold = new Color32(0xF2, 0xB8, 0x4B, 0xFF);       // #F2B84B
        public static readonly Color RiverBlue = new Color32(0x4E, 0xA3, 0xE8, 0xFF);       // #4EA3E8

        public static Color GetTokenColor(TokenColor color)
        {
            switch (color)
            {
                case TokenColor.Blue:   return new Color32(0x4E, 0xA3, 0xE8, 0xFF);
                case TokenColor.Red:    return new Color32(0xD9, 0x4B, 0x4B, 0xFF);
                case TokenColor.Green:  return new Color32(0x4E, 0xA8, 0x64, 0xFF);
                case TokenColor.Yellow: return new Color32(0xF2, 0xB8, 0x4B, 0xFF);
                case TokenColor.Purple: return new Color32(0x9B, 0x6B, 0xD1, 0xFF);
                case TokenColor.Orange: return new Color32(0xF2, 0x74, 0x1F, 0xFF); // Matches Atlas Col 5 Orange token
                default:                return Color.white;
            }
        }
    }
}
