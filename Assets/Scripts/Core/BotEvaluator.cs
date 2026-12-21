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
    /// Optionally includes a runner-up scan cell (HasScanCandidate) so View/ can telegraph a natural eye glance.
    /// </summary>
    public readonly struct BotDecision
    {
        public static readonly BotDecision Empty = new BotDecision(
            BotActionType.None, 0, 0, 0, 0, default, 0f, false, 0, 0, false, false);

        public BotActionType ActionType { get; }
        public int X1 { get; }
        public int Y1 { get; }
        public int X2 { get; }
        public int Y2 { get; }
        public BoosterCommand Booster { get; }
        public float HeuristicScore { get; }
        public bool HasScanCandidate { get; }
        public int ScanX { get; }
        public int ScanY { get; }
        public bool HeldReadyBooster { get; }
        public bool IsObviousSnap { get; }

        private BotDecision(
            BotActionType actionType,
            int x1,
            int y1,
            int x2,
            int y2,
            BoosterCommand booster,
            float heuristicScore,
            bool hasScanCandidate,
            int scanX,
            int scanY,
            bool heldReadyBooster,
            bool isObviousSnap)
        {
            ActionType = actionType;
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            Booster = booster;
            HeuristicScore = heuristicScore;
            HasScanCandidate = hasScanCandidate;
            ScanX = scanX;
            ScanY = scanY;
            HeldReadyBooster = heldReadyBooster;
            IsObviousSnap = isObviousSnap;
        }

        public static BotDecision CreateSwap(int x1, int y1, int x2, int y2, float score, bool isObviousSnap = false)
        {
            return new BotDecision(BotActionType.Swap, x1, y1, x2, y2, default, score, false, 0, 0, false, isObviousSnap);
        }

        public static BotDecision CreateBooster(BoosterCommand command, float score, bool isObviousSnap = false)
        {
            return new BotDecision(BotActionType.FireBooster, 0, 0, 0, 0, command, score, false, 0, 0, false, isObviousSnap);
        }

        public BotDecision WithMeta(bool hasScan, int scanX, int scanY, bool heldReadyBooster, bool isObviousSnap)
        {
            return new BotDecision(
                ActionType, X1, Y1, X2, Y2, Booster, HeuristicScore,
                hasScan, scanX, scanY, heldReadyBooster, isObviousSnap);
        }
    }

    /// <summary>
    /// Per-turn memory passed into BotEvaluator so it can model human turn drift,
    /// local tunnel vision around its previous move, and holding a charged booster for 1-2 moves.
    /// </summary>
    public readonly struct BotTurnContext
    {
        public static readonly BotTurnContext Empty = new BotTurnContext(0, 0, false, 0, 0);

        public int MovesTakenThisTurn { get; }
        public int BoosterHeldMoves { get; }
        public bool HasLastAction { get; }
        public int LastActionX { get; }
        public int LastActionY { get; }

        public BotTurnContext(
            int movesTakenThisTurn,
            int boosterHeldMoves,
            bool hasLastAction,
            int lastActionX,
            int lastActionY)
        {
            MovesTakenThisTurn = movesTakenThisTurn < 0 ? 0 : movesTakenThisTurn;
            BoosterHeldMoves = boosterHeldMoves < 0 ? 0 : boosterHeldMoves;
            HasLastAction = hasLastAction;
            LastActionX = lastActionX;
            LastActionY = lastActionY;
        }
    }

    /// <summary>
    /// Skill, perception, and ELO/Trophy tuning profile for BotEvaluator.
    /// Affects ONLY move/target perception and selection—never alters board RNG or refill fairness.
    /// </summary>
    public readonly struct BotSkillProfile
    {
        public int TrophyRating { get; }
        public float BaseSkill { get; }
        public bool AdaptiveSkillMatching { get; }

        /// <summary>
        /// Maximum upward skill boost when trailing so a low-trophy bot never morphs into a high-ELO player.
        /// </summary>
        public float MaxAdaptiveBoost { get; }

        /// <summary>
        /// Probability (0..1) of noticing a 4-match / L / T / 5-match special forge & extra-move value before Softmax.
        /// </summary>
        public float ExtraMoveNoticeChance { get; }

        /// <summary>
        /// Probability (0..1) of noticing multi-group cascades, lower-board cascade setup, and special trigger chains.
        /// </summary>
        public float CascadeNoticeChance { get; }

        /// <summary>
        /// Extra Softmax temperature added per move already taken in the same turn (simulates focus drift on long chains).
        /// </summary>
        public float TurnDriftPerMove { get; }

        /// <summary>
        /// Probability (0..1) of applying local tunnel-vision bias toward swaps near the previous action.
        /// </summary>
        public float LocalBiasChance { get; }

        /// <summary>
        /// Booster score must beat BestSwapScore * BoosterHoldMultiplier (or clear high-value threshold) to fire early.
        /// </summary>
        public float BoosterHoldMultiplier { get; }

        /// <summary>
        /// Minimum booster target score to fire immediately without waiting for a stronger board state.
        /// </summary>
        public float BoosterMinValueThreshold { get; }

        public BotSkillProfile(
            int trophyRating,
            float baseSkill,
            bool adaptiveSkillMatching = true,
            float maxAdaptiveBoost = 0.08f,
            float extraMoveNoticeChance = 0.70f,
            float cascadeNoticeChance = 0.60f,
            float turnDriftPerMove = 1.35f,
            float localBiasChance = 0.25f,
            float boosterHoldMultiplier = 1.15f,
            float boosterMinValueThreshold = 17.5f)
        {
            TrophyRating = trophyRating < 0 ? 0 : trophyRating;
            BaseSkill = Clamp01(baseSkill);
            AdaptiveSkillMatching = adaptiveSkillMatching;
            MaxAdaptiveBoost = Clamp01(maxAdaptiveBoost);
            ExtraMoveNoticeChance = Clamp01(extraMoveNoticeChance);
            CascadeNoticeChance = Clamp01(cascadeNoticeChance);
            TurnDriftPerMove = turnDriftPerMove < 0f ? 0f : turnDriftPerMove;
            LocalBiasChance = Clamp01(localBiasChance);
            BoosterHoldMultiplier = boosterHoldMultiplier < 0.5f ? 0.5f : boosterHoldMultiplier;
            BoosterMinValueThreshold = boosterMinValueThreshold < 0f ? 0f : boosterMinValueThreshold;
        }

        /// <summary>
        /// Maps a trophy/ELO rating (0..2200+) to a natural human skill & perception curve (BaseSkill 0.30..0.92).
        /// Low-trophy bots have genuine blind spots, local tunnel vision, and a tight adaptive cap so strong
        /// returning players still beat them cleanly.
        /// </summary>
        public static BotSkillProfile FromTrophies(int trophies, bool adaptiveSkillMatching = true)
        {
            int clampedTrophies = trophies < 0 ? 0 : trophies;
            float t = Clamp01(clampedTrophies / 2200f);
            float baseSkill = 0.30f + (0.62f * t);

            // Cap adaptive upward boost tightly by tier (0.055 at 0 trophies -> max 0.095 at top tier).
            float maxBoost = 0.055f + (0.040f * t);

            // Perception blind spots: beginners miss ~45% of 4-match/extra-move setups & ~65% of cascade setups.
            float extraMoveNotice = 0.52f + (0.43f * t);
            float cascadeNotice = 0.35f + (0.58f * t);

            // Lower/mid tiers show ~25-28% local tunnel vision; tapers down at master tier.
            float localBias = 0.28f - (0.18f * t);

            // Mild turn focus drift (stronger at lower tiers).
            float turnDrift = 1.65f - (0.65f * t);

            return new BotSkillProfile(
                trophyRating: clampedTrophies,
                baseSkill: baseSkill,
                adaptiveSkillMatching: adaptiveSkillMatching,
                maxAdaptiveBoost: maxBoost,
                extraMoveNoticeChance: extraMoveNotice,
                cascadeNoticeChance: cascadeNotice,
                turnDriftPerMove: turnDrift,
                localBiasChance: localBias,
                boosterHoldMultiplier: 1.15f,
                boosterMinValueThreshold: 17.5f);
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
    /// Models human perception blind spots (ExtraMoveNoticeChance / CascadeNoticeChance before Softmax),
    /// per-turn focus drift, local tunnel-vision bias, tactical booster holding, and capped adaptive pacing.
    /// </summary>
    public static class BotEvaluator
    {
        private const float LocalTunnelVisionBonus = 2.8f;
        private const int LocalTunnelVisionRadius = 2;

        public static BotDecision ChooseAction(
            BoardState board,
            int botPlayerIndex,
            BotSkillProfile profile,
            Random rng)
        {
            return ChooseAction(board, botPlayerIndex, profile, BotTurnContext.Empty, rng);
        }

        public static BotDecision ChooseAction(
            BoardState board,
            int botPlayerIndex,
            BotSkillProfile profile,
            BotTurnContext context,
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

            // Roll once per decision whether local tunnel vision applies this move (lower/mid tiers ~25%).
            bool applyLocalBias = context.HasLastAction
                && profile.LocalBiasChance > 0f
                && rng.NextDouble() < profile.LocalBiasChance;

            // 1. Evaluate all legal adjacent swaps with pre-Softmax perception blind spots.
            var swapCandidates = EvaluateAllLegalSwaps(
                board.Turn,
                grid,
                botPlayerIndex,
                profile,
                context,
                applyLocalBias,
                rng);

            if (swapCandidates.Count > 1)
            {
                swapCandidates.Sort(CompareCandidatesDescending);
            }

            float bestSwapScore = swapCandidates.Count > 0 ? swapCandidates[0].HeuristicScore : 0f;

            // 2. Check if equipped booster is ready—evaluate tactical holding vs firing!
            BoosterId equipped = board.Turn.GetEquippedBooster(botPlayerIndex);
            bool boosterReady = equipped != BoosterId.None && board.Turn.IsBoosterReady(botPlayerIndex, equipped);
            bool heldReadyBooster = false;

            if (boosterReady)
            {
                var boosterCandidates = EvaluateAllBoosterTargets(board.Turn, grid, botPlayerIndex, profile, rng);
                if (boosterCandidates.Count > 0)
                {
                    boosterCandidates.Sort(CompareCandidatesDescending);
                    BotDecision topBooster = boosterCandidates[0];

                    bool shouldFireNow = ShouldFireBoosterNow(
                        topBooster.HeuristicScore,
                        bestSwapScore,
                        board.Turn.MovesRemaining,
                        context.BoosterHeldMoves,
                        profile,
                        swapCandidates.Count == 0);

                    if (shouldFireNow)
                    {
                        BotDecision chosenBooster = SelectBySkill(
                            boosterCandidates, effectiveSkill, context.MovesTakenThisTurn, profile.TurnDriftPerMove, rng);

                        bool isSnap = chosenBooster.IsObviousSnap || chosenBooster.HeuristicScore >= 26.0f;
                        bool hasCloseAlt = false;
                        int altX = 0, altY = 0;

                        if (!isSnap && boosterCandidates.Count > 1)
                        {
                            BotDecision scanAlt = (boosterCandidates[0].Booster.Col == chosenBooster.Booster.Col
                                && boosterCandidates[0].Booster.Row == chosenBooster.Booster.Row)
                                ? boosterCandidates[1]
                                : boosterCandidates[0];

                            if (IsCloseDecision(chosenBooster.HeuristicScore, scanAlt.HeuristicScore))
                            {
                                hasCloseAlt = true;
                                altX = scanAlt.Booster.Col;
                                altY = scanAlt.Booster.Row;
                            }
                        }

                        return chosenBooster.WithMeta(
                            hasScan: hasCloseAlt,
                            scanX: altX,
                            scanY: altY,
                            heldReadyBooster: false,
                            isObviousSnap: isSnap);
                    }

                    heldReadyBooster = true;
                }
            }

            // 3. No booster fired -> select a swap via skill-scaled Softmax + turn drift.
            if (swapCandidates.Count == 0)
            {
                return BotDecision.Empty;
            }

            BotDecision chosenSwap = SelectBySkill(
                swapCandidates, effectiveSkill, context.MovesTakenThisTurn, profile.TurnDriftPerMove, rng);

            bool isSwapSnap = chosenSwap.IsObviousSnap || chosenSwap.HeuristicScore >= 26.0f;
            bool hasCloseSwapAlt = false;
            int swapAltX = 0, swapAltY = 0;

            if (!isSwapSnap && swapCandidates.Count > 1)
            {
                BotDecision scanSwap = (swapCandidates[0].X1 == chosenSwap.X1
                            && swapCandidates[0].Y1 == chosenSwap.Y1
                            && swapCandidates[0].X2 == chosenSwap.X2
                            && swapCandidates[0].Y2 == chosenSwap.Y2)
                    ? swapCandidates[1]
                    : swapCandidates[0];

                if (IsCloseDecision(chosenSwap.HeuristicScore, scanSwap.HeuristicScore))
                {
                    hasCloseSwapAlt = true;
                    swapAltX = scanSwap.X1;
                    swapAltY = scanSwap.Y1;
                }
            }

            return chosenSwap.WithMeta(
                hasScan: hasCloseSwapAlt,
                scanX: swapAltX,
                scanY: swapAltY,
                heldReadyBooster: heldReadyBooster,
                isObviousSnap: isSwapSnap);
        }

        /// <summary>
        /// True when two candidate moves are close in value (within ~15% of each other) and meaningful,
        /// so a human would plausibly hesitate between them.
        /// </summary>
        private static bool IsCloseDecision(float chosenScore, float altScore)
        {
            if (chosenScore < 6.0f || altScore < 6.0f)
            {
                return false;
            }

            float hi = chosenScore > altScore ? chosenScore : altScore;
            float lo = chosenScore < altScore ? chosenScore : altScore;
            return lo >= hi * 0.85f;
        }

        private static bool ShouldFireBoosterNow(
            float bestBoosterScore,
            float bestSwapScore,
            int movesRemaining,
            int boosterHeldMoves,
            BotSkillProfile profile,
            bool noLegalSwaps)
        {
            if (noLegalSwaps)
            {
                return true;
            }

            // Always fire if it hits a juicy special/high-value cluster clearing threshold AND beats best swap * multiplier.
            if (bestBoosterScore >= profile.BoosterMinValueThreshold
                && bestBoosterScore >= bestSwapScore * profile.BoosterHoldMultiplier)
            {
                return true;
            }

            // Massive special-chain booster target (>= 25) is worth firing immediately even against good swaps.
            if (bestBoosterScore >= 25.0f)
            {
                return true;
            }

            // Don't hold forever: after holding 1-2 moves (or on the final move of the turn), fire if footprint is solid.
            if (boosterHeldMoves >= 2 && bestBoosterScore >= 13.5f)
            {
                return true;
            }

            if (movesRemaining <= 1 && bestBoosterScore >= 14.5f && bestBoosterScore >= bestSwapScore * 0.90f)
            {
                return true;
            }

            return false;
        }

        private static float ComputeEffectiveSkill(TurnState turn, int botPlayerIndex, BotSkillProfile profile)
        {
            float skill = profile.BaseSkill;

            if (profile.AdaptiveSkillMatching)
            {
                int botScore = botPlayerIndex == 0 ? turn.P1Score : turn.P2Score;
                int opponentScore = botPlayerIndex == 0 ? turn.P2Score : turn.P1Score;
                int trailingDelta = opponentScore - botScore;

                // Gently sharpen when behind (strictly capped by profile.MaxAdaptiveBoost so a 300-trophy bot
                // never morphs into a 3,000-trophy player), and gently relax when comfortably ahead.
                float adjustment = trailingDelta / 90f;
                if (adjustment < -0.10f) adjustment = -0.10f;
                if (adjustment > profile.MaxAdaptiveBoost) adjustment = profile.MaxAdaptiveBoost;
                skill += adjustment;
            }

            float maxAllowed = profile.BaseSkill + profile.MaxAdaptiveBoost;
            if (maxAllowed > 0.94f) maxAllowed = 0.94f;
            if (skill < 0.18f) skill = 0.18f;
            if (skill > maxAllowed) skill = maxAllowed;
            return skill;
        }

        private static List<BotDecision> EvaluateAllBoosterTargets(
            TurnState turn,
            TileData[,] grid,
            int botPlayerIndex,
            BotSkillProfile profile,
            Random rng)
        {
            var candidates = new List<BotDecision>(64);
            BoosterId equipped = turn.GetEquippedBooster(botPlayerIndex);
            if (equipped == BoosterId.None)
            {
                return candidates;
            }

            int opponentIndex = botPlayerIndex == 0 ? 1 : 0;
            TokenColor opponentChargeColor = BoosterConfig.GetChargeColorForPlayer(opponentIndex);

            if (equipped == BoosterId.CrossCut)
            {
                for (int col = 0; col < BoardConstants.BoardWidth; col++)
                {
                    for (int row = 0; row < BoardConstants.BoardHeight; row++)
                    {
                        float score = ScoreCrossCutTarget(grid, col, row, opponentChargeColor, profile, rng);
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
                    float score = ScoreLineSweeperTarget(grid, row, LineDirection.Horizontal, opponentChargeColor, profile, rng);
                    candidates.Add(BotDecision.CreateBooster(
                        new BoosterCommand(BoosterId.LineSweeper, row, 0, LineDirection.Horizontal),
                        score));
                }

                for (int col = 0; col < BoardConstants.BoardWidth; col++)
                {
                    float score = ScoreLineSweeperTarget(grid, col, LineDirection.Vertical, opponentChargeColor, profile, rng);
                    candidates.Add(BotDecision.CreateBooster(
                        new BoosterCommand(BoosterId.LineSweeper, 0, col, LineDirection.Vertical),
                        score));
                }
            }

            return candidates;
        }

        private static float ScoreCrossCutTarget(
            TileData[,] grid,
            int centerCol,
            int centerRow,
            TokenColor opponentChargeColor,
            BotSkillProfile profile,
            Random rng)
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

                    if (tile.Special != SpecialType.None)
                    {
                        // Higher-tier bots reliably spot special chain triggers; lower tiers occasionally miss them.
                        if (rng.NextDouble() < profile.CascadeNoticeChance)
                        {
                            score += GetSpecialTriggerBonus(tile.Special);
                        }
                    }

                    if (tile.Color == opponentChargeColor)
                    {
                        score += 0.45f;
                    }
                }
            }

            if (count == 9)
            {
                score += 2.0f;
            }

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
            TokenColor opponentChargeColor,
            BotSkillProfile profile,
            Random rng)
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
                if (tile.Special != SpecialType.None && rng.NextDouble() < profile.CascadeNoticeChance)
                {
                    score += GetSpecialTriggerBonus(tile.Special);
                }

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
            int botPlayerIndex,
            BotSkillProfile profile,
            BotTurnContext context,
            bool applyLocalBias,
            Random rng)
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
                            profile, context, applyLocalBias, rng, results);
                    }

                    if (y + 1 < BoardConstants.BoardHeight)
                    {
                        EvaluateSwapCandidate(
                            grid, x, y, x, y + 1,
                            chargeColor, currentCharge, chargeCost, needsCharge, canGainExtraMove,
                            profile, context, applyLocalBias, rng, results);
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
            BotSkillProfile profile,
            BotTurnContext context,
            bool applyLocalBias,
            Random rng,
            List<BotDecision> results)
        {
            TileData a = grid[x1, y1];
            TileData b = grid[x2, y2];

            if (a.TileId == 0 || b.TileId == 0)
            {
                return;
            }

            // 1. Adjacent Special + Special combo (always legal and an obvious immediate snap!)
            if (a.Special != SpecialType.None && b.Special != SpecialType.None)
            {
                float comboScore = ScoreSpecialCombo(a.Special, b.Special);
                if (applyLocalBias && IsNearPreviousAction(x1, y1, x2, y2, context))
                {
                    comboScore += LocalTunnelVisionBonus;
                }

                results.Add(BotDecision.CreateSwap(x1, y1, x2, y2, comboScore, isObviousSnap: true));
                return;
            }

            // 2. Temporarily swap in local snapshot, run canonical MatchDetector, then restore.
            grid[x1, y1] = b;
            grid[x2, y2] = a;

            List<MatchGroup> groups = MatchDetector.FindMatchGroups(grid);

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

            // Perception rolls BEFORE Softmax: lower-tier bots genuinely miss some 4-matches & cascade bonuses.
            bool noticesExtraMoveSetup = rng.NextDouble() < profile.ExtraMoveNoticeChance;
            bool noticesCascadeSetup = rng.NextDouble() < profile.CascadeNoticeChance;

            grid[x1, y1] = b;
            grid[x2, y2] = a;

            for (int g = 0; g < groups.Count; g++)
            {
                MatchGroup group = groups[g];
                int cellCount = group.Cells.Count;

                // Base points (1 tile = 1 pt)
                score += cellCount * 1.25f;

                // Secondary simultaneous match-group cascade awareness
                if (g > 0 && noticesCascadeSetup)
                {
                    score += 3.0f;
                }

                // Special forging value (subject to ExtraMoveNoticeChance blind spot)
                if (group.Shape != MatchShape.Line3)
                {
                    forgesAnySpecial = true;
                    if (noticesExtraMoveSetup)
                    {
                        switch (group.Shape)
                        {
                            case MatchShape.Line5Plus: score += 22f; break;
                            case MatchShape.LOrTShape: score += 16f; break;
                            case MatchShape.Line4:     score += 12f; break;
                        }
                    }
                    else
                    {
                        // Bot sees it as an ordinary match rather than spotting the special forge!
                        score += 1.5f;
                    }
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
                        score += noticesCascadeSetup
                            ? GetSpecialTriggerBonus(matchedTile.Special)
                            : GetSpecialTriggerBonus(matchedTile.Special) * 0.35f;
                    }
                }
            }

            // Restore snapshot
            grid[x1, y1] = a;
            grid[x2, y2] = b;

            // Extra move refund value (+1 move when forging any special below max moves)
            if (forgesAnySpecial && canGainExtraMove && noticesExtraMoveSetup)
            {
                score += 8.5f;
            }

            // Extra bonus if this swap completes the bot's booster charge!
            if (needsCharge && chargeTilesMatched > 0 && currentCharge + chargeTilesMatched >= chargeCost)
            {
                score += 5.0f;
            }

            // Lower-board cascade potential (only spotted when bot notices cascade geometry)
            if (lowestY <= 3 && noticesCascadeSetup)
            {
                score += 0.85f;
            }

            // Human tunnel-vision bias toward the region of the previous move
            if (applyLocalBias && IsNearPreviousAction(x1, y1, x2, y2, context))
            {
                score += LocalTunnelVisionBonus;
            }

            results.Add(BotDecision.CreateSwap(x1, y1, x2, y2, score));
        }

        private static bool IsNearPreviousAction(int x1, int y1, int x2, int y2, BotTurnContext context)
        {
            int d1 = Math.Abs(x1 - context.LastActionX) + Math.Abs(y1 - context.LastActionY);
            int d2 = Math.Abs(x2 - context.LastActionX) + Math.Abs(y2 - context.LastActionY);
            return d1 <= LocalTunnelVisionRadius || d2 <= LocalTunnelVisionRadius;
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
            int movesTakenThisTurn,
            float turnDriftPerMove,
            Random rng)
        {
            if (sortedDescending.Count == 1)
            {
                return sortedDescending[0];
            }

            int maxPool = effectiveSkill >= 0.80f ? 2
                : effectiveSkill >= 0.55f ? 3
                : effectiveSkill >= 0.35f ? 5
                : 7;

            int poolCount = sortedDescending.Count < maxPool ? sortedDescending.Count : maxPool;

            // Softmax temperature increases slightly per move taken in the same turn (focus drift on long chains).
            float turnDrift = movesTakenThisTurn * turnDriftPerMove;
            float temperature = 1.6f + ((1f - effectiveSkill) * 9.5f) + turnDrift;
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
