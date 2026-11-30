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

    // ---------- rules.json and dialogue.json: optional, older worlds have neither ----------

    [Serializable]
    public class RulesJson : DocumentJson
    {
        public RuleItemJson[] items;
        public LockJson[] locks;
        public NoEffectJson[] noEffect;
        public RecipeJson[] recipes;
        public WalkStepJson[] walkthrough;
    }

    [Serializable]
    public class RuleItemJson
    {
        public string name, nameEn, nameUk;
        public string[] emits;              // messages it sends to an obstacle (FIRE, CUT...)
        public string foundEn, foundUk;     // "You found a rope!" (when it lies in the open)
        public string[] usesEn, usesUk;     // what it can do: "burn", "спалити" (one per emit)
    }

    // ---------- party.json (tools/export_party.py): the heroes, for the menu ----------

    [System.Serializable]
    public class PartyJson
    {
        public string format;
        public int version;
        public HeroJson[] heroes;
    }

    [System.Serializable]
    public class HeroJson
    {
        public string kind, nameUk, nameEn;
        public int hp, move, initiative, shield, spirit;
        public string roleUk, aboutEn;
        public HeroAbilityJson[] abilities;
    }

    [System.Serializable]
    public class HeroAbilityJson
    {
        public string key, nameUk, nameEn;
        public int damage, hits, range, area;
        public string whatUk, whenUk, aboutEn;
    }

    [Serializable]
    public class LockJson
    {
        public int door;
        public string obstacle;
        public string[] handles;
        public ReactionJson[] reactions;    // the first whose messages meet the item's emits clears it
        public string blocksEn, blocksUk, blocksEmptyEn, blocksEmptyUk;
    }

    [Serializable] public class ReactionJson { public string[] messages; public string en, uk; }

    [Serializable] public class NoEffectJson { public string item; public int door; public string en, uk; }

    [Serializable]
    public class RecipeJson
    {
        public string item;
        public string[] ingredients;        // used up
        public string station;              // "" = anywhere
        public string[] stationBiomes;
        public string madeEn, madeUk, needStationEn, needStationUk;
    }

    [Serializable]
    public class WalkStepJson
    {
        public int round;
        public string kind;                 // "get" | "craft" | "open"
        public string item;
        public int region, door;
        public string[] items;              // craft: ingredients; open: the items that clear it
    }

    [Serializable]
    public class DialogueJson : DocumentJson
    {
        public LineJson[] lines;
        public NpcTalkJson[] npcs;
        public SpotTalkJson[] spots;
    }

    [Serializable] public class LineJson { public string key, en, uk; }

    [Serializable]
    public class NpcTalkJson
    {
        public int npc;                     // index into entities' npcs
        public string nameEn, nameUk, greetingEn, greetingUk, whoEn, whoUk, wayEn, wayUk;
        public int wayNext;                 // the region "where should I go?" names, -1 = none
        public FactJson[] facts;
    }

    [Serializable]
    public class FactJson
    {
        public string kind;                 // "obstacle" | "item" | "recipe"
        public string item;
        public int region, door, near, far;
        public string topicEn, topicUk, textEn, textUk;
    }

    [Serializable]
    public class SpotTalkJson { public int spot; public string foundEn, foundUk, emptyEn, emptyUk; }
}
