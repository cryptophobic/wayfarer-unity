using System;
using System.Collections.Generic;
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
        const string Folder = "Assets/Wayfarer/Worlds/world_42";
        static Dictionary<string, string> docs;   // file name -> text
        WorldData w;

        [OneTimeSetUp]
        public void ReadFiles()
        {
            docs = new Dictionary<string, string>();
            foreach (var f in Directory.GetFiles(Folder, "*.json"))
                docs[Path.GetFileName(f)] = File.ReadAllText(f);
        }

        [SetUp] public void Load() => w = WorldLoader.LoadFolder(Folder);

        /// Load with one document's text changed.
        static WorldData LoadWith(string file, Func<string, string> change)
        {
            string Read(string name) => !docs.TryGetValue(name, out var t) ? null : name == file ? change(t) : t;
            return WorldLoader.Load(Read("manifest.json"), Read);
        }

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
            var e = Assert.Throws<WorldFormatException>(() =>
                LoadWith("geometry.json", t => t.Replace("\"version\": 1", "\"version\": 99")));
            StringAssert.Contains("geometry: version 99", e.Message);
        }

        [Test]
        public void ReportsEveryProblemAtOnce()
        {
            var e = Assert.Throws<WorldFormatException>(() => LoadWith("entities.json",
                t => t.Replace("\"format\": \"wayfarer-entities\"", "\"format\": \"other\"").Replace("\"seed\": 42", "\"seed\": 7")));
            Assert.GreaterOrEqual(e.Problems.Count, 2, e.Message);
            StringAssert.Contains("entities: seed 7, but the manifest says 42", e.Message);
        }

        [Test]
        public void ReportsAMissingDocument()
        {
            var e = Assert.Throws<WorldFormatException>(() =>
                LoadWith("manifest.json", t => t.Replace("entities.json", "nowhere.json")));
            StringAssert.Contains("entities: 'nowhere.json' not found", e.Message);
        }

        [Test]
        public void ChecksEntitiesAgainstGeometry()
        {
            var e = Assert.Throws<WorldFormatException>(() =>
                LoadWith("entities.json", t => t.Replace("\"startRegion\": 14", "\"startRegion\": 99")));
            StringAssert.Contains("entities: startRegion 99", e.Message);
        }

        [Test]
        public void IgnoresDocumentKindsItDoesNotKnow()
        {
            var world = LoadWith("manifest.json", t => t.Replace("\"files\": [",
                "\"files\": [\n  {\"kind\":\"units\",\"path\":\"units.json\"},"));
            Assert.AreEqual(26, world.Regions.Count);
        }

        [Test]
        public void KeepsDocumentPathsInsideTheWorldFolder()
        {
            var e = Assert.Throws<WorldFormatException>(() =>
                LoadWith("manifest.json", t => t.Replace("\"geometry.json\"", "\"../geometry.json\"")));
            StringAssert.Contains("must stay inside the world folder", e.Message);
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
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            Assert.AreEqual(w.Width * w.Height, area);
        }
    }
}
