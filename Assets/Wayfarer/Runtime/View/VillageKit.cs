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
        }

        [System.Serializable]
        public class Folk
        {
            [Tooltip("The role in the world file: smith, reaper, innkeeper...")] public string role;
            [Tooltip("The person in the unit models who plays it")] public string person;
        }

        [Tooltip("Which kit piece each kind of thing in a village is")] public List<Thing> things = new();
        [Tooltip("Which person plays each role in a village (anyone else: \"villager\")")] public List<Folk> folk = new();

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
