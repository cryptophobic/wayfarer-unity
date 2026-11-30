using System;

namespace Wayfarer.World
{
    // 1:1 mirrors of the documents written by Wayfarer/tools/export.py (its docstring is the spec).
    // A world is a folder: manifest.json names the other documents. Only WorldLoader touches
    // these classes; the game uses WorldData, so a format change stays in this file and the loader.

    /// Every document starts with these. JsonUtility serializes inherited public fields.
    [Serializable]
    public class DocumentJson
    {
        public string format;
        public int version;
        public int seed;
    }

    [Serializable]
    public class ManifestJson : DocumentJson
    {
        public FileRefJson[] files;
    }

    [Serializable]
    public class FileRefJson
    {
        public string kind;   // "geometry", "entities"; unknown kinds are ignored
        public string path;   // relative to the manifest
    }

    [Serializable]
    public class GeometryJson : DocumentJson
    {
        public int tileWidth, tileHeight, cellSize, cellWidth, cellHeight;
        public MaterialJson[] materials;
        public int[] tiles;
        public int[] cellRegion;
        public RegionJson[] regions;
    }

    [Serializable]
    public class EntitiesJson : DocumentJson
    {
        public int startRegion, finishRegion;
        public PointJson spawn, goal;
        public DoorJson[] doors;
        public ItemJson[] items;
        public NpcJson[] npcs;
        public SpotJson[] spots;     // optional: older exports have none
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
        public string spot;          // the find-spot it hides in, "" = lies in the open (optional)
    }

    [Serializable]
    public class SpotJson
    {
        public string name, nameUk, whereEn, whereUk;   // "boat", "човен", "in a boat", "у човні"
        public int region, x, y;     // top-left tile of its 2x2 cell
        public string item;          // what is hidden there, "" = nothing
    }

    [Serializable]
    public class NpcJson
    {
        public string name, nameUk, kind;
        public int region, x, y;     // top-left tile of its 2x2 cell
    }
}
