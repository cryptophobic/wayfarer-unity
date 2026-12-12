using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.View
{
    /// The pieces of the Medieval Village MegaKit and the Fantasy Props MegaKit (Quaternius, CC0)
    /// by name: walls, windows, doors, roofs, barrels, benches. And how a village from the world
    /// file is drawn: which piece is a "bench" or a "wagon" (`things`), which person a "smith" or a
    /// "reaper" is (`folk`). Lives in Resources/VillageKit.asset, which the editor fills by itself
    /// when the pieces are imported (Editor/VillageKitSetup.cs); the two tables are filled once and
    /// then are the Inspector's to change. Beasts (cow, horse, dog...) come from the unit models.
    public sealed class VillageKit : ScriptableObject
    {
        public List<GameObject> pieces = new();

        [System.Serializable]
        public class Thing
        {
            [Tooltip("The kind in the world file: bench, barrel, wagon...")] public string kind;
            [Tooltip("Only for this use (a table's \"inn\" or \"smithy\"); empty: any")] public string use;
            [Tooltip("The piece's name in the kit")] public string model;
            [Tooltip("A small piece lying on top of it (a mug on the inn's table); empty: none")] public string onTop;
            [Tooltip("Degrees the piece on top is rolled over (90 lays a tool on its side)")] public float onTopRoll;
            [Tooltip("Hangs on the wall behind its tile at this height, metres (a lantern); 0: stands on the ground")]
            public float onWall;
            [Tooltip("Birds about it (the coop's hens): the first is the many, each other once")] public string flock;
            [Tooltip("How many birds about it")] public int flockCount;
        }

        [System.Serializable]
        public class Folk
        {
            [Tooltip("The role in the world file: smith, reaper, innkeeper...")] public string role;
            [Tooltip("The person in the unit models who plays it")] public string person;
        }

        [System.Serializable]
        public class Spot
        {
            [Tooltip("The find-spot's name in the world file: chicken_coop, garden...")] public string spot;
            [Tooltip("The piece standing there instead of the placeholder crate; empty: none")] public string model;
            [Tooltip("Beasts about it (a unit model's kind: chicken...); empty: none")] public string flock;
            [Tooltip("How many of them")] public int flockCount;
        }

        [Tooltip("Which kit piece each kind of thing in a village is")] public List<Thing> things = new();
        [Tooltip("Which person plays each role in a village (anyone else: \"villager\")")] public List<Folk> folk = new();
        [Tooltip("What stands at a find-spot (a coop and its hens); a spot not here keeps the crate")] public List<Spot> spots = new();

        public Spot SpotFor(string name) => spots?.Find(s => s.spot == name);

        [System.Serializable]
        public class WagonLoad
        {
            [Tooltip("A wagon's load in the world file: sacks, crates, barrels (hay is made by code; none: empty)")] public string load;
            [Tooltip("Kit pieces laid on the bed in turn, comma-separated")] public string pieces;
        }

        [Tooltip("What lies on a wagon, by its load")] public List<WagonLoad> loads = new()
        {
            new WagonLoad { load = "sacks", pieces = "Bag" },
            new WagonLoad { load = "crates", pieces = "Crate_Wooden,FarmCrate_Apple,FarmCrate_Carrot" },
            new WagonLoad { load = "barrels", pieces = "Barrel,Barrel_Apples" },
        };

        public WagonLoad LoadFor(string name) => loads?.Find(l => l.load == name);

        [Header("Village pond")]
        [Tooltip("Birds swimming on the village's pond (kit pieces, comma-separated; drawn in turn)")]
        public string pondBirds = "MallardDuck,MallardDuck,Duck";
        [Tooltip("How many swim there")] public int pondCount = 5;
        [Tooltip("Birds walking about on the pond's shore")] public string shoreBirds = "Goose";
        [Tooltip("How many walk there")] public int shoreCount = 2;

        /// The row for a kind of thing: the one for its use if there is one, else the one for any use.
        public Thing ThingFor(string kind, string use)
        {
            Thing any = null;
            foreach (var t in things)
                if (t.kind == kind)
                {
                    if (!string.IsNullOrEmpty(use) && t.use == use) return t;
                    if (string.IsNullOrEmpty(t.use)) any ??= t;
                }
            return any;
        }

        public string PersonFor(string role)
        {
            foreach (var f in folk)
                if (f.role == role) return f.person;
            return null;
        }

        Dictionary<string, GameObject> byName;

        public GameObject Get(string name)
        {
            if (byName == null || byName.Count != pieces.Count)
            {
                byName = new Dictionary<string, GameObject>();
                foreach (var p in pieces)
                    if (p != null) byName[p.name] = p;
            }
            return byName.TryGetValue(name, out var g) ? g : null;
        }

        static VillageKit loaded;

        /// The kit, or null when the pieces are not in the project (asked again next time: the
        /// editor may have just made it).
        public static VillageKit Load()
        {
            if (loaded == null) loaded = Resources.Load<VillageKit>("VillageKit");
            return loaded != null && loaded.pieces.Count > 0 ? loaded : null;
        }
    }
}
