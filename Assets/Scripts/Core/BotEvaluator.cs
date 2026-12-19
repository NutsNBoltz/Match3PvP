using System;
using System.Collections.Generic;

namespace Match3PvP.Core
{
    public enum BotActionType : byte
    {
        None = 0,
        Swap = 1,
        FireBooster = 2
    }

    /// <summary>
    /// Immutable decision produced by BotEvaluator.
    /// Executes strictly through the same BoardState.TrySwap / TryFireBooster rules as human players.
    /// </summary>
    public readonly struct BotDecision
    {
        public static readonly BotDecision Empty = new BotDecision(BotActionType.None, 0, 0, 0, 0, default, 0f);

        public BotActionType ActionType { get; }
        public int X1 { get; }
        public int Y1 { get; }
        public int X2 { get; }
        public int Y2 { get; }
        public BoosterCommand Booster { get; }
        public float HeuristicScore { get; }

        private BotDecision(
            BotActionType actionType,
            int x1,
            int y1,
            int x2,
            int y2,
            BoosterCommand booster,
            float heuristicScore)
        {
            ActionType = actionType;
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            Booster = booster;
            HeuristicScore = heuristicScore;
        }

        public static BotDecision CreateSwap(int x1, int y1, int x2, int y2, float score)
        {
            return new BotDecision(BotActionType.Swap, x1, y1, x2, y2, default, score);
        }

        public static BotDecision CreateBooster(BoosterCommand command, float score)
        {
            return new BotDecision(BotActionType.FireBooster, 0, 0, 0, 0, command, score);
        }
    }

    /// <summary>
    /// Skill & ELO/Trophy tuning profile for BotEvaluator.
    /// Affects ONLY move/target selection quality—never alters board RNG or refill fairness.
    /// </summary>
    public readonly struct BotSkillProfile
    {
        public int TrophyRating { get; }
        public float BaseSkill { get; }
        public bool AdaptiveSkillMatching { get; }

        public BotSkillProfile(int trophyRating, float baseSkill, bool adaptiveSkillMatching = true)
        {
            TrophyRating = trophyRating < 0 ? 0 : trophyRating;
            BaseSkill = Clamp01(baseSkill);
            AdaptiveSkillMatching = adaptiveSkillMatching;
        }

        /// <summary>
        /// Maps a trophy/ELO rating (0..2500+) to a smooth competitive bot skill curve (0.28..0.92).
        /// Default ~600 trophies produces a balanced, competitive "not too easy, not too hard" opponent.
        /// </summary>
        public static BotSkillProfile FromTrophies(int trophies, bool adaptiveSkillMatching = true)
        {
            int clampedTrophies = trophies < 0 ? 0 : trophies;
            float t = Clamp01(clampedTrophies / 2200f);
            float skill = 0.30f + (0.62f * t);
            return new BotSkillProfile(clampedTrophies, skill, adaptiveSkillMatching);
        }

        public static BotSkillProfile DefaultCompetitive => FromTrophies(650, adaptiveSkillMatching: true);

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }

    /// <summary>
    /// Pure, deterministic C# Match-3 bot evaluator.
    /// Understands:
    /// - Its own booster charge color (Red for Player 2) and prioritizes charging it.
    /// - Booster activation targeting (CrossCut 3x3 & LineSweeper) including special chain-triggers.
    /// - Special-piece forging (Row/Col, Bomb, Bolt), +1 extra move value, and special+special combos.
    /// - Skill/trophy-scaled candidate selection with optional adaptive pacing against the opponent's score.
    /// </summary>
    public static class BotEvaluator
    {
        public static BotDecision ChooseAction(
            BoardState board,
            int botPlayerIndex,
            BotSkillProfile profile,
            Random rng)
        {
            if (board == null
                || rng == null
                || board.Turn.IsMatchOver
                || board.Turn.ActivePlayerIndex != botPlayerIndex)
            {
                return BotDecision.Empty;
            }

            float effectiveSkill = ComputeEffectiveSkill(board.Turn, botPlayerIndex, profile);
            TileData[,] grid = board.CreateSnapshot();

            // 1. Check if the bot's equipped booster is fully charged and ready to fire.
            BoosterId equipped = board.Turn.GetEquippedBooster(botPlayerIndex);
            if (equipped != BoosterId.None && board.Turn.IsBoosterReady(botPlayerIndex, equipped))
            {
                BotDecision boosterPick = EvaluateBestBooster(board.Turn, grid, botPlayerIndex, effectiveSkill, rng);
                if (boosterPick.ActionType == BotActionType.FireBooster)
                {
                    return boosterPick;
                }
            }

            // 2. Otherwise evaluate all legal adjacent swaps on the 8x8 grid.
            var candidates = EvaluateAllLegalSwaps(board.Turn, grid, botPlayerIndex);
            if (candidates.Count == 0)
            {
                return BotDecision.Empty;
            }

            candidates.Sort(CompareCandidatesDescending);
            return SelectBySkill(candidates, effectiveSkill, rng);
        }

        private static float ComputeEffectiveSkill(TurnState turn, int botPlayerIndex, BotSkillProfile profile)
        {
            float skill = profile.BaseSkill;

            if (profile.AdaptiveSkillMatching)
            {
                int botScore = botPlayerIndex == 0 ? turn.P1Score : turn.P2Score;
                int opponentScore = botPlayerIndex == 0 ? turn.P2Score : turn.P1Score;
                int trailingDelta = opponentScore - botScore;

                // Gently sharpen when behind, gently relax when comfortably ahead (purely move selection).
                float adjustment = trailingDelta / 70f;
                if (adjustment < -0.14f) adjustment = -0.14f;
                if (adjustment > 0.16f) adjustment = 0.16f;
                skill += adjustment;
            }

            if (skill < 0.18f) skill = 0.18f;
            if (skill > 0.94f) skill = 0.94f;
            return skill;
        }

        private static BotDecision EvaluateBestBooster(
            TurnState turn,
            TileData[,] grid,
            int botPlayerIndex,
            float effectiveSkill,
            Random rng)
        {
            BoosterId equipped = turn.GetEquippedBooster(botPlayerIndex);
            if (equipped == BoosterId.None)
            {
                return BotDecision.Empty;
            }

            int opponentIndex = botPlayerIndex == 0 ? 1 : 0;
            TokenColor opponentChargeColor = BoosterConfig.GetChargeColorForPlayer(opponentIndex);
            var candidates = new List<BotDecision>(64);

            if (equipped == BoosterId.CrossCut)
            {
                for (int col = 0; col < BoardConstants.BoardWidth; col++)
                {
                    for (int row = 0; row < BoardConstants.BoardHeight; row++)
                    {
                        float score = ScoreCrossCutTarget(grid, col, row, opponentChargeColor);
                        candidates.Add(BotDecision.CreateBooster(
                            new BoosterCommand(BoosterId.CrossCut, row, col, LineDirection.Horizontal),
                            score));
                    }
                }
            }
            else if (equipped == BoosterId.LineSweeper)
            {
                for (int row = 0; row < BoardConstants.BoardHeight; row++)
                {
                    float score = ScoreLineSweeperTarget(grid, row, LineDirection.Horizontal, opponentChargeColor);
                    candidates.Add(BotDecision.CreateBooster(
                        new BoosterCommand(BoosterId.LineSweeper, row, 0, LineDirection.Horizontal),
                        score));
                }

                for (int col = 0; col < BoardConstants.BoardWidth; col++)
                {
                    float score = ScoreLineSweeperTarget(grid, col, LineDirection.Vertical, opponentChargeColor);
                    candidates.Add(BotDecision.CreateBooster(
                        new BoosterCommand(BoosterId.LineSweeper, 0, col, LineDirection.Vertical),
                        score));
                }
            }

            if (candidates.Count == 0)
            {
                return BotDecision.Empty;
            }

            candidates.Sort(CompareCandidatesDescending);
            return SelectBySkill(candidates, effectiveSkill, rng);
        }

        private static float ScoreCrossCutTarget(
            TileData[,] grid,
            int centerCol,
            int centerRow,
            TokenColor opponentChargeColor)
        {
            float score = 0f;
            int count = 0;

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int x = centerCol + dx;
                    int y = centerRow + dy;
                    if (!BoardState.IsInBounds(x, y))
                    {
                        continue;
                    }

                    TileData tile = grid[x, y];
                    if (tile.TileId == 0)
                    {
                        continue;
                    }

                    count++;
                    score += 1.5f;
                    score += GetSpecialTriggerBonus(tile.Special);

                    // Clearing opponent's booster color denies them charge while scoring points.
                    if (tile.Color == opponentChargeColor)
                    {
                        score += 0.45f;
                    }
                }
            }

            // Prefer full 9-tile interior footprints over edge/corner clips unless a special is on the edge.
            if (count == 9)
            {
                score += 2.0f;
            }

            // Slight preference for lower-half targets to trigger larger gravity cascades.
            if (centerRow <= 3)
            {
                score += 0.5f;
            }

            return score;
        }

        private static float ScoreLineSweeperTarget(
            TileData[,] grid,
            int lineIndex,
            LineDirection direction,
            TokenColor opponentChargeColor)
        {
            float score = 0f;
            int length = direction == LineDirection.Horizontal
                ? BoardConstants.BoardWidth
                : BoardConstants.BoardHeight;

            for (int i = 0; i < length; i++)
            {
                int x = direction == LineDirection.Horizontal ? i : lineIndex;
                int y = direction == LineDirection.Horizontal ? lineIndex : i;

                TileData tile = grid[x, y];
                if (tile.TileId == 0)
                {
                    continue;
                }

                score += 1.5f;
                score += GetSpecialTriggerBonus(tile.Special);

                if (tile.Color == opponentChargeColor)
                {
                    score += 0.45f;
                }
            }

            if (direction == LineDirection.Horizontal && lineIndex <= 3)
            {
                score += 0.6f;
            }

            return score;
        }

        private static List<BotDecision> EvaluateAllLegalSwaps(
            TurnState turn,
            TileData[,] grid,
            int botPlayerIndex)
        {
            var results = new List<BotDecision>(32);

            BoosterId equipped = turn.GetEquippedBooster(botPlayerIndex);
            TokenColor chargeColor = BoosterConfig.GetChargeColorForPlayer(botPlayerIndex);
            int currentCharge = turn.GetBoosterCharge(botPlayerIndex, equipped);
            int chargeCost = BoosterConfig.GetCost(equipped);
            bool needsCharge = equipped != BoosterId.None && !turn.IsBoosterReady(botPlayerIndex, equipped) && chargeCost > 0;
            bool canGainExtraMove = turn.MovesRemaining < BoardConstants.MovesPerTurn;

            // Canonical traversal order: x = 0..7, y = 0..7, testing right then up.
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    if (x + 1 < BoardConstants.BoardWidth)
                    {
                        EvaluateSwapCandidate(
                            grid, x, y, x + 1, y,
                            chargeColor, currentCharge, chargeCost, needsCharge, canGainExtraMove,
                            results);
                    }

                    if (y + 1 < BoardConstants.BoardHeight)
                    {
                        EvaluateSwapCandidate(
                            grid, x, y, x, y + 1,
                            chargeColor, currentCharge, chargeCost, needsCharge, canGainExtraMove,
                            results);
                    }
                }
            }

            return results;
        }

        private static void EvaluateSwapCandidate(
            TileData[,] grid,
            int x1, int y1,
            int x2, int y2,
            TokenColor chargeColor,
            int currentCharge,
            int chargeCost,
            bool needsCharge,
            bool canGainExtraMove,
            List<BotDecision> results)
        {
            TileData a = grid[x1, y1];
            TileData b = grid[x2, y2];

            if (a.TileId == 0 || b.TileId == 0)
            {
                return;
            }

            // 1. Adjacent Special + Special combo (always legal!)
            if (a.Special != SpecialType.None && b.Special != SpecialType.None)
            {
                float comboScore = ScoreSpecialCombo(a.Special, b.Special);
                results.Add(BotDecision.CreateSwap(x1, y1, x2, y2, comboScore));
                return;
            }

            // 2. Temporarily swap in local snapshot, run canonical MatchDetector, then restore.
            grid[x1, y1] = b;
            grid[x2, y2] = a;

            List<MatchGroup> groups = MatchDetector.FindMatchGroups(grid);

            // Restore snapshot immediately
            grid[x1, y1] = a;
            grid[x2, y2] = b;

            if (groups.Count == 0)
            {
                return;
            }

            float score = 0f;
            int chargeTilesMatched = 0;
            bool forgesAnySpecial = false;
            int lowestY = BoardConstants.BoardHeight;

            // Temporarily re-apply swap only to inspect which tiles sit at matched cells.
            grid[x1, y1] = b;
            grid[x2, y2] = a;

            for (int g = 0; g < groups.Count; g++)
            {
                MatchGroup group = groups[g];
                int cellCount = group.Cells.Count;

                // Base points (1 tile = 1 pt)
                score += cellCount * 1.25f;

                // Special forging value
                switch (group.Shape)
                {
                    case MatchShape.Line5Plus:
                        score += 22f;
                        forgesAnySpecial = true;
                        break;
                    case MatchShape.LOrTShape:
                        score += 16f;
                        forgesAnySpecial = true;
                        break;
                    case MatchShape.Line4:
                        score += 12f;
                        forgesAnySpecial = true;
                        break;
                }

                // Red tiles charge Player 2's booster!
                if (needsCharge && group.Color == chargeColor)
                {
                    chargeTilesMatched += cellCount;
                    score += cellCount * 3.6f;
                }

                for (int c = 0; c < cellCount; c++)
                {
                    (int cx, int cy) = group.Cells[c];
                    if (cy < lowestY) lowestY = cy;

                    TileData matchedTile = grid[cx, cy];
                    if (matchedTile.Special != SpecialType.None)
                    {
                        score += GetSpecialTriggerBonus(matchedTile.Special);
                    }
                }
            }

            // Restore snapshot
            grid[x1, y1] = a;
            grid[x2, y2] = b;

            // Extra move refund value (+1 move when forging any special below max moves)
            if (forgesAnySpecial && canGainExtraMove)
            {
                score += 8.5f;
            }

            // Extra bonus if this swap completes the bot's booster charge!
            if (needsCharge && chargeTilesMatched > 0 && currentCharge + chargeTilesMatched >= chargeCost)
            {
                score += 5.0f;
            }

            // Slight preference for lower-board clears (higher cascade potential)
            if (lowestY <= 3)
            {
                score += 0.65f;
            }

            results.Add(BotDecision.CreateSwap(x1, y1, x2, y2, score));
        }

        private static float ScoreSpecialCombo(SpecialType a, SpecialType b)
        {
            bool aLine = a == SpecialType.LineHorizontal || a == SpecialType.LineVertical;
            bool bLine = b == SpecialType.LineHorizontal || b == SpecialType.LineVertical;

            if (a == SpecialType.Bolt && b == SpecialType.Bolt) return 48f;
            if ((a == SpecialType.Bolt && b == SpecialType.Bomb) || (a == SpecialType.Bomb && b == SpecialType.Bolt)) return 38f;
            if ((a == SpecialType.Bolt && bLine) || (b == SpecialType.Bolt && aLine)) return 34f;
            if (a == SpecialType.Bomb && b == SpecialType.Bomb) return 32f;
            if ((a == SpecialType.Bomb && bLine) || (b == SpecialType.Bomb && aLine)) return 28f;
            if (aLine && bLine) return 22f;
            return 20f;
        }

        private static float GetSpecialTriggerBonus(SpecialType special)
        {
            switch (special)
            {
                case SpecialType.Bolt: return 18f;
                case SpecialType.Bomb: return 14f;
                case SpecialType.LineHorizontal:
                case SpecialType.LineVertical: return 10f;
                default: return 0f;
            }
        }

        private static BotDecision SelectBySkill(
            List<BotDecision> sortedDescending,
            float effectiveSkill,
            Random rng)
        {
            if (sortedDescending.Count == 1)
            {
                return sortedDescending[0];
            }

            // High skill narrows the candidate pool & sharpness; lower skill widens it for human-like imperfection.
            int maxPool = effectiveSkill >= 0.80f ? 2
                : effectiveSkill >= 0.55f ? 3
                : effectiveSkill >= 0.35f ? 4
                : 6;

            int poolCount = sortedDescending.Count < maxPool ? sortedDescending.Count : maxPool;

            // Softmax-style weighted draw so clearly dominant moves (e.g. Bolt forge or Special combo)
            // are still heavily favored, while close 3-matches have natural human variety.
            float temperature = 1.6f + ((1f - effectiveSkill) * 9.5f);
            float topScore = sortedDescending[0].HeuristicScore;

            double totalWeight = 0.0;
            double[] weights = new double[poolCount];
            for (int i = 0; i < poolCount; i++)
            {
                double delta = (sortedDescending[i].HeuristicScore - topScore) / temperature;
                double w = Math.Exp(delta);
                weights[i] = w;
                totalWeight += w;
            }

            double roll = rng.NextDouble() * totalWeight;
            double cumulative = 0.0;
            for (int i = 0; i < poolCount; i++)
            {
                cumulative += weights[i];
                if (roll <= cumulative)
                {
                    return sortedDescending[i];
                }
            }

            return sortedDescending[0];
        }

        private static int CompareCandidatesDescending(BotDecision a, BotDecision b)
        {
            int cmp = b.HeuristicScore.CompareTo(a.HeuristicScore);
            if (cmp != 0) return cmp;
            cmp = a.X1.CompareTo(b.X1);
            if (cmp != 0) return cmp;
            cmp = a.Y1.CompareTo(b.Y1);
            if (cmp != 0) return cmp;
            cmp = a.X2.CompareTo(b.X2);
            if (cmp != 0) return cmp;
            cmp = a.Y2.CompareTo(b.Y2);
            if (cmp != 0) return cmp;
            cmp = a.Booster.Row.CompareTo(b.Booster.Row);
            if (cmp != 0) return cmp;
            return a.Booster.Col.CompareTo(b.Booster.Col);
        }
    }
}
