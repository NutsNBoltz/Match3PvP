using System.Collections.Generic;
using Match3PvP.Core;
using NUnit.Framework;

namespace Match3PvP.Core.Tests
{
    public sealed class BoardStateSpawnTests
    {
        [Test]
        public void InitialSpawn_Across150Seeds_HasZeroMatchesAndAtLeastOneLegalSwap()
        {
            for (int seed = 0; seed < 150; seed++)
            {
                var board = new BoardState(seed, isPvP: true);

                Assert.IsFalse(board.HasAnyMatch(), $"Seed {seed} spawned with an initial 3-in-a-row match.");
                Assert.IsTrue(board.HasAnyLegalSwap(), $"Seed {seed} spawned with zero legal swaps.");
            }
        }

        [Test]
        public void InitialSpawn_AssignsUniqueTileIdsAndValidColors()
        {
            var board = new BoardState(42, isPvP: true);
            var seenIds = new HashSet<int>();

            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    TileData tile = board.GetTile(x, y);
                    Assert.IsTrue(seenIds.Add(tile.TileId), $"Duplicate TileId {tile.TileId} at ({x}, {y}).");
                    Assert.GreaterOrEqual((int)tile.Color, 0);
                    Assert.Less((int)tile.Color, BoardConstants.ColorCount);
                }
            }

            Assert.AreEqual(BoardConstants.BoardWidth * BoardConstants.BoardHeight, seenIds.Count);
        }

        [Test]
        public void InitialSpawn_SameSeed_ProducesIdenticalGridAndHash()
        {
            var boardA = new BoardState(98765, isPvP: true);
            var boardB = new BoardState(98765, isPvP: true);

            Assert.AreEqual(boardA.ComputeBoardHash(), boardB.ComputeBoardHash());

            for (int x = 0; x < BoardConstants.BoardWidth; x++)
            {
                for (int y = 0; y < BoardConstants.BoardHeight; y++)
                {
                    TileData a = boardA.GetTile(x, y);
                    TileData b = boardB.GetTile(x, y);
                    Assert.AreEqual(a.TileId, b.TileId);
                    Assert.AreEqual(a.Color, b.Color);
                }
            }
        }
    }
}
