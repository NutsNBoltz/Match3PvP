using System;
using System.Collections.Generic;

namespace Match3PvP.Core
{
    /// <summary>
    /// Headless, deterministic 8x8 shared board state owned strictly by Core/.
    /// Coordinates follow (0, 0) = bottom-left, x in [0, 7], y in [0, 7].
    /// </summary>
    public sealed class BoardState
    {
        private const int MaxCascadeSteps = 32;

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
        /// Test-only / deterministic setup constructor for injecting a fixed 8x8 color layout.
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
                    _grid[x, y] = new TileData(_nextTileId++, initialColors[x, y]);
                }
            }
        }

        /// <summary>
        /// Returns true when (x, y) is inside the 8x8 board bounds.
        /// </summary>
        public static bool IsInBounds(int x, int y)
        {
            return x >= 0 && x < BoardConstants.BoardWidth
                && y >= 0 && y < BoardConstants.BoardHeight;
        }

        /// <summary>
        /// Read-only cell accessor for View/ snapshots and headless tests.
        /// </summary>
        public TileData GetTile(int x, int y)
        {
            if (!IsInBounds(x, y))
            {
                throw new ArgumentOutOfRangeException($"Cell ({x}, {y}) is outside board bounds.");
            }

            return _grid[x, y];
        }

        /// <summary>
        /// Returns a detached copy of the current 8x8 grid for read-only View/ projection.
        /// </summary>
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

        /// <summary>
        /// Returns true if any horizontal or vertical 3-in-a-row currently exists.
        /// </summary>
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
        /// Returns true if at least one adjacent swap produces a 3-in-a-row match.
        /// </summary>
        public bool HasAnyLegalSwap()
        {
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    if (x + 1 < BoardConstants.BoardWidth && WouldSwapCreateMatch(x, y, x + 1, y))
                    {
                        return true;
                    }

                    if (y + 1 < BoardConstants.BoardHeight && WouldSwapCreateMatch(x, y, x, y + 1))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Attempts an adjacent swap and resolves the full cascade synchronously into an ordered BoardEvent list.
        /// Out-of-bounds or non-adjacent coordinates return an empty list without mutating state.
        /// </summary>
        public List<BoardEvent> TrySwap(int x1, int y1, int x2, int y2)
        {
            var events = new List<BoardEvent>(8);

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

            // Perform tentative swap.
            SwapCells(x1, y1, x2, y2);

            List<MatchGroup> matchGroups = MatchDetector.FindMatchGroups(_grid);
            if (matchGroups.Count == 0)
            {
                // Invalid swap: restore board untouched and do NOT decrement moves.
                SwapCells(x1, y1, x2, y2);
                events.Add(new InvalidSwapEvent(x1, y1, x2, y2));
                return events;
            }

            events.Add(new SwapEvent(x1, y1, x2, y2));

            int cascadeStep = 0;
            while (matchGroups.Count > 0 && cascadeStep < MaxCascadeSteps)
            {
                cascadeStep++;

                List<(int x, int y)> clearedCells = MatchDetector.CollectDeduplicatedCells(matchGroups);
                int pointsEarned = clearedCells.Count * BoardConstants.BasePointsPerTile;
                Turn.AddScore(pointsEarned);

                for (int i = 0; i < clearedCells.Count; i++)
                {
                    (int cx, int cy) = clearedCells[i];
                    _grid[cx, cy] = default; // TileId == 0 marks empty cell
                }

                events.Add(new ClearEvent(cascadeStep, pointsEarned, clearedCells));

                List<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color)> dropMoves =
                    CollapseAndRefill();
                events.Add(new GravityDropEvent(cascadeStep, dropMoves));

                matchGroups = MatchDetector.FindMatchGroups(_grid);
            }

            // Deadlock guard: ensure at least one legal swap exists before ending the move.
            if (!HasAnyLegalSwap())
            {
                ReshuffleDeterministic();
                var reshuffledTiles = new List<(int x, int y, int tileId, TokenColor color)>(
                    BoardConstants.BoardWidth * BoardConstants.BoardHeight);

                for (int x = 0; x < BoardConstants.BoardWidth; x++)
                {
                    for (int y = 0; y < BoardConstants.BoardHeight; y++)
                    {
                        TileData tile = _grid[x, y];
                        reshuffledTiles.Add((x, y, tile.TileId, tile.Color));
                    }
                }

                events.Add(new BoardReshuffledEvent(reshuffledTiles));
            }

            Turn.ConsumeMove();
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

        /// <summary>
        /// Computes a deterministic 32-bit FNV-1a hash of the current grid and turn state for sync checks.
        /// </summary>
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

            return hash;
        }

        private void SwapCells(int x1, int y1, int x2, int y2)
        {
            TileData temp = _grid[x1, y1];
            _grid[x1, y1] = _grid[x2, y2];
            _grid[x2, y2] = temp;
        }

        private List<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color)> CollapseAndRefill()
        {
            var moves = new List<(int fromX, int fromY, int toX, int toY, int tileId, TokenColor color)>(24);

            // Strict canonical traversal: columns x = 0..7, rows y = 0..7.
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                int writeY = 0;

                // 1. Drop surviving tiles downward preserving their TileId.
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
                        moves.Add((x, readY, x, writeY, tile.TileId, tile.Color));
                    }

                    writeY++;
                }

                // 2. Refill empty top slots from above the board (fromY = BoardHeight + spawnIndex).
                int spawnIndex = 0;
                for (int fillY = writeY; fillY < BoardConstants.BoardHeight; fillY++)
                {
                    TokenColor color = NextUniformColor();
                    var spawned = new TileData(_nextTileId++, color);
                    _grid[x, fillY] = spawned;

                    int fromY = BoardConstants.BoardHeight + spawnIndex;
                    spawnIndex++;
                    moves.Add((x, fromY, x, fillY, spawned.TileId, spawned.Color));
                }
            }

            return moves;
        }

        private TokenColor NextUniformColor()
        {
            // PvP fairness wall: strictly uniform across all 6 base colors.
            return (TokenColor)_rng.Next(BoardConstants.ColorCount);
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

            // Deterministic constructive fallback guarantees at least one legal swap
            // without introducing an immediate 3-in-a-row:
            // (0,0)=A, (1,0)=A, (2,0)=B, (2,1)=A -> swapping (2,0) and (2,1) makes a horizontal 3-match.
            TokenColor colorA = _grid[0, 0].Color;
            TokenColor colorB = (TokenColor)(((int)colorA + 1) % BoardConstants.ColorCount);
            TokenColor colorC = (TokenColor)(((int)colorA + 2) % BoardConstants.ColorCount);

            _grid[0, 0] = new TileData(_grid[0, 0].TileId, colorA);
            _grid[1, 0] = new TileData(_grid[1, 0].TileId, colorA);
            _grid[2, 0] = new TileData(_grid[2, 0].TileId, colorB);
            _grid[2, 1] = new TileData(_grid[2, 1].TileId, colorA);

            // Prevent accidental matches with neighbors of the fallback cells.
            _grid[3, 0] = new TileData(_grid[3, 0].TileId, colorC);
            _grid[0, 1] = new TileData(_grid[0, 1].TileId, colorC);
            _grid[1, 1] = new TileData(_grid[1, 1].TileId, colorB);
            _grid[2, 2] = new TileData(_grid[2, 2].TileId, colorC);
        }

        private void FillWithoutInitialMatches()
        {
            // Canonical traversal order (x = 0..7, y = 0..7) for cross-platform RNG parity.
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    TokenColor color = PickNonMatchingInitialColor(x, y);
                    _grid[x, y] = new TileData(_nextTileId++, color);
                }
            }
        }

        private TokenColor PickNonMatchingInitialColor(int x, int y)
        {
            // At most two colors can be forbidden (from x-1/x-2 and y-1/y-2), leaving >= 4 valid choices.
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
