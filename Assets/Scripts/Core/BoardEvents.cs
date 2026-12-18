using System.Collections.Generic;

namespace Match3PvP.Core
{
    /// <summary>
    /// Immutable base type for all ordered playback events emitted by Core/.
    /// </summary>
    public abstract class BoardEvent
    {
    }

    public sealed class SwapEvent : BoardEvent
    {
        public int X1 { get; }
        public int Y1 { get; }
        public int X2 { get; }
        public int Y2 { get; }

        public SwapEvent(int x1, int y1, int x2, int y2)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
        }
    }

    public sealed class InvalidSwapEvent : BoardEvent
    {
        public int X1 { get; }
        public int Y1 { get; }
        public int X2 { get; }
        public int Y2 { get; }

        public InvalidSwapEvent(int x1, int y1, int x2, int y2)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
        }
    }

    public sealed class ClearEvent : BoardEvent
    {
        public int CascadeStep { get; }
        public int PointsEarned { get; }
        public IReadOnlyList<(int x, int y)> Cells { get; }

        public ClearEvent(int cascadeStep, int pointsEarned, IReadOnlyList<(int x, int y)> cells)
        {
            CascadeStep = cascadeStep;
            PointsEarned = pointsEarned;
            Cells = cells;
        }
    }

    public sealed class GravityDropEvent : BoardEvent
    {
        public int CascadeStep { get; }
        public IReadOnlyList<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color)> Moves { get; }

        public GravityDropEvent(
            int cascadeStep,
            IReadOnlyList<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color)> moves)
        {
            CascadeStep = cascadeStep;
            Moves = moves;
        }
    }

    public sealed class BoardReshuffledEvent : BoardEvent
    {
        public IReadOnlyList<(int x, int y, int tileId, TokenColor color)> Tiles { get; }

        public BoardReshuffledEvent(IReadOnlyList<(int x, int y, int tileId, TokenColor color)> tiles)
        {
            Tiles = tiles;
        }
    }

    public sealed class TurnChangedEvent : BoardEvent
    {
        public int ActivePlayerIndex { get; }
        public int MovesRemaining { get; }
        public int P1Score { get; }
        public int P2Score { get; }
        public int CurrentRound { get; }
        public int TotalRounds { get; }

        public TurnChangedEvent(
            int activePlayerIndex,
            int movesRemaining,
            int p1Score,
            int p2Score,
            int currentRound = 1,
            int totalRounds = BoardConstants.RoundsPerMatch)
        {
            ActivePlayerIndex = activePlayerIndex;
            MovesRemaining = movesRemaining;
            P1Score = p1Score;
            P2Score = p2Score;
            CurrentRound = currentRound;
            TotalRounds = totalRounds;
        }
    }

    /// <summary>
    /// Emitted once after the final round's last move settles.
    /// WinnerPlayerIndex: 0 = Player 1, 1 = Player 2, -1 = Draw.
    /// </summary>
    public sealed class MatchEndedEvent : BoardEvent
    {
        public int WinnerPlayerIndex { get; }
        public int P1Score { get; }
        public int P2Score { get; }

        public MatchEndedEvent(int winnerPlayerIndex, int p1Score, int p2Score)
        {
            WinnerPlayerIndex = winnerPlayerIndex;
            P1Score = p1Score;
            P2Score = p2Score;
        }
    }
}
