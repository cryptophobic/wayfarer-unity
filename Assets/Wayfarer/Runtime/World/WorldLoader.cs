using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Wayfarer.World
{
    public sealed class WorldFormatException : Exception
    {
        public readonly IReadOnlyList<string> Problems;
        public WorldFormatException(IReadOnlyList<string> problems)
            : base("Invalid world:\n  " + string.Join("\n  ", problems)) { Problems = problems; }
    }

    /// Reads a world (manifest + the documents it names) into WorldData and checks it,
    /// each document alone and against the others. All problems are reported at once.
    ///
    /// Where the documents come from is the caller's business: `read(path)` returns a
    /// document's text, or null if there is none (files on disk, TextAssets, a download...).
    public static class WorldLoader
    {
        public const string Manifest = "manifest", Geometry = "geometry", Entities = "entities",
                            Rules = "rules", Dialogue = "dialogue";

        static readonly Dictionary<string, int[]> SupportedVersions = new()
        {
            [Manifest] = new[] { 1 },
            [Geometry] = new[] { 1 },
            [Entities] = new[] { 1 },
            [Rules] = new[] { 1 },
            [Dialogue] = new[] { 1 },
        };

        public static WorldData LoadFolder(string folder)
        {
            string Read(string path)
            {
                var full = Path.Combine(folder, path);
                return File.Exists(full) ? File.ReadAllText(full) : null;
            }
            var manifest = Read("manifest.json")
                ?? throw new WorldFormatException(new[] { $"no manifest.json in {folder}" });
            return Load(manifest, Read);
        }

        public static WorldData Load(string manifestJson, Func<string, string> read)
        {
            var p = new List<string>();

            var manifest = Parse<ManifestJson>(Manifest, manifestJson, p);
            if (manifest == null) throw new WorldFormatException(p);
            CheckHeader(Manifest, manifest, manifest.seed, p);
            var paths = ResolveFiles(manifest, p);
            if (p.Count > 0) throw new WorldFormatException(p);

            T Doc<T>(string kind) where T : DocumentJson
            {
                var text = read(paths[kind]);
                if (text == null) { p.Add($"{kind}: '{paths[kind]}' not found"); return null; }
                var doc = Parse<T>(kind, text, p);
                if (doc != null) CheckHeader(kind, doc, manifest.seed, p);
                return doc;
            }
            var geometry = Doc<GeometryJson>(Geometry);
            var entities = Doc<EntitiesJson>(Entities);
            if (p.Count > 0) throw new WorldFormatException(p);

            ValidateGeometry(geometry, p);
            if (p.Count > 0) throw new WorldFormatException(p);   // entities are checked against it
            ValidateEntities(entities, geometry, p);
            if (p.Count > 0) throw new WorldFormatException(p);

            var world = Build(manifest.seed, geometry, entities);
            // rules and dialogue are optional (older worlds): without them the world is only to look at
            if (paths.ContainsKey(Rules)) world.Rules = Doc<RulesJson>(Rules);
            if (paths.ContainsKey(Dialogue)) world.Dialogue = Doc<DialogueJson>(Dialogue);
            if (p.Count > 0) throw new WorldFormatException(p);
            return world;
        }

        // ---------- manifest and headers ----------

        static T Parse<T>(string kind, string json, List<string> p) where T : class
        {
            try
            {
                var doc = JsonUtility.FromJson<T>(json);
                if (doc == null) p.Add($"{kind}: empty document");
                return doc;
            }
            catch (Exception e)
            {
                p.Add($"{kind}: not JSON ({e.Message})");
                return null;
            }
        }

        static void CheckHeader(string kind, DocumentJson d, int seed, List<string> p)
        {
            if (d.format != "wayfarer-" + kind) p.Add($"{kind}: format is '{d.format}', expected 'wayfarer-{kind}'");
            if (!SupportedVersions[kind].Contains(d.version)) p.Add($"{kind}: version {d.version} is not supported");
            if (d.seed != seed) p.Add($"{kind}: seed {d.seed}, but the manifest says {seed}");
        }

        static Dictionary<string, string> ResolveFiles(ManifestJson m, List<string> p)
        {
            var paths = new Dictionary<string, string>();
            foreach (var f in m.files ?? Array.Empty<FileRefJson>())
            {
                if (string.IsNullOrEmpty(f.kind) || string.IsNullOrEmpty(f.path)) { p.Add("manifest: a file without kind or path"); continue; }
                if (Path.IsPathRooted(f.path) || f.path.Split('/', '\\').Contains(".."))
                {
                    p.Add($"manifest: path '{f.path}' must stay inside the world folder");
                    continue;
                }
                if (!SupportedVersions.ContainsKey(f.kind) || f.kind == Manifest) continue;   // a newer kind: not ours to read
                if (paths.ContainsKey(f.kind)) p.Add($"manifest: '{f.kind}' is listed twice");
                else paths[f.kind] = f.path;
            }
            foreach (var kind in new[] { Geometry, Entities })
                if (!paths.ContainsKey(kind)) p.Add($"manifest: no '{kind}' document");
            return paths;
        }

        // ---------- documents ----------

        static void ValidateGeometry(GeometryJson g, List<string> p)
        {
            const string k = Geometry;
            if (g.tileWidth <= 0 || g.tileHeight <= 0 || g.cellSize <= 0) { p.Add($"{k}: bad dimensions"); return; }
            if (g.cellWidth * g.cellSize != g.tileWidth || g.cellHeight * g.cellSize != g.tileHeight)
                p.Add($"{k}: cell grid does not match tile grid");
            if (g.materials == null || g.materials.Length == 0) p.Add($"{k}: no materials");
            if (g.regions == null || g.regions.Length == 0) p.Add($"{k}: no regions");
            if (g.tiles == null || g.tiles.Length != g.tileWidth * g.tileHeight)
                p.Add($"{k}: {g.tiles?.Length ?? 0} tiles, expected {g.tileWidth * g.tileHeight}");
            if (g.cellRegion == null || g.cellRegion.Length != g.cellWidth * g.cellHeight)
                p.Add($"{k}: {g.cellRegion?.Length ?? 0} cells, expected {g.cellWidth * g.cellHeight}");
            if (p.Count > 0) return;   // the checks below index into these arrays

            for (int i = 0; i < g.materials.Length; i++)
                if (g.materials[i].id != i) p.Add($"{k}: materials[{i}].id = {g.materials[i].id}");
            for (int i = 0; i < g.regions.Length; i++)
                if (g.regions[i].id != i) p.Add($"{k}: regions[{i}].id = {g.regions[i].id}");
            int badTiles = g.tiles.Count(t => t < 0 || t >= g.materials.Length);
            if (badTiles > 0) p.Add($"{k}: {badTiles} tiles have an unknown material");
            int badCells = g.cellRegion.Count(r => r < WorldData.Wall || r >= g.regions.Length);
            if (badCells > 0) p.Add($"{k}: {badCells} cells have an unknown region");
        }

        static void ValidateEntities(EntitiesJson e, GeometryJson g, List<string> p)
        {
            const string k = Entities;
            bool Region(int r) => r >= 0 && r < g.regions.Length;
            bool Tile(int x, int y, int size = 1) =>
                x >= 0 && y >= 0 && x + size <= g.tileWidth && y + size <= g.tileHeight;

            if (!Region(e.startRegion)) p.Add($"{k}: startRegion {e.startRegion}");
            if (!Region(e.finishRegion)) p.Add($"{k}: finishRegion {e.finishRegion}");
            if (e.spawn == null || !Tile(e.spawn.x, e.spawn.y)) p.Add($"{k}: spawn out of bounds");
            if (e.goal == null || !Tile(e.goal.x, e.goal.y)) p.Add($"{k}: goal out of bounds");
            foreach (var d in e.doors ?? Array.Empty<DoorJson>())
            {
                if (!Region(d.a) || !Region(d.b)) p.Add($"{k}: door {d.id} joins regions {d.a}/{d.b}");
                if (!Tile(d.x, d.y, 2)) p.Add($"{k}: door {d.id} out of bounds");
                if (d.opensFrom != -1 && d.opensFrom != d.a && d.opensFrom != d.b)
                    p.Add($"{k}: door {d.id} opens from {d.opensFrom}, which is neither side");
            }
            foreach (var it in e.items ?? Array.Empty<ItemJson>())
                if (!Region(it.region) || !Tile(it.x, it.y, 2)) p.Add($"{k}: item '{it.name}' misplaced");
            foreach (var n in e.npcs ?? Array.Empty<NpcJson>())
                if (!Region(n.region) || !Tile(n.x, n.y, 2)) p.Add($"{k}: npc '{n.name}' misplaced");
            foreach (var pr in e.props ?? Array.Empty<PropJson>())
                if (pr.w < 0 || pr.h < 0 || !Tile(pr.x, pr.y) || !Tile(pr.x + Math.Max(pr.w, 1) - 1, pr.y + Math.Max(pr.h, 1) - 1))
                    p.Add($"{k}: prop '{pr.kind}' out of bounds");
            foreach (var b in e.buildings ?? Array.Empty<BuildingJson>())
                if (b.w < 1 || b.h < 1 || !Tile(b.x, b.y) || !Tile(b.x + b.w - 1, b.y + b.h - 1))
                    p.Add($"{k}: building '{b.kind}' out of bounds");
        }

        static WorldData Build(int seed, GeometryJson g, EntitiesJson e)
        {
            var w = new WorldData
            {
                Seed = seed,
                Width = g.tileWidth, Height = g.tileHeight,
                CellSize = g.cellSize, CellWidth = g.cellWidth, CellHeight = g.cellHeight,
                Materials = g.materials.Select(m => new TileMaterial(m.id, m.name, m.walkable)).ToArray(),
                Tiles = g.tiles,
                CellRegion = g.cellRegion,
                Elevation = new float[g.tiles.Length],
                StartRegion = e.startRegion, FinishRegion = e.finishRegion,
                Spawn = new Vector2Int(e.spawn.x, e.spawn.y),
                Goal = new Vector2Int(e.goal.x, e.goal.y),
            };
            foreach (var r in g.regions)
                w.Regions.Add(new Region
                {
                    Id = r.id, Biome = r.biome, Kind = string.IsNullOrEmpty(r.kind) ? r.biome : r.kind, NameEn = r.nameEn, NameUk = r.nameUk, NameRu = r.nameRu ?? "", Cells = r.cells,
                    Center = new Vector2Int(r.centerX, r.centerY),
                });
            foreach (var d in e.doors ?? Array.Empty<DoorJson>())
                w.Doors.Add(new Door
                {
                    Id = d.id, A = d.a, B = d.b, Kind = d.kind, Tile = new Vector2Int(d.x, d.y),
                    Obstacle = d.obstacle ?? "", ObstacleUk = d.obstacleUk ?? "", OpensFrom = d.opensFrom,
                });
            foreach (var it in e.items ?? Array.Empty<ItemJson>())
                w.Items.Add(new Item { Name = it.name, NameUk = it.nameUk, Region = it.region, Tile = new Vector2Int(it.x, it.y),
                                       Spot = it.spot ?? "" });
            foreach (var s in e.spots ?? Array.Empty<SpotJson>())
                w.Spots.Add(new Spot
                {
                    Name = s.name, NameUk = s.nameUk ?? "", WhereEn = s.whereEn ?? "", WhereUk = s.whereUk ?? "", WhereRu = s.whereRu ?? "", NameRu = s.nameRu ?? "",
                    Region = s.region, Tile = new Vector2Int(s.x, s.y), Item = s.item ?? "",
                });
            w.Props.AddRange(e.props ?? Array.Empty<PropJson>());
            w.Buildings.AddRange(e.buildings ?? Array.Empty<BuildingJson>());
            foreach (var n in e.npcs ?? Array.Empty<NpcJson>())
                w.Npcs.Add(new Npc { Name = n.name, NameUk = n.nameUk, Kind = n.kind, Region = n.region, Tile = new Vector2Int(n.x, n.y) });
            return w;
        }
    }
}
