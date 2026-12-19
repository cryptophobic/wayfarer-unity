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
        public PropJson[] props;     // a laid-out village's things, beasts, folk; optional
        public BuildingJson[] buildings;   // buildings laid out on purpose, with their fronts; optional
    }

    /// A house, barn, byre, shed, smithy, well or haystack laid out on purpose (a village's, or
    /// placed by hand): its tiles x..x+w-1, y..y+h-1 carry its material, its front looks `facing`
    /// (n e s w). The inn is a house with use "inn".
    [Serializable]
    public class BuildingJson
    {
        public string kind, facing, use;
        public int x, y, w, h;
    }

    /// A bench, a barrel, a wagon, a cow, a villager: it stands on tiles x..x+w-1, y..y+h-1 (all
    /// "prop", not walkable; w = h = 0 takes none, a lantern on a wall) and looks `facing` (n e s w).
    [Serializable]
    public class PropJson
    {
        public string kind, facing;
        public int x, y, w, h;
        public string use, role, breed;   // a table's "inn" or "smithy"; a villager's role (what they do); a dog's breed
        public int length, width;         // a pier's boards, out from the bank and across (it takes no tiles of its own)
        public string load;               // a wagon's: hay, sacks, crates, barrels, none
        public string model;              // older files: a villager's model by name (now the village kit picks it by role)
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
        public string biome, nameEn, nameUk, nameRu;
        public string kind;          // what the region is in its land (peat_bog, quarry...); older exports lack it
        public int cells, centerX, centerY;
    }

    [Serializable]
    public class DoorJson
    {
        public int id, a, b;
        public string kind;          // "tree" | "shortcut"
        public int x, y;             // top-left tile of the 2x2 door
        public string obstacle;      // "" = none
        public string obstacleUk, obstacleRu;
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
        public string name, nameUk, nameRu, whereEn, whereUk, whereRu;   // "boat", "човен", "in a boat", "у човні"
        public int region, x, y;     // top-left tile of its 2x2 cell
        public string item;          // what is hidden there, "" = nothing
    }

    [Serializable]
    public class NpcJson
    {
        public string name, nameUk, nameRu, kind;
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
        public string name, nameEn, nameUk, nameRu;
        public string[] emits;              // messages it sends to an obstacle (FIRE, CUT...)
        public string foundEn, foundUk, foundRu;     // "You found a rope!" (when it lies in the open)
        public string[] usesEn, usesUk, usesRu;     // what it can do: "burn", "спалити" (one per emit)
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
        public string kind, nameUk, nameEn, nameRu;
        public int hp, move, initiative, shield, spirit;
        public string roleUk, aboutEn, roleEn, roleRu;
        public HeroAbilityJson[] abilities;
    }

    [System.Serializable]
    public class HeroAbilityJson
    {
        public string key, nameUk, nameEn, nameRu;
        public int damage, hits, range, area;
        public string whatUk, whenUk, aboutEn, whatEn, whenEn, whatRu, whenRu;
    }

    [Serializable]
    public class LockJson
    {
        public int door;
        public string obstacle;
        public string[] handles;
        public ReactionJson[] reactions;    // the first whose messages meet the item's emits clears it
        public string blocksEn, blocksUk, blocksRu, blocksEmptyEn, blocksEmptyUk, blocksEmptyRu;
    }

    [Serializable] public class ReactionJson { public string[] messages; public string en, uk, ru; }

    [Serializable] public class NoEffectJson { public string item; public int door; public string en, uk, ru; }

    [Serializable]
    public class RecipeJson
    {
        public string item;
        public string[] ingredients;        // used up
        public string station;              // "" = anywhere
        public string[] stationBiomes;
        public string madeEn, madeUk, madeRu, needStationEn, needStationUk, needStationRu;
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

    [Serializable] public class LineJson { public string key, en, uk, ru; }

    [Serializable]
    public class NpcTalkJson
    {
        public int npc;                     // index into entities' npcs
        public string nameEn, nameUk, nameRu, greetingEn, greetingUk, greetingRu, whoEn, whoUk, whoRu, wayEn, wayUk, wayRu;
        public int wayNext;                 // the region "where should I go?" names, -1 = none
        public FactJson[] facts;
    }

    [Serializable]
    public class FactJson
    {
        public string kind;                 // "obstacle" | "item" | "recipe"
        public string item;
        public int region, door, near, far;
        public string topicEn, topicUk, topicRu, textEn, textUk, textRu;
    }

    [Serializable]
    public class SpotTalkJson { public int spot; public string foundEn, foundUk, foundRu, emptyEn, emptyUk, emptyRu; }
}
