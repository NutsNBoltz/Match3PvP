namespace Match3PvP.Core
{
    /// <summary>
    /// Canonical owner of turn index, moves remaining (5/turn), and player scores.
    /// </summary>
    public sealed class TurnState
    {
        public int ActivePlayerIndex { get; private set; }
        public int MovesRemaining { get; private set; }
        public int P1Score { get; private set; }
        public int P2Score { get; private set; }

        public TurnState(int startingPlayerIndex = 0)
        {
            ActivePlayerIndex = startingPlayerIndex == 1 ? 1 : 0;
            MovesRemaining = BoardConstants.MovesPerTurn;
            P1Score = 0;
            P2Score = 0;
        }

        /// <summary>
        /// Credits points to the currently active player.
        /// </summary>
        public void AddScore(int points)
        {
            if (points <= 0)
            {
                return;
            }

            if (ActivePlayerIndex == 0)
            {
                P1Score += points;
            }
            else
            {
                P2Score += points;
            }
        }

        /// <summary>
        /// Decrements MovesRemaining on a valid swap; toggles active player and resets to 5 when 0.
        /// </summary>
        public void ConsumeMove()
        {
            MovesRemaining--;
            if (MovesRemaining <= 0)
            {
                ActivePlayerIndex = ActivePlayerIndex == 0 ? 1 : 0;
                MovesRemaining = BoardConstants.MovesPerTurn;
            }
        }
    }
}
