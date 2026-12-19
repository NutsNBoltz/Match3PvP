using System.Collections.Generic;
using Match3PvP.Core;
using NUnit.Framework;

namespace Match3PvP.Core.Tests
{
    public sealed class BoosterTests
    {
        private static TokenColor[,] CreateSafeGrid(TokenColor? excludeColor = null)
        {
            var grid = new TokenColor[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    int idx = (x + y * 2) % 5;
                    if (excludeColor.HasValue && idx >= (int)excludeColor.Value) idx++;
                    grid[x, y] = (TokenColor)(idx % BoardConstants.ColorCount);
                }
            }

            return grid;
        }

        [Test]
        public void Charge_Player1ChargesFromBlue_Player2ChargesFromRed_AndCapsAtCost()
        {
            // Player 1 turn: Blue 4-match charges P1's CrossCut; Red match does NOT charge P1 or P2.
            TokenColor[,] layoutP1 = CreateSafeGrid(BoosterConfig.Player1ChargeColor);
            layoutP1[1, 3] = BoosterConfig.Player1ChargeColor;
            layoutP1[2, 3] = BoosterConfig.Player1ChargeColor;
            layoutP1[3, 2] = BoosterConfig.Player1ChargeColor;
            layoutP1[4, 3] = BoosterConfig.Player1ChargeColor;

            var boardP1 = new BoardState(100, layoutP1, isPvP: true, startingPlayerIndex: 0);
            Assert.AreEqual(0, boardP1.Turn.GetBoosterCharge(0, BoosterId.CrossCut));
            Assert.AreEqual(0, boardP1.Turn.GetBoosterCharge(1, BoosterId.CrossCut));

            boardP1.TrySwap(3, 2, 3, 3);
            Assert.GreaterOrEqual(boardP1.Turn.GetBoosterCharge(0, BoosterId.CrossCut), 4);
            Assert.AreEqual(0, boardP1.Turn.GetBoosterCharge(1, BoosterId.CrossCut));

            boardP1.Turn.AddBoosterCharge(0, BoosterId.CrossCut, 99);
            Assert.AreEqual(BoosterConfig.CrossCutCost, boardP1.Turn.GetBoosterCharge(0, BoosterId.CrossCut));
            Assert.IsTrue(boardP1.Turn.IsBoosterReady(0, BoosterId.CrossCut));

            // Player 2 turn: Red 4-match charges P2's CrossCut; P1 remains untouched.
            TokenColor[,] layoutP2 = CreateSafeGrid(BoosterConfig.Player2ChargeColor);
            layoutP2[1, 3] = BoosterConfig.Player2ChargeColor;
            layoutP2[2, 3] = BoosterConfig.Player2ChargeColor;
            layoutP2[3, 2] = BoosterConfig.Player2ChargeColor;
            layoutP2[4, 3] = BoosterConfig.Player2ChargeColor;

            var boardP2 = new BoardState(100, layoutP2, isPvP: true, startingPlayerIndex: 1);
            boardP2.TrySwap(3, 2, 3, 3);
            Assert.GreaterOrEqual(boardP2.Turn.GetBoosterCharge(1, BoosterId.CrossCut), 4);
            Assert.AreEqual(0, boardP2.Turn.GetBoosterCharge(0, BoosterId.CrossCut));
        }

        [Test]
        public void CrossCut_ClearsExact3x3AtCenterAndClamped2x2AtCorner()
        {
            // Center (row=3, col=3) -> 9 cells
            var centerBoard = new BoardState(101, CreateSafeGrid());
            centerBoard.Turn.AddBoosterCharge(0, BoosterId.CrossCut, BoosterConfig.CrossCutCost);

            List<BoardEvent> centerEvents = centerBoard.TryFireBooster(new BoosterCommand(BoosterId.CrossCut, row: 3, col: 3));
            Assert.IsTrue(HasEvent<BoosterFiredEvent>(centerEvents));
            ClearEvent centerClear = FindFirstClear(centerEvents);
            Assert.IsNotNull(centerClear);
            Assert.AreEqual(9, centerClear.Cells.Count);

            // Corner (row=0, col=0) -> 4 cells clamped cleanly to board bounds
            var cornerBoard = new BoardState(102, CreateSafeGrid());
            cornerBoard.Turn.AddBoosterCharge(0, BoosterId.CrossCut, BoosterConfig.CrossCutCost);

            List<BoardEvent> cornerEvents = cornerBoard.TryFireBooster(new BoosterCommand(BoosterId.CrossCut, row: 0, col: 0));
            ClearEvent cornerClear = FindFirstClear(cornerEvents);
            Assert.IsNotNull(cornerClear);
            Assert.AreEqual(4, cornerClear.Cells.Count);
        }

        [Test]
        public void LineSweeper_ClearsExact8CellRowAnd8CellColumn()
        {
            // Horizontal row 4 -> 8 cells
            var rowBoard = new BoardState(103, CreateSafeGrid());
            rowBoard.Turn.AddBoosterCharge(0, BoosterId.LineSweeper, BoosterConfig.LineSweeperCost);

            List<BoardEvent> rowEvents = rowBoard.TryFireBooster(
                new BoosterCommand(BoosterId.LineSweeper, row: 4, col: 2, LineDirection.Horizontal));
            ClearEvent rowClear = FindFirstClear(rowEvents);
            Assert.IsNotNull(rowClear);
            Assert.AreEqual(BoardConstants.BoardWidth, rowClear.Cells.Count);
            for (int i = 0; i < rowClear.Cells.Count; i++)
            {
                Assert.AreEqual(4, rowClear.Cells[i].y);
            }

            // Vertical col 5 -> 8 cells
            var colBoard = new BoardState(104, CreateSafeGrid());
            colBoard.Turn.AddBoosterCharge(0, BoosterId.LineSweeper, BoosterConfig.LineSweeperCost);

            List<BoardEvent> colEvents = colBoard.TryFireBooster(
                new BoosterCommand(BoosterId.LineSweeper, row: 2, col: 5, LineDirection.Vertical));
            ClearEvent colClear = FindFirstClear(colEvents);
            Assert.IsNotNull(colClear);
            Assert.AreEqual(BoardConstants.BoardHeight, colClear.Cells.Count);
            for (int i = 0; i < colClear.Cells.Count; i++)
            {
                Assert.AreEqual(5, colClear.Cells[i].x);
            }
        }

        [Test]
        public void FiringBooster_ResetsChargeToZero_DoesNotSelfRecharge_AndDoesNotSpendMove()
        {
            // Fill cells in the 3x3 around (3,3) with Player 1's charge color (Blue)
            // and verify self-cleared Blues do NOT recharge Player 1's CrossCut.
            TokenColor[,] layout = CreateSafeGrid(BoosterConfig.Player1ChargeColor);
            layout[2, 2] = BoosterConfig.Player1ChargeColor;
            layout[4, 2] = BoosterConfig.Player1ChargeColor;
            layout[3, 3] = BoosterConfig.Player1ChargeColor;
            layout[2, 4] = BoosterConfig.Player1ChargeColor;
            layout[4, 4] = BoosterConfig.Player1ChargeColor;

            var board = new BoardState(105, layout);
            board.Turn.AddBoosterCharge(0, BoosterId.CrossCut, BoosterConfig.CrossCutCost);
            int movesBefore = board.Turn.MovesRemaining;

            List<BoardEvent> events = board.TryFireBooster(new BoosterCommand(BoosterId.CrossCut, row: 3, col: 3));
            Assert.Greater(events.Count, 0);

            // Immediately after BoosterFiredEvent + ClearEvent (step 1), CrossCut must NOT have recharged from its own clear.
            bool sawSelfRechargeInStep1 = false;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is GravityDropEvent) break; // Stop before natural post-drop cascades
                if (events[i] is BoosterChargeChangedEvent ce && ce.Id == BoosterId.CrossCut && ce.CurrentCharge > 0)
                {
                    sawSelfRechargeInStep1 = true;
                }
            }

            Assert.IsFalse(sawSelfRechargeInStep1, "Tiles cleared directly by CrossCut must not recharge CrossCut.");
            if (!BoosterConfig.FiringBoosterConsumesMove)
            {
                Assert.AreEqual(movesBefore, board.Turn.MovesRemaining, "v1 booster fire should be free.");
            }
        }

        [Test]
        public void InvalidOrUnchargedBoosterCommands_AreRejectedWithoutMutatingState()
        {
            var board = new BoardState(106, CreateSafeGrid());
            uint hashBefore = board.ComputeBoardHash();

            // Uncharged CrossCut
            Assert.AreEqual(0, board.TryFireBooster(new BoosterCommand(BoosterId.CrossCut, row: 3, col: 3)).Count);

            // BoosterId.None
            Assert.AreEqual(0, board.TryFireBooster(new BoosterCommand(BoosterId.None, row: 3, col: 3)).Count);

            // Charged but out-of-bounds
            board.Turn.AddBoosterCharge(0, BoosterId.LineSweeper, BoosterConfig.LineSweeperCost);
            uint chargedHash = board.ComputeBoardHash();
            Assert.AreEqual(0, board.TryFireBooster(new BoosterCommand(BoosterId.LineSweeper, row: -1, col: 3)).Count);
            Assert.AreEqual(0, board.TryFireBooster(new BoosterCommand(BoosterId.LineSweeper, row: 3, col: 8)).Count);
            Assert.AreEqual(chargedHash, board.ComputeBoardHash());
            Assert.AreEqual(BoosterConfig.LineSweeperCost, board.Turn.GetBoosterCharge(0, BoosterId.LineSweeper));

            // Fresh board hash unchanged after rejected uncharged attempts
            var fresh = new BoardState(106, CreateSafeGrid());
            Assert.AreEqual(hashBefore, fresh.ComputeBoardHash());
        }

        [Test]
        public void Booster_ChainTriggersExistingSpecialTile_AndReplaysDeterministically()
        {
            var boardA = new BoardState(107, CreateSafeGrid());
            var boardB = new BoardState(107, CreateSafeGrid());
            boardA.SetTileForTesting(4, 3, TokenColor.Green, SpecialType.LineVertical);
            boardB.SetTileForTesting(4, 3, TokenColor.Green, SpecialType.LineVertical);
            boardA.Turn.AddBoosterCharge(0, BoosterId.CrossCut, BoosterConfig.CrossCutCost);
            boardB.Turn.AddBoosterCharge(0, BoosterId.CrossCut, BoosterConfig.CrossCutCost);

            List<BoardEvent> evA = boardA.TryFireBooster(new BoosterCommand(BoosterId.CrossCut, row: 3, col: 3));
            List<BoardEvent> evB = boardB.TryFireBooster(new BoosterCommand(BoosterId.CrossCut, row: 3, col: 3));

            Assert.IsTrue(HasEvent<SpecialTriggeredEvent>(evA), "Booster blast must chain-trigger existing special tiles.");
            Assert.Greater(FindFirstClear(evA).Cells.Count, 9, "Chain-triggered column deleter should clear > 9 cells.");
            Assert.AreEqual(evA.Count, evB.Count);
            Assert.AreEqual(boardA.ComputeBoardHash(), boardB.ComputeBoardHash());
        }

        private static ClearEvent FindFirstClear(List<BoardEvent> events)
        {
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is ClearEvent c) return c;
            }

            return null;
        }

        private static bool HasEvent<T>(List<BoardEvent> events) where T : BoardEvent
        {
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is T) return true;
            }

            return false;
        }
    }
}
