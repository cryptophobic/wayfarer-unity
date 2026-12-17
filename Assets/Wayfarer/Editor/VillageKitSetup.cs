using System.Linq;
using UnityEditor;
using UnityEngine;
using Wayfarer.View;

namespace Wayfarer.Editor
{
    /// Resources/VillageKit.asset: every model of the Medieval Village MegaKit and the Fantasy Props
    /// MegaKit in the project, so the game can put houses together from them (View/KitHouse.cs) and
    /// furnish their yards (View/WorldVillageLife.cs). Made by itself when the pieces are
    /// imported; the menu remakes it.
    static class VillageKitSetup
    {
        const string AssetPath = "Assets/Wayfarer/Resources/VillageKit.asset";

        // after a script change too, so a new kind of piece needs no menu click (nothing new: no-op)
        [InitializeOnLoadMethod]
        static void Refresh() => EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) Build();
        };

        [MenuItem("Wayfarer/Build Village Kit")]
        public static void Build()
        {
            // the village's walls and roofs, and the Fantasy Props' barrels, benches and buckets for its yards
            var pieces = AssetDatabase.FindAssets("t:Model", new[] { QuaterniusImport.Village.TrimEnd('/'), QuaterniusImport.Props.TrimEnd('/'), QuaterniusImport.Food.TrimEnd('/'), Buildings, Birds, Woods })
                                      .Select(AssetDatabase.GUIDToAssetPath)
                                      .OrderBy(p => p)
                                      .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                                      .Where(g => g != null)
                                      .ToList();
            var kit = AssetDatabase.LoadAssetAtPath<VillageKit>(AssetPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<VillageKit>();
                AssetDatabase.CreateAsset(kit, AssetPath);
            }
            // the tables are filled only when empty: after that they are the Inspector's
            kit.things ??= new();
            kit.folk ??= new();
            kit.spots ??= new();
            bool tables = kit.things.Count == 0 || kit.folk.Count == 0 || kit.spots.Count == 0;
            if (kit.things.Count == 0) kit.things = Things.Select(t => new VillageKit.Thing
            {
                kind = t.kind, use = t.use, model = t.model, onTop = t.onTop, onTopRoll = t.roll, onWall = t.wall,
                flock = t.kind == "chicken coop" ? "Hen,Rooster" : "", flockCount = t.kind == "chicken coop" ? 6 : 0,
            }).ToList();
            if (kit.folk.Count == 0) kit.folk = Folk.Select(f => new VillageKit.Folk { role = f.role, person = f.person }).ToList();
            if (kit.spots.Count == 0) kit.spots = Spots.Select(s => new VillageKit.Spot { spot = s.spot, model = s.model, flock = s.flock, flockCount = s.count }).ToList();
            if (!tables && kit.pieces != null && kit.pieces.SequenceEqual(pieces)) return;   // nothing new: leave the file alone
            kit.pieces = pieces;
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Wayfarer] village kit: {pieces.Count} pieces");
        }

        // the first filling of the tables (the world file's kinds and roles: worldgen/data/village.json)
        static readonly (string kind, string use, string model, string onTop, float roll, float wall)[] Things =
        {
            ("bench", "", "Bench", "", 0f, 0f), ("barrel", "", "Barrel", "", 0f, 0f),
            ("apple barrel", "", "Barrel_Apples", "", 0f, 0f), ("bucket", "", "Bucket_Wooden_1", "", 0f, 0f),
            ("crate", "", "Crate_Wooden", "", 0f, 0f), ("carrot crate", "", "FarmCrate_Carrot", "", 0f, 0f),
            ("apple crate", "", "FarmCrate_Apple", "", 0f, 0f), ("sack", "", "Bag", "", 0f, 0f),
            ("table", "", "Table_Large", "", 0f, 0f), ("table", "inn", "Table_Large", "Mug", 0f, 0f),
            ("table", "smithy", "Table_Large", "Pickaxe_Bronze", 90f, 0f),
            ("wagon", "", "Prop_Wagon", "", 0f, 0f), ("cauldron", "", "Cauldron", "", 0f, 0f), ("anvil", "", "Anvil_Log", "", 0f, 0f), ("water barrel", "", "Barrel", "", 0f, 0f), ("windmill", "", "TowerWindmill", "", 0f, 0f),
            ("lantern", "", "Lantern_Wall", "", 0f, 2.1f), ("chicken coop", "", "ChickenCoop", "", 0f, 0f),
            ("market stall", "", "Stall_Empty", "", 0f, 0f), ("market cart", "", "Stall_Cart_Empty", "", 0f, 0f),   // the fair
        };

        // single buildings (Poly Pizza, Quaternius): the chicken coop
        const string Buildings = QuaterniusImport.Folder + "PolyPizza/Buildings";
        // small birds without animations (Poly by Google, CC BY: credited), made alive by View/Critter.cs
        const string Birds = "Assets/ThirdParty/PolyByGoogle";
        const string Woods = QuaterniusImport.Folder + "UltimateNature";   // stumps and logs of the working wood

        // find-spots (the world's spots, by name) that get a piece of their own instead of the crate
        static readonly (string spot, string model, string flock, int count)[] Spots =
        {
            ("chicken_coop", "", "", 0),   // the coop itself is a thing of the world file
            ("garden", "FarmCrate_Carrot", "", 0),
        };

        static readonly (string role, string person)[] Folk =
        {
            ("innkeeper", "new villager"), ("smith", "new villager"), ("cowherd", "shepherd"),
            ("woman at the well", "new villager f"), ("girl with a bucket", "new villager f"),
            ("old woman weeding", "new villager f"), ("gardener", "new villager"), ("gardener's wife", "new villager f"),
            ("ploughman", "farmer"), ("reaper", "farmer"),
            ("grandmother", "new villager f"), ("grandfather", "new villager"), ("housewife", "new villager f"),
            ("stallholder", "new villager"), ("stallholder's wife", "new villager f"), ("buyer", "villager"), ("buyer woman", "new villager f"),   // the fair
            ("woodcutter", "new villager"), ("charcoal burner", "villager"),   // the working wood
            ("fisherman", "new villager"),   // on his jetty (WorldFishery.cs)
            ("mower", "new villager"), ("stacker", "farmer"), ("haymaker", "new villager f"), ("beekeeper", "new villager"),   // haymaking (WorldMeadow.cs)
            ("church guard", "watchman"), ("scholar", "scholar"), ("treasure hunter", "treasure hunter"),   // the ruins
        };
    }
}
