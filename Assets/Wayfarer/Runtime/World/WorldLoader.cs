using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Wayfarer.World
{
    public sealed class WorldFormatException : Exception
    {
        public readonly IReadOnlyList<string> Problems;
        public WorldFormatException(IReadOnlyList<string> problems)
            : base("Invalid world JSON:\n  " + string.Join("\n  ", problems)) { Problems = problems; }
    }

    /// Reads "wayfarer-world" JSON into WorldData and checks it. All problems are reported at once.
    public static class WorldLoader
    {
        public const string Format = "wayfarer-world";
        public static readonly int[] SupportedVersions = { 1 };

        public static WorldData Parse(string json)
        {
            WorldJson j;
            try { j = JsonUtility.FromJson<WorldJson>(json); }
            catch (Exception e) { throw new WorldFormatException(new[] { "not JSON: " + e.Message }); }
            if (j == null) throw new WorldFormatException(new[] { "empty document" });

            var problems = Validate(j);
            if (problems.Count > 0) throw new WorldFormatException(problems);
            return Build(j);
        }

        static List<string> Validate(WorldJson j)
        {
            var p = new List<string>();
            if (j.format != Format) p.Add($"format is '{j.format}', expected '{Format}'");
            if (!SupportedVersions.Contains(j.version)) p.Add($"version {j.version} is not supported");
            if (j.tileWidth <= 0 || j.tileHeight <= 0 || j.cellSize <= 0) p.Add("bad dimensions");
            if (j.cellWidth * j.cellSize != j.tileWidth || j.cellHeight * j.cellSize != j.tileHeight)
                p.Add("cell grid does not match tile grid");
            if (j.materials == null || j.materials.Length == 0) p.Add("no materials");
            if (j.tiles == null || j.tiles.Length != j.tileWidth * j.tileHeight)
                p.Add($"tiles: {j.tiles?.Length ?? 0}, expected {j.tileWidth * j.tileHeight}");
            if (j.cellRegion == null || j.cellRegion.Length != j.cellWidth * j.cellHeight)
                p.Add($"cellRegion: {j.cellRegion?.Length ?? 0}, expected {j.cellWidth * j.cellHeight}");
            if (j.regions == null || j.regions.Length == 0) p.Add("no regions");
            if (p.Count > 0) return p;   // the checks below index into these arrays

            for (int i = 0; i < j.materials.Length; i++)
                if (j.materials[i].id != i) p.Add($"materials[{i}].id = {j.materials[i].id}");
            for (int i = 0; i < j.regions.Length; i++)
                if (j.regions[i].id != i) p.Add($"regions[{i}].id = {j.regions[i].id}");

            int badTiles = j.tiles.Count(t => t < 0 || t >= j.materials.Length);
            if (badTiles > 0) p.Add($"{badTiles} tiles have an unknown material");
            int badCells = j.cellRegion.Count(r => r < WorldData.Wall || r >= j.regions.Length);
            if (badCells > 0) p.Add($"{badCells} cells have an unknown region");

            bool Region(int r) => r >= 0 && r < j.regions.Length;
            bool Tile(int x, int y, int size = 1) =>
                x >= 0 && y >= 0 && x + size <= j.tileWidth && y + size <= j.tileHeight;

            if (!Region(j.startRegion)) p.Add($"startRegion {j.startRegion}");
            if (!Region(j.finishRegion)) p.Add($"finishRegion {j.finishRegion}");
            if (j.spawn == null || !Tile(j.spawn.x, j.spawn.y)) p.Add("spawn out of bounds");
            if (j.goal == null || !Tile(j.goal.x, j.goal.y)) p.Add("goal out of bounds");
            foreach (var d in j.doors ?? Array.Empty<DoorJson>())
            {
                if (!Region(d.a) || !Region(d.b)) p.Add($"door {d.id}: regions {d.a}/{d.b}");
                if (!Tile(d.x, d.y, 2)) p.Add($"door {d.id} out of bounds");
                if (d.opensFrom != -1 && d.opensFrom != d.a && d.opensFrom != d.b)
                    p.Add($"door {d.id}: opensFrom {d.opensFrom} is neither side");
            }
            foreach (var it in j.items ?? Array.Empty<ItemJson>())
                if (!Region(it.region) || !Tile(it.x, it.y, 2)) p.Add($"item '{it.name}' misplaced");
            foreach (var n in j.npcs ?? Array.Empty<NpcJson>())
                if (!Region(n.region) || !Tile(n.x, n.y, 2)) p.Add($"npc '{n.name}' misplaced");
            return p;
        }

        static WorldData Build(WorldJson j)
        {
            var w = new WorldData
            {
                Seed = j.seed,
                Width = j.tileWidth, Height = j.tileHeight,
                CellSize = j.cellSize, CellWidth = j.cellWidth, CellHeight = j.cellHeight,
                Materials = j.materials.Select(m => new TileMaterial(m.id, m.name, m.walkable)).ToArray(),
                Tiles = j.tiles,
                CellRegion = j.cellRegion,
                Elevation = new float[j.tiles.Length],
                StartRegion = j.startRegion, FinishRegion = j.finishRegion,
                Spawn = new Vector2Int(j.spawn.x, j.spawn.y),
                Goal = new Vector2Int(j.goal.x, j.goal.y),
            };
            foreach (var r in j.regions)
                w.Regions.Add(new Region
                {
                    Id = r.id, Biome = r.biome, NameEn = r.nameEn, NameUk = r.nameUk, Cells = r.cells,
                    Center = new Vector2Int(r.centerX, r.centerY),
                });
            foreach (var d in j.doors ?? Array.Empty<DoorJson>())
                w.Doors.Add(new Door
                {
                    Id = d.id, A = d.a, B = d.b, Kind = d.kind, Tile = new Vector2Int(d.x, d.y),
                    Obstacle = d.obstacle ?? "", ObstacleUk = d.obstacleUk ?? "", OpensFrom = d.opensFrom,
                });
            foreach (var it in j.items ?? Array.Empty<ItemJson>())
                w.Items.Add(new Item { Name = it.name, NameUk = it.nameUk, Region = it.region, Tile = new Vector2Int(it.x, it.y) });
            foreach (var n in j.npcs ?? Array.Empty<NpcJson>())
                w.Npcs.Add(new Npc { Name = n.name, NameUk = n.nameUk, Kind = n.kind, Region = n.region, Tile = new Vector2Int(n.x, n.y) });
            return w;
        }
    }
}
