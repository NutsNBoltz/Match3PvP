using System.Collections.Generic;
using Match3PvP.Core;
using NUnit.Framework;

namespace Match3PvP.Core.Tests
{
    public sealed class SpecialPieceTests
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
        public void Forging_Horizontal4_Vertical4_LShape_AndStraight5_EmitExpectedSpecialTypes()
        {
            // Horizontal 4 -> LineHorizontal
            TokenColor[,] h4 = CreateSafeGrid(TokenColor.Red);
            h4[1, 3] = TokenColor.Red;
            h4[2, 3] = TokenColor.Red;
            h4[3, 2] = TokenColor.Red;
            h4[4, 3] = TokenColor.Red;
            var bH4 = new BoardState(11, h4);
            SpecialForgedEvent fH4 = FindFirstForged(bH4.TrySwap(3, 2, 3, 3));
            Assert.IsNotNull(fH4);
            Assert.AreEqual(SpecialType.LineHorizontal, fH4.Special);
            Assert.AreEqual(TokenColor.Red, fH4.Color);

            // Vertical 4 -> LineVertical
            TokenColor[,] v4 = CreateSafeGrid(TokenColor.Blue);
            v4[2, 1] = TokenColor.Blue;
            v4[2, 2] = TokenColor.Blue;
            v4[3, 3] = TokenColor.Blue;
            v4[2, 4] = TokenColor.Blue;
            var bV4 = new BoardState(12, v4);
            SpecialForgedEvent fV4 = FindFirstForged(bV4.TrySwap(3, 3, 2, 3));
            Assert.IsNotNull(fV4);
            Assert.AreEqual(SpecialType.LineVertical, fV4.Special);
            Assert.AreEqual(TokenColor.Blue, fV4.Color);

            // L-shape -> Bomb
            TokenColor[,] l5 = CreateSafeGrid(TokenColor.Green);
            l5[2, 1] = TokenColor.Green;
            l5[3, 2] = TokenColor.Green;
            l5[4, 2] = TokenColor.Green;
            l5[2, 3] = TokenColor.Green;
            l5[2, 4] = TokenColor.Green;
            var bL5 = new BoardState(13, l5);
            SpecialForgedEvent fL5 = FindFirstForged(bL5.TrySwap(2, 1, 2, 2));
            Assert.IsNotNull(fL5);
            Assert.AreEqual(SpecialType.Bomb, fL5.Special);
            Assert.AreEqual(TokenColor.Green, fL5.Color);

            // Straight 5 -> Bolt
            TokenColor[,] s5 = CreateSafeGrid(TokenColor.Yellow);
            s5[1, 4] = TokenColor.Yellow;
            s5[2, 4] = TokenColor.Yellow;
            s5[3, 3] = TokenColor.Yellow;
            s5[4, 4] = TokenColor.Yellow;
            s5[5, 4] = TokenColor.Yellow;
            var bS5 = new BoardState(14, s5);
            SpecialForgedEvent fS5 = FindFirstForged(bS5.TrySwap(3, 3, 3, 4));
            Assert.IsNotNull(fS5);
            Assert.AreEqual(SpecialType.Bolt, fS5.Special);
            Assert.AreEqual(TokenColor.Yellow, fS5.Color);
        }

        [Test]
        public void SoloSpecial_SwappedWithNonMatchingNormalTile_IsInvalidSwap()
        {
            var board = new BoardState(20, CreateSafeGrid());
            board.SetTileForTesting(3, 3, TokenColor.Red, SpecialType.Bomb);

            List<BoardEvent> events = board.TrySwap(3, 3, 4, 3);
            Assert.AreEqual(1, events.Count);
            Assert.IsInstanceOf<InvalidSwapEvent>(events[0]);
        }

        [Test]
        public void AdjacentSpecialCombos_StackExactRequestedEffects()
        {
            // 1. Bomb + Bomb -> 4x4 (16 cells)
            var bb = new BoardState(31, CreateSafeGrid());
            bb.SetTileForTesting(3, 3, TokenColor.Red, SpecialType.Bomb);
            bb.SetTileForTesting(4, 3, TokenColor.Blue, SpecialType.Bomb);
            ClearEvent bbClear = FindFirstClear(bb.TrySwap(3, 3, 4, 3));
            Assert.AreEqual(16, bbClear.Cells.Count);

            // 2. Bolt + Bolt -> 2 combined bolts + 24 random = 26 cells
            var tt = new BoardState(32, CreateSafeGrid());
            tt.SetTileForTesting(3, 3, TokenColor.Red, SpecialType.Bolt);
            tt.SetTileForTesting(4, 3, TokenColor.Blue, SpecialType.Bolt);
            ClearEvent ttClear = FindFirstClear(tt.TrySwap(3, 3, 4, 3));
            Assert.AreEqual(26, ttClear.Cells.Count);

            // 3. Row + Row (horizontal swap on row 3) -> only 1 row (8 cells)
            var rr = new BoardState(33, CreateSafeGrid());
            rr.SetTileForTesting(3, 3, TokenColor.Red, SpecialType.LineHorizontal);
            rr.SetTileForTesting(4, 3, TokenColor.Blue, SpecialType.LineHorizontal);
            ClearEvent rrClear = FindFirstClear(rr.TrySwap(3, 3, 4, 3));
            Assert.AreEqual(8, rrClear.Cells.Count);

            // 4. Col + Col (vertical swap on col 3) -> only 1 col (8 cells)
            var cc = new BoardState(34, CreateSafeGrid());
            cc.SetTileForTesting(3, 3, TokenColor.Red, SpecialType.LineVertical);
            cc.SetTileForTesting(3, 4, TokenColor.Blue, SpecialType.LineVertical);
            ClearEvent ccClear = FindFirstClear(cc.TrySwap(3, 3, 3, 4));
            Assert.AreEqual(8, ccClear.Cells.Count);

            // 5. Row + Col -> both row AND col (8 + 8 - 1 = 15 cells)
            var rc = new BoardState(35, CreateSafeGrid());
            rc.SetTileForTesting(3, 3, TokenColor.Red, SpecialType.LineHorizontal);
            rc.SetTileForTesting(4, 3, TokenColor.Blue, SpecialType.LineVertical);
            List<BoardEvent> rcEvents = rc.TrySwap(3, 3, 4, 3);
            Assert.IsInstanceOf<SpecialCombineEvent>(rcEvents[0]);
            ClearEvent rcClear = FindFirstClear(rcEvents);
            Assert.AreEqual(15, rcClear.Cells.Count);
        }

        [Test]
        public void BonusMove_ForgingSpecialsRefundsAtMostOneMoveAndNeverExceedsFive()
        {
            // Set up a single swap that forges TWO specials simultaneously (two 4-matches):
            // Swapping (3,2)=Red with (3,3)=Blue completes a Red horiz-4 on row 3 AND a Blue horiz-4 on row 2.
            TokenColor[,] layout = CreateSafeGrid();
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    layout[x, y] = (TokenColor)((x + y * 2) % 4 + 2); // Green, Yellow, Purple, Orange only
                }
            }

            layout[1, 3] = TokenColor.Red;
            layout[2, 3] = TokenColor.Red;
            layout[3, 2] = TokenColor.Red;
            layout[4, 3] = TokenColor.Red;

            layout[1, 2] = TokenColor.Blue;
            layout[2, 2] = TokenColor.Blue;
            layout[3, 3] = TokenColor.Blue;
            layout[4, 2] = TokenColor.Blue;

            var board = new BoardState(40, layout);
            // Burn 1 move so player has 2 moves left (< 3 full slots).
            board.Turn.ConsumeMove();
            Assert.AreEqual(BoardConstants.MovesPerTurn - 1, board.Turn.MovesRemaining);

            List<BoardEvent> events = board.TrySwap(3, 2, 3, 3);

            int forgedCount = 0;
            bool sawBonusEvent = false;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is SpecialForgedEvent) forgedCount++;
                if (events[i] is BonusMoveGrantedEvent) sawBonusEvent = true;
            }

            Assert.GreaterOrEqual(forgedCount, 2, "Swap should forge at least 2 specials in one move.");
            Assert.IsTrue(sawBonusEvent, "Forging specials should emit BonusMoveGrantedEvent.");
            // Spent 1 move (2 -> 1) and refunded AT MOST 1 move (1 -> 2), NOT +2!
            Assert.AreEqual(BoardConstants.MovesPerTurn - 1, board.Turn.MovesRemaining);
        }

        private static SpecialForgedEvent FindFirstForged(List<BoardEvent> events)
        {
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is SpecialForgedEvent f) return f;
            }

            return null;
        }

        private static ClearEvent FindFirstClear(List<BoardEvent> events)
        {
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i] is ClearEvent c) return c;
            }

            return null;
        }
    }
}
