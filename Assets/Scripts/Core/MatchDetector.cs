using System.Collections.Generic;

namespace Match3PvP.Core
{
    /// <summary>
    /// Classifies detected match geometry so Phase 2 special-piece forging can plug in cleanly
    /// without rewriting match detection. Slice 0 clears all shapes uniformly.
    /// </summary>
    public enum MatchShape : byte
    {
        Line3 = 0,
        Line4 = 1,
        Line5Plus = 2,
        LOrTShape = 3
    }

    /// <summary>
    /// A connected, deduplicated group of matched cells sharing a single TokenColor.
    /// </summary>
    public sealed class MatchGroup
    {
        public TokenColor Color { get; }
        public MatchShape Shape { get; }
        public bool IsHorizontalLine { get; }
        public IReadOnlyList<(int x, int y)> Cells { get; }

        public MatchGroup(TokenColor color, MatchShape shape, bool isHorizontalLine, IReadOnlyList<(int x, int y)> cells)
        {
            Color = color;
            Shape = shape;
            IsHorizontalLine = isHorizontalLine;
            Cells = cells;
        }
    }

    /// <summary>
    /// Pure, deterministic match detector for the 8x8 grid.
    /// Detects 3-matches, 4-matches, straight 5+-matches, and overlapping L/T/Cross 5+ shapes,
    /// deduplicating all intersecting cells in canonical (x ascending, y ascending) order.
    /// </summary>
    public static class MatchDetector
    {
        private struct Run
        {
            public TokenColor Color;
            public int StartX;
            public int StartY;
            public int Length;
            public bool IsHorizontal;
        }

        /// <summary>
        /// Scans the 8x8 grid and returns all connected, deduplicated MatchGroups.
        /// </summary>
        public static List<MatchGroup> FindMatchGroups(TileData[,] grid)
        {
            var runs = new List<Run>(16);

            // 1. Horizontal runs (y = 0..7, x = 0..7)
            for (int y = 0; y < BoardConstants.BoardHeight; y++)
            {
                int x = 0;
                while (x < BoardConstants.BoardWidth)
                {
                    if (grid[x, y].TileId == 0)
                    {
                        x++;
                        continue;
                    }

                    TokenColor color = grid[x, y].Color;
                    int runEnd = x + 1;
                    while (runEnd < BoardConstants.BoardWidth
                        && grid[runEnd, y].TileId != 0
                        && grid[runEnd, y].Color == color)
                    {
                        runEnd++;
                    }

                    int length = runEnd - x;
                    if (length >= 3)
                    {
                        runs.Add(new Run
                        {
                            Color = color,
                            StartX = x,
                            StartY = y,
                            Length = length,
                            IsHorizontal = true
                        });
                    }

                    x = runEnd;
                }
            }

            // 2. Vertical runs (x = 0..7, y = 0..7)
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                int y = 0;
                while (y < BoardConstants.BoardHeight)
                {
                    if (grid[x, y].TileId == 0)
                    {
                        y++;
                        continue;
                    }

                    TokenColor color = grid[x, y].Color;
                    int runEnd = y + 1;
                    while (runEnd < BoardConstants.BoardHeight
                        && grid[x, runEnd].TileId != 0
                        && grid[x, runEnd].Color == color)
                    {
                        runEnd++;
                    }

                    int length = runEnd - y;
                    if (length >= 3)
                    {
                        runs.Add(new Run
                        {
                            Color = color,
                            StartX = x,
                            StartY = y,
                            Length = length,
                            IsHorizontal = false
                        });
                    }

                    y = runEnd;
                }
            }

            if (runs.Count == 0)
            {
                return new List<MatchGroup>(0);
            }

            // 3. Merge overlapping runs of the same color into connected MatchGroups (L, T, Cross).
            // Track horizontal and vertical membership per cell for exact shape classification.
            var horizMask = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            var vertMask = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            var matchedMask = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];

            for (int i = 0; i < runs.Count; i++)
            {
                Run r = runs[i];
                for (int k = 0; k < r.Length; k++)
                {
                    int cx = r.IsHorizontal ? r.StartX + k : r.StartX;
                    int cy = r.IsHorizontal ? r.StartY : r.StartY + k;
                    matchedMask[cx, cy] = true;
                    if (r.IsHorizontal) horizMask[cx, cy] = true;
                    else vertMask[cx, cy] = true;
                }
            }

            var visited = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            var groups = new List<MatchGroup>(runs.Count);
            var queue = new Queue<(int x, int y)>(16);

            // Traverse in strict canonical order (x = 0..7, y = 0..7).
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    if (!matchedMask[x, y] || visited[x, y])
                    {
                        continue;
                    }

                    TokenColor color = grid[x, y].Color;
                    var cells = new List<(int x, int y)>(8);
                    bool hasHorizontal = false;
                    bool hasVertical = false;

                    visited[x, y] = true;
                    queue.Enqueue((x, y));

                    while (queue.Count > 0)
                    {
                        (int cx, int cy) = queue.Dequeue();
                        cells.Add((cx, cy));
                        if (horizMask[cx, cy]) hasHorizontal = true;
                        if (vertMask[cx, cy]) hasVertical = true;

                        // Check 4 orthogonal neighbors of the same matched color.
                        TryEnqueueNeighbor(cx + 1, cy, color, grid, matchedMask, visited, queue);
                        TryEnqueueNeighbor(cx - 1, cy, color, grid, matchedMask, visited, queue);
                        TryEnqueueNeighbor(cx, cy + 1, color, grid, matchedMask, visited, queue);
                        TryEnqueueNeighbor(cx, cy - 1, color, grid, matchedMask, visited, queue);
                    }

                    // Sort cells deterministically (x ascending, then y ascending).
                    cells.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));

                    MatchShape shape = ClassifyShape(cells.Count, hasHorizontal, hasVertical);
                    groups.Add(new MatchGroup(color, shape, hasHorizontal && !hasVertical, cells));
                }
            }

            return groups;
        }

        /// <summary>
        /// Collects all unique matched cells across all MatchGroups in canonical (x asc, y asc) order.
        /// </summary>
        public static List<(int x, int y)> CollectDeduplicatedCells(IReadOnlyList<MatchGroup> groups)
        {
            var mask = new bool[BoardConstants.BoardWidth, BoardConstants.BoardHeight];
            for (int i = 0; i < groups.Count; i++)
            {
                IReadOnlyList<(int x, int y)> groupCells = groups[i].Cells;
                for (int j = 0; j < groupCells.Count; j++)
                {
                    (int x, int y) = groupCells[j];
                    mask[x, y] = true;
                }
            }

            var result = new List<(int x, int y)>(16);
            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    if (mask[x, y])
                    {
                        result.Add((x, y));
                    }
                }
            }

            return result;
        }

        private static MatchShape ClassifyShape(int cellCount, bool hasHorizontal, bool hasVertical)
        {
            if (hasHorizontal && hasVertical)
            {
                return MatchShape.LOrTShape;
            }

            if (cellCount >= 5)
            {
                return MatchShape.Line5Plus;
            }

            if (cellCount == 4)
            {
                return MatchShape.Line4;
            }

            return MatchShape.Line3;
        }

        private static void TryEnqueueNeighbor(
            int nx,
            int ny,
            TokenColor color,
            TileData[,] grid,
            bool[,] matchedMask,
            bool[,] visited,
            Queue<(int x, int y)> queue)
        {
            if (!BoardState.IsInBounds(nx, ny))
            {
                return;
            }

            if (visited[nx, ny] || !matchedMask[nx, ny])
            {
                return;
            }

            if (grid[nx, ny].Color != color)
            {
                return;
            }

            visited[nx, ny] = true;
            queue.Enqueue((nx, ny));
        }
    }
}
