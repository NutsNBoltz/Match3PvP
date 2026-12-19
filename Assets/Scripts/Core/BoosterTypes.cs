namespace Match3PvP.Core
{
    /// <summary>
    /// Supported active boosters.
    /// </summary>
    public enum BoosterId : byte
    {
        None = 0,
        CrossCut = 1,
        LineSweeper = 2
    }

    /// <summary>
    /// Orientation for LineSweeper booster targeting.
    /// </summary>
    public enum LineDirection : byte
    {
        Horizontal = 0,
        Vertical = 1
    }

    /// <summary>
    /// Immutable command submitted to BoardState.TryFireBooster.
    /// Row maps to canonical Y in [0, 7] (bottom-to-top); Col maps to canonical X in [0, 7] (left-to-right).
    /// </summary>
    public readonly struct BoosterCommand
    {
        public readonly BoosterId Id;
        public readonly int Row;
        public readonly int Col;
        public readonly LineDirection Direction;

        public BoosterCommand(BoosterId id, int row, int col, LineDirection direction = LineDirection.Horizontal)
        {
            Id = id;
            Row = row;
            Col = col;
            Direction = direction;
        }
    }

    /// <summary>
    /// Canonical v1 booster costs, charge colors, and move-cost toggle.
    /// </summary>
    public static class BoosterConfig
    {
        /// <summary>
        /// v1 rule: firing a charged booster is free (does not spend a move).
        /// Toggle to true if future balance requires boosters to consume a move.
        /// </summary>
        public const bool FiringBoosterConsumesMove = false;

        public const int CrossCutCost = 6;
        public const int LineSweeperCost = 8;

        public const TokenColor Player1ChargeColor = TokenColor.Blue;
        public const TokenColor Player2ChargeColor = TokenColor.Red;

        public static int GetCost(BoosterId id)
        {
            switch (id)
            {
                case BoosterId.CrossCut:    return CrossCutCost;
                case BoosterId.LineSweeper: return LineSweeperCost;
                default:                    return 0;
            }
        }

        /// <summary>
        /// Each player charges their equipped booster from their own team color on their turn:
        /// Player 1 = Blue, Player 2 = Red.
        /// </summary>
        public static TokenColor GetChargeColorForPlayer(int playerIndex)
        {
            return playerIndex == 1 ? Player2ChargeColor : Player1ChargeColor;
        }
    }
}
