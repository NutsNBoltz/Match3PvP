namespace Match3PvP.Core
{
    /// <summary>
    /// Canonical Slice 0 board and turn constants (MASTER_PLAN.md Section 2.1).
    /// </summary>
    public static class BoardConstants
    {
        public const int BoardWidth = 8;
        public const int BoardHeight = 8;
        public const int ColorCount = 6;
        public const int MovesPerTurn = 5;
        public const int RoundsPerMatch = 3;
        public const int BasePointsPerTile = 1;
    }

    /// <summary>
    /// Six base token colors for Slice 0. Values are locked for deterministic serialization.
    /// </summary>
    public enum TokenColor : byte
    {
        Blue = 0,
        Red = 1,
        Green = 2,
        Yellow = 3,
        Purple = 4,
        Orange = 5
    }

    /// <summary>
    /// Immutable value representing a single tile on the board with a stable identity.
    /// </summary>
    public readonly struct TileData
    {
        public readonly int TileId;
        public readonly TokenColor Color;

        public TileData(int tileId, TokenColor color)
        {
            TileId = tileId;
            Color = color;
        }
    }
}
