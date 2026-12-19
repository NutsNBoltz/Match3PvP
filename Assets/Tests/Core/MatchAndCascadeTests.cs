using System.Collections.Generic;
using Match3PvP.Core;
using NUnit.Framework;

namespace Match3PvP.Core.Tests
{
    public sealed class MatchAndCascadeTests
    {
        private static TokenColor[,] CreateSafeBaseGrid(TokenColor? excludeColor = null)
        {
            // Repeating staggered pattern with zero initial matches; optionally excludes one color for clean test setups.
            var grid = new TokenColor[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    int idx = (x + y * 2) % 5;
                    if (excludeColor.HasValue && idx >= (int)excludeColor.Value)
                    {
                        idx++;
                    }

                    grid[x, y] = (TokenColor)(idx % BoardConstants.ColorCount);
                }
            }

            return grid;
        }

        [Test]
        public void TrySwap_OutOfBoundsOrNonAdjacent_ReturnsEmptyAndDoesNotMutate()
        {
            var board = new BoardState(101, isPvP: true);
            uint beforeHash = board.ComputeBoardHash();

            Assert.AreEqual(0, board.TrySwap(-1, 0, 0, 0).Count);
            Assert.AreEqual(0, board.TrySwap(0, 0, 8, 0).Count);
            Assert.AreEqual(0, board.TrySwap(0, 0, 1, 1).Count);
            Assert.AreEqual(0, board.TrySwap(0, 0, 2, 0).Count);

            Assert.AreEqual(beforeHash, board.ComputeBoardHash());
            Assert.AreEqual(BoardConstants.MovesPerTurn, board.Turn.MovesRemaining);
        }

        [Test]
        public void TrySwap_InvalidAdjacentSwap_EmitsInvalidSwapAndPreservesState()
        {
            TokenColor[,] layout = CreateSafeBaseGrid();
            var board = new BoardState(202, layout, isPvP: true);
            uint beforeHash = board.ComputeBoardHash();

            List<BoardEvent> events = board.TrySwap(0, 0, 1, 0);

            Assert.AreEqual(1, events.Count);
            Assert.IsInstanceOf<InvalidSwapEvent>(events[0]);
            Assert.AreEqual(beforeHash, board.ComputeBoardHash());
            Assert.AreEqual(BoardConstants.MovesPerTurn, board.Turn.MovesRemaining);
        }

        [Test]
        public void MatchDetector_ClassifiesLine3_Line4_Line5Plus_AndLOrTShapes()
        {
            // 1. Straight 4-match horizontal
            TokenColor[,] layout4 = CreateSafeBaseGrid(TokenColor.Red);
            layout4[1, 2] = TokenColor.Red;
            layout4[2, 2] = TokenColor.Red;
            layout4[3, 2] = TokenColor.Red;
            layout4[4, 2] = TokenColor.Red;
            var board4 = new BoardState(1, layout4);
            List<MatchGroup> groups4 = MatchDetector.FindMatchGroups(board4.CreateSnapshot());
            Assert.AreEqual(1, groups4.Count);
            Assert.AreEqual(MatchShape.Line4, groups4[0].Shape);
            Assert.AreEqual(4, groups4[0].Cells.Count);

            // 2. Straight 5-match vertical
            TokenColor[,] layout5 = CreateSafeBaseGrid(TokenColor.Blue);
            for (int y = 1; y <= 5; y++) layout5[3, y] = TokenColor.Blue;
            var board5 = new BoardState(2, layout5);
            List<MatchGroup> groups5 = MatchDetector.FindMatchGroups(board5.CreateSnapshot());
            Assert.AreEqual(1, groups5.Count);
            Assert.AreEqual(MatchShape.Line5Plus, groups5[0].Shape);
            Assert.AreEqual(5, groups5[0].Cells.Count);

            // 3. L-shape (3 horizontal + 3 vertical sharing corner (2,2) -> 5 unique cells)
            TokenColor[,] layoutL = CreateSafeBaseGrid(TokenColor.Green);
            layoutL[2, 2] = TokenColor.Green;
            layoutL[3, 2] = TokenColor.Green;
            layoutL[4, 2] = TokenColor.Green;
            layoutL[2, 3] = TokenColor.Green;
            layoutL[2, 4] = TokenColor.Green;
            var boardL = new BoardState(3, layoutL);
            List<MatchGroup> groupsL = MatchDetector.FindMatchGroups(boardL.CreateSnapshot());
            Assert.AreEqual(1, groupsL.Count);
            Assert.AreEqual(MatchShape.LOrTShape, groupsL[0].Shape);
            Assert.AreEqual(5, groupsL[0].Cells.Count);

            // 4. 3-bar T-shape (xxx / oxo / oxo) -> Bomb (LOrTShape)
            TokenColor[,] layoutT = CreateSafeBaseGrid(TokenColor.Yellow);
            layoutT[2, 4] = TokenColor.Yellow;
            layoutT[3, 4] = TokenColor.Yellow;
            layoutT[4, 4] = TokenColor.Yellow;
            layoutT[3, 3] = TokenColor.Yellow;
            layoutT[3, 2] = TokenColor.Yellow;
            var boardT = new BoardState(4, layoutT);
            List<MatchGroup> groupsT = MatchDetector.FindMatchGroups(boardT.CreateSnapshot());
            Assert.AreEqual(1, groupsT.Count);
            Assert.AreEqual(MatchShape.LOrTShape, groupsT[0].Shape);
            Assert.AreEqual(5, groupsT[0].Cells.Count);

            // 5. Cross (oxo / xxx / oxo) -> Bomb (LOrTShape)
            TokenColor[,] layoutCross = CreateSafeBaseGrid(TokenColor.Purple);
            layoutCross[2, 3] = TokenColor.Purple;
            layoutCross[3, 3] = TokenColor.Purple;
            layoutCross[4, 3] = TokenColor.Purple;
            layoutCross[3, 2] = TokenColor.Purple;
            layoutCross[3, 4] = TokenColor.Purple;
            var boardCross = new BoardState(6, layoutCross);
            List<MatchGroup> groupsCross = MatchDetector.FindMatchGroups(boardCross.CreateSnapshot());
            Assert.AreEqual(1, groupsCross.Count);
            Assert.AreEqual(MatchShape.LOrTShape, groupsCross[0].Shape);
            Assert.AreEqual(5, groupsCross[0].Cells.Count);

            // 6. 5-bar T-shape (xxxxx / ooxoo / ooxoo) -> Bolt (Line5Plus)
            TokenColor[,] layoutBigT = CreateSafeBaseGrid(TokenColor.Red);
            for (int x = 1; x <= 5; x++) layoutBigT[x, 4] = TokenColor.Red;
            layoutBigT[3, 3] = TokenColor.Red;
            layoutBigT[3, 2] = TokenColor.Red;
            var boardBigT = new BoardState(7, layoutBigT);
            List<MatchGroup> groupsBigT = MatchDetector.FindMatchGroups(boardBigT.CreateSnapshot());
            Assert.AreEqual(1, groupsBigT.Count);
            Assert.AreEqual(MatchShape.Line5Plus, groupsBigT[0].Shape);
            Assert.AreEqual(7, groupsBigT[0].Cells.Count);

            // 5. 3x2 solid block -> NOT a 5-match, NOT a special (Line3)
            TokenColor[,] layout3x2 = CreateSafeBaseGrid(TokenColor.Orange);
            for (int x = 2; x <= 4; x++)
            {
                layout3x2[x, 2] = TokenColor.Orange;
                layout3x2[x, 3] = TokenColor.Orange;
            }
            var board3x2 = new BoardState(5, layout3x2);
            List<MatchGroup> groups3x2 = MatchDetector.FindMatchGroups(board3x2.CreateSnapshot());
            Assert.AreEqual(1, groups3x2.Count);
            Assert.AreEqual(MatchShape.Line3, groups3x2[0].Shape);
            Assert.AreEqual(6, groups3x2[0].Cells.Count);
        }

        [Test]
        public void TrySwap_LShapeMatch_DeduplicatesScoreAndPreservesTileIdsOnGravity()
        {
            TokenColor[,] layout = CreateSafeBaseGrid(TokenColor.Purple);
            // Set up swap (2, 2) <-> (2, 1) to form a 5-cell L-shape of Purple at (2,2),(3,2),(4,2),(2,3),(2,4)
            layout[2, 1] = TokenColor.Purple;
            layout[2, 2] = TokenColor.Orange;
            layout[3, 2] = TokenColor.Purple;
            layout[4, 2] = TokenColor.Purple;
            layout[2, 3] = TokenColor.Purple;
            layout[2, 4] = TokenColor.Purple;

            var board = new BoardState(777, layout, isPvP: true);
            int survivingAboveId = board.GetTile(2, 5).TileId;

            List<BoardEvent> events = board.TrySwap(2, 1, 2, 2);

            Assert.IsInstanceOf<SwapEvent>(events[0]);
            var firstClear = events[1] as ClearEvent;
            Assert.IsNotNull(firstClear);
            Assert.AreEqual(1, firstClear.CascadeStep);
            Assert.AreEqual(5, firstClear.Cells.Count);
            Assert.AreEqual(5 * BoardConstants.BasePointsPerTile, firstClear.PointsEarned);

            var firstDrop = events[2] as GravityDropEvent;
            Assert.IsNotNull(firstDrop);

            bool foundSurvivingTileDrop = false;
            for (int i = 0; i < firstDrop.Moves.Count; i++)
            {
                var m = firstDrop.Moves[i];
                if (m.tileId == survivingAboveId)
                {
                    foundSurvivingTileDrop = true;
                    Assert.AreEqual(2, m.fromX);
                    Assert.AreEqual(5, m.fromY);
                    Assert.AreEqual(2, m.toX);
                    Assert.AreEqual(2, m.toY);
                }
            }

            Assert.IsTrue(foundSurvivingTileDrop, "Surviving tile above L-shape should retain its TileId during gravity drop.");
            Assert.IsInstanceOf<TurnChangedEvent>(events[events.Count - 1]);
            // L-shape forges a Bomb, refunding +1 move back (capped at full 5 moves).
            Assert.AreEqual(BoardConstants.MovesPerTurn, board.Turn.MovesRemaining);
        }

        [Test]
        public void TrySwap_FiveValidMoves_SwitchesActivePlayerAndResetsMoves()
        {
            var board = new BoardState(555, isPvP: true, startingPlayerIndex: 0);
            int validSwapsDone = 0;

            while (validSwapsDone < BoardConstants.MovesPerTurn)
            {
                bool found = FindAndExecuteFirstLegalSwap(board);
                Assert.IsTrue(found, "Board should always have a legal swap.");
                validSwapsDone++;
            }

            Assert.AreEqual(1, board.Turn.ActivePlayerIndex);
            Assert.AreEqual(BoardConstants.MovesPerTurn, board.Turn.MovesRemaining);
            Assert.AreEqual(1, board.Turn.CurrentRound);
            Assert.IsFalse(board.Turn.IsMatchOver);
            Assert.Greater(board.Turn.P1Score, 0);
            Assert.AreEqual(0, board.Turn.P2Score);
        }

        [Test]
        public void TrySwap_ThreeFullRounds_EmitsMatchEndedWithHighestScoreWinnerAndBlocksFurtherMoves()
        {
            var board = new BoardState(202612, isPvP: true, startingPlayerIndex: 0);
            int totalMovesInMatch = BoardConstants.RoundsPerMatch * 2 * BoardConstants.MovesPerTurn; // 30 moves
            MatchEndedEvent endedEvent = null;

            for (int move = 1; move <= totalMovesInMatch; move++)
            {
                (int x1, int y1, int x2, int y2) = FindFirstLegalSwapCoords(board);
                Assert.GreaterOrEqual(x1, 0, $"Move {move} had no legal swap.");

                List<BoardEvent> events = board.TrySwap(x1, y1, x2, y2);
                Assert.Greater(events.Count, 0);

                if (move < totalMovesInMatch)
                {
                    Assert.IsFalse(board.Turn.IsMatchOver, $"Match ended early on move {move}.");
                }
                else
                {
                    Assert.IsTrue(board.Turn.IsMatchOver, "Match should end on move 30.");
                    endedEvent = events[events.Count - 1] as MatchEndedEvent;
                }
            }

            Assert.IsNotNull(endedEvent, "Final move must emit MatchEndedEvent.");
            int expectedWinner = board.Turn.P1Score > board.Turn.P2Score ? 0
                : (board.Turn.P2Score > board.Turn.P1Score ? 1 : -1);
            Assert.AreEqual(expectedWinner, endedEvent.WinnerPlayerIndex);
            Assert.AreEqual(board.Turn.P1Score, endedEvent.P1Score);
            Assert.AreEqual(board.Turn.P2Score, endedEvent.P2Score);

            // 31st move must be rejected cleanly with zero events.
            (int nx1, int ny1, int nx2, int ny2) = FindFirstLegalSwapCoords(board);
            Assert.AreEqual(0, board.TrySwap(nx1, ny1, nx2, ny2).Count);
        }

        [Test]
        public void DeterministicReplay_SameSeedAndSwaps_ProducesIdenticalStreamsAndFinalHash()
        {
            var boardA = new BoardState(202612, isPvP: true);
            var boardB = new BoardState(202612, isPvP: true);

            for (int move = 0; move < 25; move++)
            {
                (int x1, int y1, int x2, int y2) = FindFirstLegalSwapCoords(boardA);
                List<BoardEvent> eventsA = boardA.TrySwap(x1, y1, x2, y2);
                List<BoardEvent> eventsB = boardB.TrySwap(x1, y1, x2, y2);

                Assert.AreEqual(eventsA.Count, eventsB.Count, $"Event count diverged on move {move}.");
                for (int i = 0; i < eventsA.Count; i++)
                {
                    Assert.AreEqual(eventsA[i].GetType(), eventsB[i].GetType(), $"Event {i} type diverged on move {move}.");
                }

                Assert.AreEqual(boardA.ComputeBoardHash(), boardB.ComputeBoardHash(), $"Board hash diverged on move {move}.");
            }
        }

        private static bool FindAndExecuteFirstLegalSwap(BoardState board)
        {
            (int x1, int y1, int x2, int y2) = FindFirstLegalSwapCoords(board);
            if (x1 < 0)
            {
                return false;
            }

            List<BoardEvent> events = board.TrySwap(x1, y1, x2, y2);
            return events.Count > 0 && events[0] is SwapEvent;
        }

        private static (int x1, int y1, int x2, int y2) FindFirstLegalSwapCoords(BoardState board)
        {
            TileData[,] snap = board.CreateSnapshot();
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    if (x + 1 < BoardConstants.BoardWidth && TestSwapCreatesMatch(snap, x, y, x + 1, y))
                    {
                        return (x, y, x + 1, y);
                    }

                    if (y + 1 < BoardConstants.BoardHeight && TestSwapCreatesMatch(snap, x, y, x, y + 1))
                    {
                        return (x, y, x, y + 1);
                    }
                }
            }

            return (-1, -1, -1, -1);
        }

        private static bool TestSwapCreatesMatch(TileData[,] grid, int x1, int y1, int x2, int y2)
        {
            TileData tmp = grid[x1, y1];
            grid[x1, y1] = grid[x2, y2];
            grid[x2, y2] = tmp;

            bool hasMatch = MatchDetector.FindMatchGroups(grid).Count > 0;

            grid[x2, y2] = grid[x1, y1];
            grid[x1, y1] = tmp;
            return hasMatch;
        }
    }
}
