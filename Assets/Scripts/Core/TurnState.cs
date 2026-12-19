namespace Match3PvP.Core
{
    /// <summary>
    /// Canonical owner of turn index, moves remaining (5/turn), round progression (3 rounds),
    /// player scores, and match completion state.
    /// </summary>
    public sealed class TurnState
    {
        private const int PlayerCount = 2;
        private const int BoosterSlotCount = 3; // Indexed by (int)BoosterId: None=0, CrossCut=1, LineSweeper=2

        private readonly int[,] _boosterCharges = new int[PlayerCount, BoosterSlotCount];
        private readonly BoosterId[] _equippedBoosters = { BoosterId.CrossCut, BoosterId.CrossCut };
        private int _turnsCompletedInRound;

        public int ActivePlayerIndex { get; private set; }
        public int MovesRemaining { get; private set; }
        public int CurrentRound { get; private set; }
        public int TotalRounds { get; }
        public int P1Score { get; private set; }
        public int P2Score { get; private set; }
        public bool IsMatchOver { get; private set; }

        /// <summary>
        /// 0 = Player 1 wins, 1 = Player 2 wins, -1 = Draw (or match still in progress).
        /// </summary>
        public int WinnerPlayerIndex { get; private set; } = -1;

        public TurnState(int startingPlayerIndex = 0, int totalRounds = BoardConstants.RoundsPerMatch)
        {
            ActivePlayerIndex = startingPlayerIndex == 1 ? 1 : 0;
            TotalRounds = totalRounds > 0 ? totalRounds : BoardConstants.RoundsPerMatch;
            CurrentRound = 1;
            MovesRemaining = BoardConstants.MovesPerTurn;
            P1Score = 0;
            P2Score = 0;
            IsMatchOver = false;
            WinnerPlayerIndex = -1;
            _turnsCompletedInRound = 0;
        }

        /// <summary>
        /// Credits points to the currently active player.
        /// </summary>
        public void AddScore(int points)
        {
            if (points <= 0 || IsMatchOver)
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
        /// Returns the booster currently equipped by the given player (v1: CrossCut for both players).
        /// </summary>
        public BoosterId GetEquippedBooster(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= PlayerCount)
            {
                return BoosterId.None;
            }

            return _equippedBoosters[playerIndex];
        }

        /// <summary>
        /// Sets a player's equipped booster (used by future loadout selection and unit tests).
        /// </summary>
        public void SetEquippedBooster(int playerIndex, BoosterId id)
        {
            if (playerIndex < 0 || playerIndex >= PlayerCount)
            {
                return;
            }

            _equippedBoosters[playerIndex] = id;
        }

        /// <summary>
        /// Returns the current integer charge for the given player and booster.
        /// </summary>
        public int GetBoosterCharge(int playerIndex, BoosterId id)
        {
            if (playerIndex < 0 || playerIndex >= PlayerCount || id == BoosterId.None)
            {
                return 0;
            }

            return _boosterCharges[playerIndex, (int)id];
        }

        /// <summary>
        /// Returns true when the player's booster charge has reached its cost.
        /// </summary>
        public bool IsBoosterReady(int playerIndex, BoosterId id)
        {
            int cost = BoosterConfig.GetCost(id);
            return cost > 0 && GetBoosterCharge(playerIndex, id) >= cost;
        }

        /// <summary>
        /// Adds charge clamped to [0, cost]. Returns true if charge actually changed.
        /// </summary>
        public bool AddBoosterCharge(int playerIndex, BoosterId id, int amount)
        {
            if (amount <= 0 || playerIndex < 0 || playerIndex >= PlayerCount || id == BoosterId.None)
            {
                return false;
            }

            int cost = BoosterConfig.GetCost(id);
            int idx = (int)id;
            int prev = _boosterCharges[playerIndex, idx];
            int next = prev + amount;
            if (next > cost)
            {
                next = cost;
            }

            if (next == prev)
            {
                return false;
            }

            _boosterCharges[playerIndex, idx] = next;
            return true;
        }

        /// <summary>
        /// Resets the player's booster charge to 0 when fired.
        /// </summary>
        public void ResetBoosterCharge(int playerIndex, BoosterId id)
        {
            if (playerIndex < 0 || playerIndex >= PlayerCount || id == BoosterId.None)
            {
                return;
            }

            _boosterCharges[playerIndex, (int)id] = 0;
        }

        /// <summary>
        /// Decrements MovesRemaining on a valid swap. If grantBonusMove is true (at least one special
        /// piece was forged during this move or its cascades), refunds at most 1 move back up to
        /// MovesPerTurn (never exceeding full slots). Toggles active player and advances rounds when 0.
        /// </summary>
        public bool ConsumeMove(bool grantBonusMove = false)
        {
            if (IsMatchOver)
            {
                return false;
            }

            MovesRemaining--;

            bool refunded = false;
            if (grantBonusMove && MovesRemaining < BoardConstants.MovesPerTurn)
            {
                MovesRemaining++;
                refunded = true;
            }

            if (MovesRemaining > 0)
            {
                return refunded;
            }

            AdvanceTurnOrEndMatch();
            return false;
        }

        /// <summary>
        /// Ends the active player's turn immediately when the 30s turn clock expires.
        /// </summary>
        public void ForceEndTurn()
        {
            if (IsMatchOver)
            {
                return;
            }

            MovesRemaining = 0;
            AdvanceTurnOrEndMatch();
        }

        private void AdvanceTurnOrEndMatch()
        {
            _turnsCompletedInRound++;
            if (_turnsCompletedInRound >= 2)
            {
                _turnsCompletedInRound = 0;
                if (CurrentRound >= TotalRounds)
                {
                    IsMatchOver = true;
                    MovesRemaining = 0;
                    WinnerPlayerIndex = P1Score > P2Score ? 0 : (P2Score > P1Score ? 1 : -1);
                    return;
                }

                CurrentRound++;
            }

            ActivePlayerIndex = ActivePlayerIndex == 0 ? 1 : 0;
            MovesRemaining = BoardConstants.MovesPerTurn;
        }
    }
}
