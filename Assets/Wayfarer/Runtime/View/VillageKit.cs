using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.View
{
    /// The pieces of the Medieval Village MegaKit (Quaternius, CC0) by name: walls, windows, doors,
    /// roofs. Lives in Resources/VillageKit.asset, which the editor fills by itself when the pieces
    /// are imported (Editor/VillageKitSetup.cs).
    public sealed class VillageKit : ScriptableObject
    {
        public List<GameObject> pieces = new();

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
