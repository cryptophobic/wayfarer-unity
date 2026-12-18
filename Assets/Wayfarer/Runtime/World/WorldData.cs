using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.World
{
    public readonly struct TileMaterial
    {
        public readonly int Id;
        public readonly string Name;
        public readonly bool Walkable;
        public TileMaterial(int id, string name, bool walkable) { Id = id; Name = name; Walkable = walkable; }
    }

    public sealed class Region
    {
        public int Id;
        public string Biome, NameEn, NameUk, NameRu;
        /// What the region is in its land (peat_bog, quarry, burnt_forest...): draw by this, the rules go by Biome.
        /// The biome itself in a world of no land.
        public string Kind;
        public int Cells;
        public Vector2Int Center;   // tile coords
    }

    public sealed class Door
    {
        public int Id, A, B;
        public string Kind;
        public Vector2Int Tile;     // top-left of 2x2
        public string Obstacle, ObstacleUk;
        public int OpensFrom;       // -1 = both sides
        public bool HasObstacle => !string.IsNullOrEmpty(Obstacle);
    }

    public sealed class Item
    {
        public string Name, NameUk;
        public int Region;
        public Vector2Int Tile;     // top-left of 2x2
        public string Spot = "";    // the find-spot it hides in ("" = lies in the open)
    }

    /// A find-spot (a boat, a shed, a hollow tree): searched to find what is hidden in it.
    public sealed class Spot
    {
        public string Name, NameUk, NameRu, WhereEn, WhereUk, WhereRu;
        public int Region;
        public Vector2Int Tile;     // top-left of 2x2
        public string Item = "";    // hidden there, "" = nothing
    }

    public sealed class Npc
    {
        public string Name, NameUk, Kind;
        public int Region;
        public Vector2Int Tile;     // top-left of 2x2
    }

    /// <summary>
    /// The world as the game sees it, independent of the file format.
    ///
    /// Tile coordinates are the generator's: x to the right, y DOWN, index = y * Width + x.
    /// Unity space: one tile = one unit, tile (x, y) covers X in [x, x+1] and Z in [H-y-1, H-y],
    /// so the map lies in the +X/+Z quadrant with north (y = 0) at the far edge.
    /// That flip lives only in <see cref="ToWorld"/> / <see cref="ToTile"/>.
    /// </summary>
    public sealed class WorldData
    {
        public const int Wall = -1;

        public int Seed;
        public int Width, Height;            // tiles
        public int CellSize;                 // tiles per cell side
        public int CellWidth, CellHeight;    // cells
        public TileMaterial[] Materials;
        public int[] Tiles;                  // material id per tile
        public int[] CellRegion;             // region id per cell, Wall between regions
        /// Ground height per tile, in world units. All zeros until the generator exports heights.
        public float[] Elevation;
        public int StartRegion, FinishRegion;
        public Vector2Int Spawn, Goal;
        public List<Region> Regions = new();
        public List<Door> Doors = new();
        public List<Item> Items = new();
        public List<Npc> Npcs = new();
        public List<Spot> Spots = new();
        public List<PropJson> Props = new();   // a laid-out village's furnishing (only drawn: the tiles block)
        public List<BuildingJson> Buildings = new();   // buildings laid out on purpose: the way their fronts look
        /// The rules and what everyone says (rules.json, dialogue.json); null in older worlds.
        /// GameState plays by them.
        public RulesJson Rules;
        public DialogueJson Dialogue;

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public int Index(int x, int y) => y * Width + x;

        public TileMaterial MaterialAt(int x, int y) => Materials[Tiles[Index(x, y)]];
        public bool IsWalkable(int x, int y) => InBounds(x, y) && MaterialAt(x, y).Walkable;
        public float ElevationAt(int x, int y) => Elevation[Index(x, y)];

        /// Region owning the tile, or Wall (walls and doors between regions).
        public int RegionAt(int x, int y) => CellRegion[(y / CellSize) * CellWidth + x / CellSize];

        /// A point in continuous tile coordinates (y down) to Unity space at height h.
        /// Tile centre: ToWorld(x + 0.5f, y + 0.5f); centre of a 2x2 object at (x, y): ToWorld(x + 1, y + 1).
        public Vector3 ToWorld(float tx, float ty, float h = 0f) => new(tx, h, Height - ty);

        public Vector3 TileCenter(int x, int y) => ToWorld(x + 0.5f, y + 0.5f, ElevationAt(x, y));

        public Vector2Int ToTile(Vector3 world) =>
            new(Mathf.FloorToInt(world.x), Mathf.FloorToInt(Height - world.z));

        public int MaterialId(string name)
        {
            foreach (var m in Materials)
                if (m.Name == name) return m.Id;
            return -1;
        }
    }
}
