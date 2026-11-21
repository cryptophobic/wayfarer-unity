using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wayfarer.View;
using Wayfarer.World;

namespace Wayfarer.Tests
{
    // The same invariants the Python side guarantees (CLAUDE.md, "Design rules"), checked on
    // what Unity reads, so a format drift or a coordinate mistake shows up here first.
    public class WorldLoaderTests
    {
        const string WorldPath = "Assets/Wayfarer/Worlds/world_42.json";
        static string json;
        WorldData w;

        [OneTimeSetUp] public void ReadFile() => json = File.ReadAllText(WorldPath);
        [SetUp] public void Parse() => w = WorldLoader.Parse(json);

        [Test]
        public void ReadsHeaderAndCounts()
        {
            Assert.AreEqual(42, w.Seed);
            Assert.AreEqual(180, w.Width);
            Assert.AreEqual(132, w.Height);
            Assert.AreEqual(w.Width * w.Height, w.Tiles.Length);
            Assert.AreEqual(26, w.Regions.Count);
            Assert.AreEqual(29, w.Doors.Count);
            Assert.AreEqual(6, w.Items.Count);
            Assert.AreEqual(5, w.Npcs.Count);
            Assert.AreEqual("Конюшиновий луг", w.Regions[0].NameUk);
        }

        [Test]
        public void SpawnAndGoalAreInStartAndFinish()
        {
            Assert.IsTrue(w.IsWalkable(w.Spawn.x, w.Spawn.y));
            Assert.AreEqual(w.StartRegion, w.RegionAt(w.Spawn.x, w.Spawn.y));
            Assert.AreEqual("tower door", w.MaterialAt(w.Goal.x, w.Goal.y).Name);
            Assert.AreEqual(w.FinishRegion, w.RegionAt(w.Goal.x, w.Goal.y));
        }

        [Test]
        public void DoorsAreTwoByTwoDoorTilesInWalls()
        {
            foreach (var d in w.Doors)
                for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    int x = d.Tile.x + dx, y = d.Tile.y + dy;
                    Assert.AreEqual("door", w.MaterialAt(x, y).Name, $"door {d.Id} at {x},{y}");
                    Assert.AreEqual(WorldData.Wall, w.RegionAt(x, y), $"door {d.Id} at {x},{y}");
                }
        }

        [Test]
        public void ItemsAndNpcsStandOnWalkableTilesOfTheirRegion()
        {
            void Check(string what, int region, Vector2Int t)
            {
                for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    Assert.IsTrue(w.IsWalkable(t.x + dx, t.y + dy), what);
                    Assert.AreEqual(region, w.RegionAt(t.x + dx, t.y + dy), what);
                }
            }
            foreach (var it in w.Items) Check(it.Name, it.Region, it.Tile);
            foreach (var n in w.Npcs) Check(n.Name, n.Region, n.Tile);
        }

        [Test]
        public void RegionsMeetOnlyThroughDoors()
        {
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                if (!w.IsWalkable(x, y)) continue;
                int r = w.RegionAt(x, y);
                foreach (var (nx, ny) in new[] { (x + 1, y), (x, y + 1) })
                {
                    if (!w.IsWalkable(nx, ny)) continue;
                    int rn = w.RegionAt(nx, ny);
                    if (r != rn && r != WorldData.Wall && rn != WorldData.Wall)
                        Assert.Fail($"walkable {x},{y} (region {r}) touches {nx},{ny} (region {rn})");
                }
                if (r == WorldData.Wall)
                    Assert.AreEqual("door", w.MaterialAt(x, y).Name, $"walkable wall tile {x},{y}");
            }
        }

        [Test]
        public void CoordinateMappingFlipsYAndRoundTrips()
        {
            // Tile (0,0) is the north-west corner: small X, large Z.
            var nw = w.TileCenter(0, 0);
            Assert.AreEqual(0.5f, nw.x, 1e-5);
            Assert.AreEqual(w.Height - 0.5f, nw.z, 1e-5);
            for (int y = 0; y < w.Height; y += 7)
            for (int x = 0; x < w.Width; x += 5)
                Assert.AreEqual(new Vector2Int(x, y), w.ToTile(w.TileCenter(x, y)));
        }

        [Test]
        public void RejectsUnknownVersion()
        {
            var e = Assert.Throws<WorldFormatException>(() => WorldLoader.Parse(json.Replace("\"version\": 1", "\"version\": 99")));
            StringAssert.Contains("version 99", e.Message);
        }

        [Test]
        public void ReportsEveryProblemAtOnce()
        {
            var bad = json.Replace("\"format\": \"wayfarer-world\"", "\"format\": \"other\"")
                          .Replace("\"tileWidth\": 180", "\"tileWidth\": 181");
            var e = Assert.Throws<WorldFormatException>(() => WorldLoader.Parse(bad));
            Assert.GreaterOrEqual(e.Problems.Count, 2, e.Message);
        }

        [Test]
        public void TerrainChunksCoverTheMap()
        {
            var atlas = new ColorAtlas();
            var chunks = TerrainMesher.Build(w, 32, (x, y) => w.MaterialAt(x, y).Walkable ? 0f : 1f,
                (x, y) => new Color32((byte)w.Tiles[w.Index(x, y)], 0, 0, 255), atlas);
            Assert.AreEqual(6 * 5, chunks.Count);   // ceil(180/32) x ceil(132/32)
            int area = 0;
            foreach (var (mesh, rect) in chunks)
            {
                area += rect.width * rect.height;
                Assert.GreaterOrEqual(mesh.vertexCount, rect.width * rect.height * 4);
                var b = mesh.bounds;
                Assert.GreaterOrEqual(b.min.x, rect.xMin - 1e-4f);
                Assert.LessOrEqual(b.max.x, rect.xMax + 1e-4f);
                Object.DestroyImmediate(mesh);
            }
            Assert.AreEqual(w.Width * w.Height, area);
        }
    }
}
