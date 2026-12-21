using System;
using System.Collections.Generic;

namespace Match3PvP.Core
{
    /// <summary>
    /// Headless, deterministic 8x8 shared board state owned strictly by Core/.
    /// Coordinates follow (0, 0) = bottom-left, x in [0, 7], y in [0, 7].
    /// Supports 3/4/5/L/T matches, special piece forging (Row/Col, Bomb, Bolt),
    /// adjacent special+special stacked combos, deterministic chain reactions, and 3-round duels.
    /// </summary>
    public sealed class BoardState
    {
        private const int MaxCascadeSteps = 32;
        private const int SingleBoltClearCount = 12;
        private const int DoubleBoltClearCount = 24;

        private readonly TileData[,] _grid = new TileData[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
        private readonly Random _rng;
        private int _nextTileId = 1;

        public int Seed { get; }
        public bool IsPvP { get; }
        public TurnState Turn { get; }

        public BoardState(int seed, bool isPvP = true, int startingPlayerIndex = 0)
        {
            Seed = seed;
            IsPvP = isPvP;
            Turn = new TurnState(startingPlayerIndex);
            _rng = new Random(seed);
            InitializeBoard();
        }

        /// <summary>
        /// Deterministic setup constructor for injecting a fixed 8x8 color layout in tests.
        /// </summary>
        public BoardState(int seed, TokenColor[,] initialColors, bool isPvP = true, int startingPlayerIndex = 0)
        {
            if (initialColors == null
                || initialColors.GetLength(0) != BoardConstants.BoardWidth
                || initialColors.GetLength(1) != BoardConstants.BoardHeight)
            {
                throw new ArgumentException("Initial color layout must be 8x8.", nameof(initialColors));
            }

            Seed = seed;
            IsPvP = isPvP;
            Turn = new TurnState(startingPlayerIndex);
            _rng = new Random(seed);

            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    _grid[x, y] = new TileData(_nextTileId++, initialColors[x, y], SpecialType.None);
                }
            }
        }

        /// <summary>
        /// Deterministic test helper to place a specific color + special piece at (x, y).
        /// </summary>
        public void SetTileForTesting(int x, int y, TokenColor color, SpecialType special)
        {
            if (!IsInBounds(x, y))
            {
                throw new ArgumentOutOfRangeException($"Cell ({x}, {y}) is outside board bounds.");
            }

            int existingId = _grid[x, y].TileId != 0 ? _grid[x, y].TileId : _nextTileId++;
            _grid[x, y] = new TileData(existingId, color, special);
        }

        public static bool IsInBounds(int x, int y)
        {
            return x >= 0 && x < BoardConstants.BoardWidth
                && y >= 0 && y < BoardConstants.BoardHeight;
        }

        public TileData GetTile(int x, int y)
        {
            if (!IsInBounds(x, y))
            {
                throw new ArgumentOutOfRangeException($"Cell ({x}, {y}) is outside board bounds.");
            }

            return _grid[x, y];
        }

        public TileData[,] CreateSnapshot()
        {
            var snapshot = new TileData[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    snapshot[x, y] = _grid[x, y];
                }
            }

            return snapshot;
        }

        public bool HasAnyMatch()
        {
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    TokenColor color = _grid[x, y].Color;

                    if (x + 2 < BoardConstants.BoardWidth
                        && _grid[x + 1, y].Color == color
                        && _grid[x + 2, y].Color == color)
                    {
                        return true;
                    }

                    if (y + 2 < BoardConstants.BoardHeight
                        && _grid[x, y + 1].Color == color
                        && _grid[x, y + 2].Color == color)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Returns true if any adjacent swap creates a 3-in-a-row color match OR combines two specials.
        /// </summary>
        public bool HasAnyLegalSwap()
        {
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    if (x + 1 < BoardConstants.BoardWidth && IsSwapLegal(x, y, x + 1, y))
                    {
                        return true;
                    }

                    if (y + 1 < BoardConstants.BoardHeight && IsSwapLegal(x, y, x, y + 1))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Attempts an adjacent swap and resolves special combos, match forging, chain reactions,
        /// gravity, refills, deadlock reshuffles, and turn transitions synchronously.
        /// </summary>
        public List<BoardEvent> TrySwap(int x1, int y1, int x2, int y2)
        {
            var events = new List<BoardEvent>(12);

            if (Turn.IsMatchOver)
            {
                return events;
            }

            if (!IsInBounds(x1, y1) || !IsInBounds(x2, y2))
            {
                return events;
            }

            int manhattan = Math.Abs(x1 - x2) + Math.Abs(y1 - y2);
            if (manhattan != 1)
            {
                return events;
            }

            SpecialType specialA = _grid[x1, y1].Special;
            SpecialType specialB = _grid[x2, y2].Special;
            bool isSpecialCombo = specialA != SpecialType.None && specialB != SpecialType.None;

            SwapCells(x1, y1, x2, y2);

            if (isSpecialCombo)
            {
                events.Add(new SpecialCombineEvent(x1, y1, x2, y2));
                ResolveSpecialComboStep(x1, y1, x2, y2, specialA, specialB, events);

                bool forgedInCascade = false;
                // Continue normal cascade loop after the combo drop settles.
                List<MatchGroup> postComboMatches = MatchDetector.FindMatchGroups(_grid);
                ResolveCascadeLoop(postComboMatches, startingCascadeStep: 1, swapX1: -1, swapY1: -1, swapX2: -1, swapY2: -1, ref forgedInCascade, events);
                FinalizeValidMove(events, forgedInCascade);
                return events;
            }

            List<MatchGroup> matchGroups = MatchDetector.FindMatchGroups(_grid);
            if (matchGroups.Count == 0)
            {
                // Invalid swap: restore board untouched and do NOT decrement moves.
                SwapCells(x1, y1, x2, y2);
                events.Add(new InvalidSwapEvent(x1, y1, x2, y2));
                return events;
            }

            events.Add(new SwapEvent(x1, y1, x2, y2));
            bool forgedAnySpecial = false;
            ResolveCascadeLoop(matchGroups, startingCascadeStep: 0, swapX1: x1, swapY1: y1, swapX2: x2, swapY2: y2, ref forgedAnySpecial, events);
            FinalizeValidMove(events, forgedAnySpecial);
            return events;
        }

        /// <summary>
        /// Attempts to fire a charged booster for the active player.
        /// Safely rejects invalid/uncharged commands without mutating board or turn state.
        /// Tiles cleared directly by the booster do not immediately recharge that same booster.
        /// </summary>
        public List<BoardEvent> TryFireBooster(BoosterCommand command)
        {
            var events = new List<BoardEvent>(12);

            if (Turn.IsMatchOver || command.Id == BoosterId.None)
            {
                return events;
            }

            if (!IsInBounds(command.Col, command.Row))
            {
                return events;
            }

            int activePlayer = Turn.ActivePlayerIndex;
            if (!Turn.IsBoosterReady(activePlayer, command.Id))
            {
                return events;
            }

            // Reset booster charge to 0 immediately upon firing.
            Turn.ResetBoosterCharge(activePlayer, command.Id);
            events.Add(new BoosterChargeChangedEvent(activePlayer, command.Id, 0, BoosterConfig.GetCost(command.Id)));
            events.Add(new BoosterFiredEvent(activePlayer, command.Id, command.Row, command.Col, command.Direction));

            const int initialCascadeStep = 1;
            var clearMask = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            var detonatedMask = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            var chainQueue = new Queue<(int x, int y, TokenColor color, SpecialType special)>(16);

            if (command.Id == BoosterId.CrossCut)
            {
                MarkArea3x3(command.Col, command.Row, clearMask, detonatedMask, chainQueue);
            }
            else if (command.Id == BoosterId.LineSweeper)
            {
                if (command.Direction == LineDirection.Horizontal)
                {
                    MarkRow(command.Row, clearMask, detonatedMask, chainQueue);
                }
                else
                {
                    MarkColumn(command.Col, clearMask, detonatedMask, chainQueue);
                }
            }

            // Chain-trigger any existing special tiles caught in the booster blast.
            ProcessSpecialChainQueue(initialCascadeStep, clearMask, detonatedMask, chainQueue, events);

            // Prevent self-recharge infinite loop: exclude command.Id during its own clear step.
            EmitClearAndGravityStep(
                initialCascadeStep,
                clearMask,
                forgedList: null,
                events,
                excludedChargeBooster: command.Id);

            // Resolve any natural cascades caused by the gravity drop.
            // Boosters can still forge special pieces in cascades, but:
            // 1) NO tokens destroyed during the booster or its cascades recharge the booster.
            // 2) Boosters NEVER grant an extra move (forgedAnySpecial: false in FinalizeMove).
            bool forgedInCascade = false;
            List<MatchGroup> postBoosterMatches = MatchDetector.FindMatchGroups(_grid);
            ResolveCascadeLoop(
                postBoosterMatches,
                startingCascadeStep: initialCascadeStep,
                swapX1: -1,
                swapY1: -1,
                swapX2: -1,
                swapY2: -1,
                ref forgedInCascade,
                events,
                excludedChargeBooster: command.Id);

            FinalizeMove(events, consumeMove: BoosterConfig.FiringBoosterConsumesMove, forgedAnySpecial: false);
            return events;
        }

        /// <summary>
        /// Forces the current turn to end when the 30s turn timer expires, emitting TurnChangedEvent
        /// (and MatchEndedEvent if this was the final turn of the final round).
        /// </summary>
        public List<BoardEvent> ForceTimeoutTurn()
        {
            var events = new List<BoardEvent>(2);
            if (Turn.IsMatchOver)
            {
                return events;
            }

            Turn.ForceEndTurn();
            events.Add(new TurnChangedEvent(
                Turn.ActivePlayerIndex,
                Turn.MovesRemaining,
                Turn.P1Score,
                Turn.P2Score,
                Turn.CurrentRound,
                Turn.TotalRounds));

            if (Turn.IsMatchOver)
            {
                events.Add(new MatchEndedEvent(Turn.WinnerPlayerIndex, Turn.P1Score, Turn.P2Score));
            }

            return events;
        }

        public uint ComputeBoardHash()
        {
            const uint fnvOffsetBasis = 2166136261u;
            const uint fnvPrime = 16777619u;

            uint hash = fnvOffsetBasis;
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    TileData tile = _grid[x, y];
                    hash ^= (uint)tile.TileId;
                    hash *= fnvPrime;
                    hash ^= (uint)tile.Color;
                    hash *= fnvPrime;
                    hash ^= (uint)tile.Special;
                    hash *= fnvPrime;
                }
            }

            hash ^= (uint)Turn.ActivePlayerIndex;
            hash *= fnvPrime;
            hash ^= (uint)Turn.MovesRemaining;
            hash *= fnvPrime;
            hash ^= (uint)Turn.P1Score;
            hash *= fnvPrime;
            hash ^= (uint)Turn.P2Score;
            hash *= fnvPrime;
            hash ^= (uint)Turn.CurrentRound;
            hash *= fnvPrime;
            hash ^= Turn.IsMatchOver ? 1u : 0u;
            hash *= fnvPrime;

            for (int p = 0; p < 2; p++)
            {
                hash ^= (uint)Turn.GetBoosterCharge(p, BoosterId.CrossCut);
                hash *= fnvPrime;
                hash ^= (uint)Turn.GetBoosterCharge(p, BoosterId.LineSweeper);
                hash *= fnvPrime;
            }

            return hash;
        }

        private void ResolveSpecialComboStep(
            int x1,
            int y1,
            int x2,
            int y2,
            SpecialType a,
            SpecialType b,
            List<BoardEvent> events)
        {
            const int cascadeStep = 1;
            var clearMask = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            var detonatedMask = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            var chainQueue = new Queue<(int x, int y, TokenColor color, SpecialType special)>(16);

            // Both combined specials are consumed and marked detonated so they do not double-fire.
            clearMask[x1, y1] = true;
            clearMask[x2, y2] = true;
            detonatedMask[x1, y1] = true;
            detonatedMask[x2, y2] = true;

            TokenColor anchorColor = _grid[x2, y2].Color;
            events.Add(new SpecialTriggeredEvent(cascadeStep, x2, y2, anchorColor, a, b));

            // Anchor combined effect at the swap destination (x2, y2).
            ApplyComboPattern(x2, y2, a, b, clearMask, detonatedMask, chainQueue);
            ProcessSpecialChainQueue(cascadeStep, clearMask, detonatedMask, chainQueue, events);

            EmitClearAndGravityStep(cascadeStep, clearMask, forgedList: null, events);
        }

        private void ApplyComboPattern(
            int cx,
            int cy,
            SpecialType a,
            SpecialType b,
            bool[,] clearMask,
            bool[,] detonatedMask,
            Queue<(int x, int y, TokenColor color, SpecialType special)> chainQueue)
        {
            // Normalize order so checks are symmetric.
            if ((int)a > (int)b)
            {
                SpecialType tmp = a;
                a = b;
                b = tmp;
            }

            // 1. Row + Row -> only 1 row (cy)
            if (a == SpecialType.LineHorizontal && b == SpecialType.LineHorizontal)
            {
                MarkRow(cy, clearMask, detonatedMask, chainQueue);
                return;
            }

            // 2. Col + Col -> only 1 column (cx)
            if (a == SpecialType.LineVertical && b == SpecialType.LineVertical)
            {
                MarkColumn(cx, clearMask, detonatedMask, chainQueue);
                return;
            }

            // 3. Row + Col -> both row (cy) AND column (cx)
            if (a == SpecialType.LineHorizontal && b == SpecialType.LineVertical)
            {
                MarkRow(cy, clearMask, detonatedMask, chainQueue);
                MarkColumn(cx, clearMask, detonatedMask, chainQueue);
                return;
            }

            // 4. Bomb + Bomb -> 4x4 blast
            if (a == SpecialType.Bomb && b == SpecialType.Bomb)
            {
                MarkArea4x4(cx, cy, clearMask, detonatedMask, chainQueue);
                return;
            }

            // 5. Bolt + Bolt -> 24 randomized pieces
            if (a == SpecialType.Bolt && b == SpecialType.Bolt)
            {
                MarkRandomBoltTargets(DoubleBoltClearCount, clearMask, detonatedMask, chainQueue);
                return;
            }

            // 6. Mixed combos stack both effects cleanly:
            ApplySingleSpecialEffect(cx, cy, a, clearMask, detonatedMask, chainQueue);
            ApplySingleSpecialEffect(cx, cy, b, clearMask, detonatedMask, chainQueue);
        }

        private void ResolveCascadeLoop(
            List<MatchGroup> matchGroups,
            int startingCascadeStep,
            int swapX1,
            int swapY1,
            int swapX2,
            int swapY2,
            ref bool forgedAnySpecial,
            List<BoardEvent> events,
            BoosterId excludedChargeBooster = BoosterId.None)
        {
            int cascadeStep = startingCascadeStep;
            while (matchGroups.Count > 0 && cascadeStep < MaxCascadeSteps)
            {
                cascadeStep++;
                bool isInitialSwapStep = cascadeStep == 1 && swapX1 >= 0;

                var clearMask = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
                var detonatedMask = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
                var chainQueue = new Queue<(int x, int y, TokenColor color, SpecialType special)>(16);
                var forgedList = new List<(int x, int y, TokenColor color, SpecialType special)>(4);

                for (int i = 0; i < matchGroups.Count; i++)
                {
                    MatchGroup group = matchGroups[i];
                    IReadOnlyList<(int x, int y)> cells = group.Cells;

                    for (int j = 0; j < cells.Count; j++)
                    {
                        (int cx, int cy) = cells[j];
                        MarkCellAndEnqueueSpecial(cx, cy, clearMask, detonatedMask, chainQueue);
                    }

                    SpecialType forgedType = DetermineForgedSpecial(group);
                    if (forgedType != SpecialType.None)
                    {
                        forgedAnySpecial = true;
                        (int sx, int sy) = ChooseForgeSpawnCell(group, isInitialSwapStep, swapX1, swapY1, swapX2, swapY2);
                        forgedList.Add((sx, sy, group.Color, forgedType));
                    }
                }

                // Detonate any matched specials + chain reactions (cycle-safe via detonatedMask).
                ProcessSpecialChainQueue(cascadeStep, clearMask, detonatedMask, chainQueue, events);

                EmitClearAndGravityStep(cascadeStep, clearMask, forgedList, events, excludedChargeBooster);
                matchGroups = MatchDetector.FindMatchGroups(_grid);
            }
        }

        private void EmitClearAndGravityStep(
            int cascadeStep,
            bool[,] clearMask,
            List<(int x, int y, TokenColor color, SpecialType special)> forgedList,
            List<BoardEvent> events,
            BoosterId excludedChargeBooster = BoosterId.None)
        {
            var clearedCells = new List<(int x, int y)>(24);
            int activePlayer = Turn.ActivePlayerIndex;
            BoosterId equippedBooster = Turn.GetEquippedBooster(activePlayer);
            TokenColor playerChargeColor = BoosterConfig.GetChargeColorForPlayer(activePlayer);
            int activeBoosterChargeGain = 0;

            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    if (clearMask[x, y] && _grid[x, y].TileId != 0)
                    {
                        if (_grid[x, y].Color == playerChargeColor)
                        {
                            activeBoosterChargeGain++;
                        }

                        clearedCells.Add((x, y));
                        _grid[x, y] = default;
                    }
                }
            }

            int pointsEarned = clearedCells.Count * BoardConstants.BasePointsPerTile;
            Turn.AddScore(pointsEarned);
            events.Add(new ClearEvent(cascadeStep, pointsEarned, clearedCells));

            if (equippedBooster != BoosterId.None
                && excludedChargeBooster != equippedBooster
                && activeBoosterChargeGain > 0)
            {
                if (Turn.AddBoosterCharge(activePlayer, equippedBooster, activeBoosterChargeGain))
                {
                    events.Add(new BoosterChargeChangedEvent(
                        activePlayer,
                        equippedBooster,
                        Turn.GetBoosterCharge(activePlayer, equippedBooster),
                        BoosterConfig.GetCost(equippedBooster)));
                }
            }

            // Spawn any forged specials at their origin cells BEFORE gravity runs so they drop naturally.
            if (forgedList != null)
            {
                for (int i = 0; i < forgedList.Count; i++)
                {
                    (int fx, int fy, TokenColor color, SpecialType special) = forgedList[i];
                    var forgedTile = new TileData(_nextTileId++, color, special);
                    _grid[fx, fy] = forgedTile;
                    events.Add(new SpecialForgedEvent(cascadeStep, fx, fy, forgedTile.TileId, color, special));
                }
            }

            List<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color, SpecialType special)> dropMoves =
                CollapseAndRefill();
            events.Add(new GravityDropEvent(cascadeStep, dropMoves));
        }

        private void FinalizeValidMove(List<BoardEvent> events, bool forgedAnySpecial)
        {
            FinalizeMove(events, consumeMove: true, forgedAnySpecial: forgedAnySpecial);
        }

        private void FinalizeMove(List<BoardEvent> events, bool consumeMove, bool forgedAnySpecial)
        {
            if (!HasAnyLegalSwap())
            {
                ReshuffleDeterministic();
                var reshuffledTiles = new List<(int x, int y, int tileId, TokenColor color, SpecialType special)>(
                    BoardConstants.BoardWidth * BoardConstants.BoardHeight);

                for (int x = 0; x < BoardConstants.BoardWidth; x++)
                {
                    for (int y = 0; y < BoardConstants.BoardHeight; y++)
                    {
                        TileData tile = _grid[x, y];
                        reshuffledTiles.Add((x, y, tile.TileId, tile.Color, tile.Special));
                    }
                }

                events.Add(new BoardReshuffledEvent(reshuffledTiles));
            }

            if (consumeMove)
            {
                bool bonusGranted = Turn.ConsumeMove(grantBonusMove: forgedAnySpecial);
                if (bonusGranted)
                {
                    events.Add(new BonusMoveGrantedEvent(Turn.ActivePlayerIndex, Turn.MovesRemaining));
                }
            }

            events.Add(new TurnChangedEvent(
                Turn.ActivePlayerIndex,
                Turn.MovesRemaining,
                Turn.P1Score,
                Turn.P2Score,
                Turn.CurrentRound,
                Turn.TotalRounds));

            if (Turn.IsMatchOver)
            {
                events.Add(new MatchEndedEvent(Turn.WinnerPlayerIndex, Turn.P1Score, Turn.P2Score));
            }
        }

        private void ProcessSpecialChainQueue(
            int cascadeStep,
            bool[,] clearMask,
            bool[,] detonatedMask,
            Queue<(int x, int y, TokenColor color, SpecialType special)> chainQueue,
            List<BoardEvent> events)
        {
            while (chainQueue.Count > 0)
            {
                (int sx, int sy, TokenColor color, SpecialType special) = chainQueue.Dequeue();
                events.Add(new SpecialTriggeredEvent(cascadeStep, sx, sy, color, special));
                ApplySingleSpecialEffect(sx, sy, special, clearMask, detonatedMask, chainQueue);
            }
        }

        private void ApplySingleSpecialEffect(
            int cx,
            int cy,
            SpecialType special,
            bool[,] clearMask,
            bool[,] detonatedMask,
            Queue<(int x, int y, TokenColor color, SpecialType special)> chainQueue)
        {
            switch (special)
            {
                case SpecialType.LineHorizontal:
                    MarkRow(cy, clearMask, detonatedMask, chainQueue);
                    break;
                case SpecialType.LineVertical:
                    MarkColumn(cx, clearMask, detonatedMask, chainQueue);
                    break;
                case SpecialType.Bomb:
                    MarkArea3x3(cx, cy, clearMask, detonatedMask, chainQueue);
                    break;
                case SpecialType.Bolt:
                    MarkRandomBoltTargets(SingleBoltClearCount, clearMask, detonatedMask, chainQueue);
                    break;
            }
        }

        private void MarkCellAndEnqueueSpecial(
            int x,
            int y,
            bool[,] clearMask,
            bool[,] detonatedMask,
            Queue<(int x, int y, TokenColor color, SpecialType special)> chainQueue)
        {
            if (!IsInBounds(x, y) || _grid[x, y].TileId == 0)
            {
                return;
            }

            clearMask[x, y] = true;

            SpecialType special = _grid[x, y].Special;
            if (special != SpecialType.None && !detonatedMask[x, y])
            {
                detonatedMask[x, y] = true;
                chainQueue.Enqueue((x, y, _grid[x, y].Color, special));
            }
        }

        private void MarkRow(
            int y,
            bool[,] clearMask,
            bool[,] detonatedMask,
            Queue<(int x, int y, TokenColor color, SpecialType special)> chainQueue)
        {
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                MarkCellAndEnqueueSpecial(x, y, clearMask, detonatedMask, chainQueue);
            }
        }

        private void MarkColumn(
            int x,
            bool[,] clearMask,
            bool[,] detonatedMask,
            Queue<(int x, int y, TokenColor color, SpecialType special)> chainQueue)
        {
            for (int y = 0; y < BoardConstants.BoardHeight; y++)
            {
                MarkCellAndEnqueueSpecial(x, y, clearMask, detonatedMask, chainQueue);
            }
        }

        private void MarkArea3x3(
            int cx,
            int cy,
            bool[,] clearMask,
            bool[,] detonatedMask,
            Queue<(int x, int y, TokenColor color, SpecialType special)> chainQueue)
        {
            for (int x = cx - 1; x <= cx + 1; x++)
            {
                for (int y = cy - 1; y <= cy + 1; y++)
                {
                    MarkCellAndEnqueueSpecial(x, y, clearMask, detonatedMask, chainQueue);
                }
            }
        }

        private void MarkArea4x4(
            int cx,
            int cy,
            bool[,] clearMask,
            bool[,] detonatedMask,
            Queue<(int x, int y, TokenColor color, SpecialType special)> chainQueue)
        {
            // Keep a full 4x4 window inside the 8x8 board even when triggered near an edge.
            int startX = Math.Max(0, Math.Min(BoardConstants.BoardWidth - 4, cx - 1));
            int startY = Math.Max(0, Math.Min(BoardConstants.BoardHeight - 4, cy - 1));

            for (int x = startX; x < startX + 4; x++)
            {
                for (int y = startY; y < startY + 4; y++)
                {
                    MarkCellAndEnqueueSpecial(x, y, clearMask, detonatedMask, chainQueue);
                }
            }
        }

        private void MarkRandomBoltTargets(
            int count,
            bool[,] clearMask,
            bool[,] detonatedMask,
            Queue<(int x, int y, TokenColor color, SpecialType special)> chainQueue)
        {
            // Collect remaining uncleared candidates in canonical (x = 0..7, y = 0..7) order.
            var candidates = new List<(int x, int y)>(64);
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    if (_grid[x, y].TileId != 0 && !clearMask[x, y])
                    {
                        candidates.Add((x, y));
                    }
                }
            }

            int picks = Math.Min(count, candidates.Count);
            for (int i = 0; i < picks; i++)
            {
                int j = _rng.Next(i, candidates.Count);
                (int tx, int ty) = candidates[j];
                candidates[j] = candidates[i];
                MarkCellAndEnqueueSpecial(tx, ty, clearMask, detonatedMask, chainQueue);
            }
        }

        private static SpecialType DetermineForgedSpecial(MatchGroup group)
        {
            switch (group.Shape)
            {
                case MatchShape.Line4:
                    return group.IsHorizontalLine ? SpecialType.LineHorizontal : SpecialType.LineVertical;
                case MatchShape.LOrTShape:
                    return SpecialType.Bomb;
                case MatchShape.Line5Plus:
                    return SpecialType.Bolt;
                default:
                    return SpecialType.None;
            }
        }

        private static (int x, int y) ChooseForgeSpawnCell(
            MatchGroup group,
            bool isInitialSwapStep,
            int swapX1,
            int swapY1,
            int swapX2,
            int swapY2)
        {
            IReadOnlyList<(int x, int y)> cells = group.Cells;
            if (isInitialSwapStep)
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    if (cells[i].x == swapX2 && cells[i].y == swapY2) return (swapX2, swapY2);
                }

                for (int i = 0; i < cells.Count; i++)
                {
                    if (cells[i].x == swapX1 && cells[i].y == swapY1) return (swapX1, swapY1);
                }
            }

            return cells[0];
        }

        private void SwapCells(int x1, int y1, int x2, int y2)
        {
            TileData temp = _grid[x1, y1];
            _grid[x1, y1] = _grid[x2, y2];
            _grid[x2, y2] = temp;
        }

        private List<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color, SpecialType special)> CollapseAndRefill()
        {
            var moves = new List<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color, SpecialType special)>(24);

            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                int writeY = 0;

                for (int readY = 0; readY < BoardConstants.BoardHeight; readY++)
                {
                    TileData tile = _grid[x, readY];
                    if (tile.TileId == 0)
                    {
                        continue;
                    }

                    if (writeY != readY)
                    {
                        _grid[x, writeY] = tile;
                        _grid[x, readY] = default;
                        moves.Add((x, readY, x, writeY, tile.TileId, tile.Color, tile.Special));
                    }

                    writeY++;
                }

                int spawnIndex = 0;
                for (int fillY = writeY; fillY < BoardConstants.BoardHeight; fillY++)
                {
                    TokenColor color = NextRefillColor(x, fillY);
                    var spawned = new TileData(_nextTileId++, color, SpecialType.None);
                    _grid[x, fillY] = spawned;

                    int fromY = BoardConstants.BoardHeight + spawnIndex;
                    spawnIndex++;
                    moves.Add((x, fromY, x, fillY, spawned.TileId, spawned.Color, SpecialType.None));
                }
            }

            return moves;
        }

        private TokenColor NextUniformColor()
        {
            return (TokenColor)_rng.Next(BoardConstants.ColorCount);
        }

        /// <summary>
        /// Refill color selector.
        /// PvP Fairness Wall: when IsPvP == true, refills are strictly uniform and un-rigged.
        /// When IsPvP == false (vs Bot / Solo), applies only a subtle blowout-prevention nudge
        /// (~70-75% weaker than early tuning and gated behind a wide +/-28..35 pt deadzone) so
        /// strong players still decisively beat lower-trophy bots while extreme snowballs stay rare.
        /// Fully deterministic via seeded _rng in canonical (x, y) traversal order.
        /// </summary>
        private TokenColor NextRefillColor(int x, int fillY)
        {
            if (IsPvP || Turn == null)
            {
                return NextUniformColor();
            }

            int activePlayer = Turn.ActivePlayerIndex;
            int activeScore = activePlayer == 0 ? Turn.P1Score : Turn.P2Score;
            int opponentScore = activePlayer == 0 ? Turn.P2Score : Turn.P1Score;
            int trailingDelta = opponentScore - activeScore;

            // Wide uniform deadzone: stay 100% uniform unless a large blowout is underway.
            if (trailingDelta >= -35 && trailingDelta <= 28)
            {
                return NextUniformColor();
            }

            double[] weights = { 1.0, 1.0, 1.0, 1.0, 1.0, 1.0 };

            if (trailingDelta > 28)
            {
                // Subtle blowout nudge: ramps slowly from 0 at +28 deficit to 1.0 at +88 deficit.
                double strength = (trailingDelta - 28.0) / 60.0;
                if (strength > 1.0) strength = 1.0;

                // 1. Subtle neighbor-color nudge (~74% weaker than previous 1.45 / 1.15 / 1.25 weights).
                if (fillY > 0 && _grid[x, fillY - 1].TileId != 0)
                {
                    int belowColor = (int)_grid[x, fillY - 1].Color;
                    weights[belowColor] += 0.38 * strength;

                    if (fillY > 1
                        && _grid[x, fillY - 2].TileId != 0
                        && (int)_grid[x, fillY - 2].Color == belowColor)
                    {
                        weights[belowColor] += 0.28 * strength;
                    }
                }

                if (x > 0 && _grid[x - 1, fillY].TileId != 0)
                {
                    int leftColor = (int)_grid[x - 1, fillY].Color;
                    weights[leftColor] += 0.32 * strength;
                }

                // 2. Subtle booster-charge color nudge (~72% weaker than previous 0.90 weight).
                BoosterId equipped = Turn.GetEquippedBooster(activePlayer);
                if (equipped != BoosterId.None && !Turn.IsBoosterReady(activePlayer, equipped))
                {
                    int chargeColor = (int)BoosterConfig.GetChargeColorForPlayer(activePlayer);
                    weights[chargeColor] += 0.25 * strength;
                }
            }
            else
            {
                // Leading player by >35 pts: very mild anti-snowball dampener (~69% weaker than previous 0.65).
                double leadStrength = (-trailingDelta - 35.0) / 65.0;
                if (leadStrength > 1.0) leadStrength = 1.0;

                if (fillY > 1
                    && _grid[x, fillY - 1].TileId != 0
                    && _grid[x, fillY - 2].TileId != 0
                    && _grid[x, fillY - 1].Color == _grid[x, fillY - 2].Color)
                {
                    int streakColor = (int)_grid[x, fillY - 1].Color;
                    weights[streakColor] = Math.Max(0.80, weights[streakColor] - (0.20 * leadStrength));
                }

                if (x > 1
                    && _grid[x - 1, fillY].TileId != 0
                    && _grid[x - 2, fillY].TileId != 0
                    && _grid[x - 1, fillY].Color == _grid[x - 2, fillY].Color)
                {
                    int streakColor = (int)_grid[x - 1, fillY].Color;
                    weights[streakColor] = Math.Max(0.80, weights[streakColor] - (0.20 * leadStrength));
                }
            }

            double totalWeight = 0.0;
            for (int c = 0; c < BoardConstants.ColorCount; c++)
            {
                totalWeight += weights[c];
            }

            double roll = _rng.NextDouble() * totalWeight;
            double cumulative = 0.0;
            for (int c = 0; c < BoardConstants.ColorCount; c++)
            {
                cumulative += weights[c];
                if (roll <= cumulative)
                {
                    return (TokenColor)c;
                }
            }

            return (TokenColor)(BoardConstants.ColorCount - 1);
        }

        private void ReshuffleDeterministic()
        {
            InitializeBoard();
        }

        private void InitializeBoard()
        {
            const int maxAttempts = 32;

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                FillWithoutInitialMatches();
                if (HasAnyLegalSwap())
                {
                    return;
                }
            }

            TokenColor colorA = _grid[0, 0].Color;
            TokenColor colorB = (TokenColor)(((int)colorA + 1) % BoardConstants.ColorCount);
            TokenColor colorC = (TokenColor)(((int)colorA + 2) % BoardConstants.ColorCount);

            _grid[0, 0] = new TileData(_grid[0, 0].TileId, colorA, SpecialType.None);
            _grid[1, 0] = new TileData(_grid[1, 0].TileId, colorA, SpecialType.None);
            _grid[2, 0] = new TileData(_grid[2, 0].TileId, colorB, SpecialType.None);
            _grid[2, 1] = new TileData(_grid[2, 1].TileId, colorA, SpecialType.None);

            _grid[3, 0] = new TileData(_grid[3, 0].TileId, colorC, SpecialType.None);
            _grid[0, 1] = new TileData(_grid[0, 1].TileId, colorC, SpecialType.None);
            _grid[1, 1] = new TileData(_grid[1, 1].TileId, colorB, SpecialType.None);
            _grid[2, 2] = new TileData(_grid[2, 2].TileId, colorC, SpecialType.None);
        }

        private void FillWithoutInitialMatches()
        {
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    TokenColor color = PickNonMatchingInitialColor(x, y);
                    _grid[x, y] = new TileData(_nextTileId++, color, SpecialType.None);
                }
            }
        }

        private TokenColor PickNonMatchingInitialColor(int x, int y)
        {
            int forbiddenHorizontal = -1;
            if (x >= 2 && _grid[x - 1, y].Color == _grid[x - 2, y].Color)
            {
                forbiddenHorizontal = (int)_grid[x - 1, y].Color;
            }

            int forbiddenVertical = -1;
            if (y >= 2 && _grid[x, y - 1].Color == _grid[x, y - 2].Color)
            {
                forbiddenVertical = (int)_grid[x, y - 1].Color;
            }

            Span<int> candidates = stackalloc int[BoardConstants.ColorCount];
            int count = 0;
            for (int c = 0; c < BoardConstants.ColorCount; c++)
            {
                if (c != forbiddenHorizontal && c != forbiddenVertical)
                {
                    candidates[count++] = c;
                }
            }

            int chosenIndex = _rng.Next(count);
            return (TokenColor)candidates[chosenIndex];
        }

        private bool IsSwapLegal(int x1, int y1, int x2, int y2)
        {
            if (_grid[x1, y1].Special != SpecialType.None && _grid[x2, y2].Special != SpecialType.None)
            {
                return true;
            }

            return WouldSwapCreateMatch(x1, y1, x2, y2);
        }

        private bool WouldSwapCreateMatch(int x1, int y1, int x2, int y2)
        {
            if (_grid[x1, y1].Color == _grid[x2, y2].Color)
            {
                return false;
            }

            TileData temp = _grid[x1, y1];
            _grid[x1, y1] = _grid[x2, y2];
            _grid[x2, y2] = temp;

            bool createsMatch = HasMatchAt(x1, y1) || HasMatchAt(x2, y2);

            _grid[x2, y2] = _grid[x1, y1];
            _grid[x1, y1] = temp;

            return createsMatch;
        }

        private bool HasMatchAt(int x, int y)
        {
            TokenColor color = _grid[x, y].Color;

            int horizontal = 1;
            for (int ix = x - 1; ix >= 0 && _grid[ix, y].Color == color; ix--) horizontal++;
            for (int ix = x + 1; ix < BoardConstants.BoardWidth && _grid[ix, y].Color == color; ix++) horizontal++;
            if (horizontal >= 3)
            {
                return true;
            }

            int vertical = 1;
            for (int iy = y - 1; iy >= 0 && _grid[x, iy].Color == color; iy--) vertical++;
            for (int iy = y + 1; iy < BoardConstants.BoardHeight && _grid[x, iy].Color == color; iy++) vertical++;
            return vertical >= 3;
        }
    }
}
