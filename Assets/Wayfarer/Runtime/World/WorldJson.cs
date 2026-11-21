using System;

namespace Wayfarer.World
{
    // A 1:1 mirror of the JSON written by Wayfarer/tools/export.py (format "wayfarer-world").
    // Only the loader touches these classes; the rest of the game uses WorldData, so when the
    // export format changes (heights, separate files for units...) only this file and
    // WorldLoader need to follow.

    [Serializable]
    public class WorldJson
    {
        public string format;
        public int version;
        public int seed;
        public int tileWidth, tileHeight, cellSize, cellWidth, cellHeight;
        public MaterialJson[] materials;
        public int[] tiles;
        public int[] cellRegion;
        public int startRegion, finishRegion;
        public PointJson spawn, goal;
        public RegionJson[] regions;
        public DoorJson[] doors;
        public ItemJson[] items;
        public NpcJson[] npcs;
    }

    [Serializable] public class PointJson { public int x, y; }

    [Serializable]
    public class MaterialJson
    {
        public int id;
        public string name;
        public bool walkable;
    }

    [Serializable]
    public class RegionJson
    {
        public int id;
        public string biome, nameEn, nameUk;
        public int cells, centerX, centerY;
    }

    [Serializable]
    public class DoorJson
    {
        public int id, a, b;
        public string kind;          // "tree" | "shortcut"
        public int x, y;             // top-left tile of the 2x2 door
        public string obstacle;      // "" = none
        public string obstacleUk;
        public int opensFrom;        // -1 = from both sides
    }

    [Serializable]
    public class ItemJson
    {
        public string name, nameUk;
        public int region, x, y;     // top-left tile of its 2x2 cell
    }

    [Serializable]
    public class NpcJson
    {
        public string name, nameUk, kind;
        public int region, x, y;     // top-left tile of its 2x2 cell
    }
}
