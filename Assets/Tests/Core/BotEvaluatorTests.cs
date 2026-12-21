using System;
using Match3PvP.Core;
using NUnit.Framework;

namespace Match3PvP.Tests.Core
{
    public sealed class BotEvaluatorTests
    {
        [Test]
        public void Bot_PrioritizesRedChargeColor_WhenBoosterNotReady()
        {
            // Construct an 8x8 board with two clear 3-matches:
            // - A Red 3-match at (0,0)-(2,0) via swapping (2,0) & (2,1)
            // - A Green 3-match at (5,5)-(7,5) via swapping (7,5) & (7,6)
            TokenColor[,] layout = BuildNoMatchBackdrop();

            // Red match opportunity (Player 2's booster charge color!)
            layout[0, 0] = TokenColor.Red;
            layout[1, 0] = TokenColor.Red;
            layout[2, 1] = TokenColor.Red;

            // Green match opportunity (neutral color for P2)
            layout[5, 5] = TokenColor.Green;
            layout[6, 5] = TokenColor.Green;
            layout[7, 6] = TokenColor.Green;

            var board = new BoardState(seed: 101, initialColors: layout, isPvP: true, startingPlayerIndex: 1);
            var sharpProfile = BotSkillProfile.FromTrophies(2200, adaptiveSkillMatching: false);

            BotDecision decision = BotEvaluator.ChooseAction(board, botPlayerIndex: 1, sharpProfile, new Random(7));

            Assert.AreEqual(BotActionType.Swap, decision.ActionType);
            bool pickedRedSwap = (decision.X1 == 2 && decision.Y1 == 0 && decision.X2 == 2 && decision.Y2 == 1)
                || (decision.X1 == 2 && decision.Y1 == 1 && decision.X2 == 2 && decision.Y2 == 0);
            Assert.IsTrue(pickedRedSwap, $"Expected bot to prioritize Red booster-charging swap, got ({decision.X1},{decision.Y1})<->({decision.X2},{decision.Y2}).");
        }

        [Test]
        public void Bot_FiresCrossCutBooster_WhenCharged_AndTargetsSpecialPiece()
        {
            TokenColor[,] layout = BuildNoMatchBackdrop();
            var board = new BoardState(seed: 202, initialColors: layout, isPvP: true, startingPlayerIndex: 1);

            // Place a Bolt special at (4,4) so CrossCut centered around (4,4) gets massive chain value.
            board.SetTileForTesting(4, 4, TokenColor.Yellow, SpecialType.Bolt);

            // Charge Player 2's Red CrossCut booster to full (6/6).
            board.Turn.AddBoosterCharge(playerIndex: 1, BoosterId.CrossCut, BoosterConfig.CrossCutCost);
            Assert.IsTrue(board.Turn.IsBoosterReady(1, BoosterId.CrossCut));

            var sharpProfile = BotSkillProfile.FromTrophies(2200, adaptiveSkillMatching: false);
            BotDecision decision = BotEvaluator.ChooseAction(board, botPlayerIndex: 1, sharpProfile, new Random(42));

            Assert.AreEqual(BotActionType.FireBooster, decision.ActionType);
            Assert.AreEqual(BoosterId.CrossCut, decision.Booster.Id);

            // Verify the 3x3 footprint actually hits (4,4)!
            Assert.LessOrEqual(Math.Abs(decision.Booster.Col - 4), 1);
            Assert.LessOrEqual(Math.Abs(decision.Booster.Row - 4), 1);

            // Verify BoardState accepts and executes the bot's booster command cleanly.
            var events = board.TryFireBooster(decision.Booster);
            Assert.IsTrue(events.Count > 0);
            Assert.AreEqual(0, board.Turn.GetBoosterCharge(1, BoosterId.CrossCut));
        }

        [Test]
        public void Bot_AlwaysProducesLegalMove_AndIsDeterministic()
        {
            var boardA = new BoardState(seed: 999, isPvP: true, startingPlayerIndex: 1);
            var boardB = new BoardState(seed: 999, isPvP: true, startingPlayerIndex: 1);
            var profile = BotSkillProfile.DefaultCompetitive;

            BotDecision decA = BotEvaluator.ChooseAction(boardA, 1, profile, new Random(555));
            BotDecision decB = BotEvaluator.ChooseAction(boardB, 1, profile, new Random(555));

            Assert.AreEqual(decA.ActionType, decB.ActionType);
            Assert.AreEqual(decA.X1, decB.X1);
            Assert.AreEqual(decA.Y1, decB.Y1);
            Assert.AreEqual(decA.X2, decB.X2);
            Assert.AreEqual(decA.Y2, decB.Y2);
            Assert.AreEqual(BotActionType.Swap, decA.ActionType);

            var events = boardA.TrySwap(decA.X1, decA.Y1, decA.X2, decA.Y2);
            Assert.IsFalse(events[0] is InvalidSwapEvent, "Bot must never choose an illegal swap.");
        }

        [Test]
        public void Bot_HoldsChargedCrossCut_WhenSwapOutscoresOrdinaryBooster()
        {
            // Board has a 5-in-a-row Bolt forge available AND no specials on board.
            // CrossCut at 6/6 should be HELD in favor of the huge 5-match swap!
            TokenColor[,] layout = BuildNoMatchBackdrop();
            layout[1, 3] = TokenColor.Red;
            layout[2, 3] = TokenColor.Red;
            layout[3, 4] = TokenColor.Red;
            layout[4, 3] = TokenColor.Red;
            layout[5, 3] = TokenColor.Red;

            var board = new BoardState(seed: 404, initialColors: layout, isPvP: false, startingPlayerIndex: 1);
            board.Turn.AddBoosterCharge(playerIndex: 1, BoosterId.CrossCut, BoosterConfig.CrossCutCost);

            var sharpProfile = BotSkillProfile.FromTrophies(2200, adaptiveSkillMatching: false);
            BotDecision decision = BotEvaluator.ChooseAction(board, 1, sharpProfile, BotTurnContext.Empty, new Random(19));

            Assert.AreEqual(BotActionType.Swap, decision.ActionType, "Bot should hold CrossCut when a 5-match swap is clearly stronger.");
            Assert.IsTrue(decision.HeldReadyBooster, "HeldReadyBooster flag should be true when deferring a ready booster.");
        }

        [Test]
        public void LowTrophyBot_AdaptiveBoostIsTightlyCapped_UnderHeavyDeficit()
        {
            var lowBot = BotSkillProfile.FromTrophies(300, adaptiveSkillMatching: true);
            var masterBot = BotSkillProfile.FromTrophies(2200, adaptiveSkillMatching: true);

            Assert.Less(lowBot.BaseSkill + lowBot.MaxAdaptiveBoost, 0.50f,
                "A 300-trophy bot must never scale above 0.50 effective skill even if crushed.");
            Assert.Less(lowBot.ExtraMoveNoticeChance, masterBot.ExtraMoveNoticeChance);
            Assert.Less(lowBot.CascadeNoticeChance, masterBot.CascadeNoticeChance);
            Assert.Greater(lowBot.LocalBiasChance, masterBot.LocalBiasChance);
        }

        private static TokenColor[,] BuildNoMatchBackdrop()
        {
            // Repeating 4-color pattern with zero accidental 3-in-a-row matches and no Red/Green interference.
            TokenColor[] palette = { TokenColor.Blue, TokenColor.Yellow, TokenColor.Purple, TokenColor.Orange };
            var grid = new TokenColor[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    grid[x, y] = palette[(x + (y * 2)) % palette.Length];
                }
            }

            return grid;
        }
    }
}
