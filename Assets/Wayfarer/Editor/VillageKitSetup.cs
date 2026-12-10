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
            var pieces = AssetDatabase.FindAssets("t:Model", new[] { QuaterniusImport.Village.TrimEnd('/'), QuaterniusImport.Props.TrimEnd('/') })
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
            if (kit.pieces != null && kit.pieces.SequenceEqual(pieces)) return;   // nothing new: leave the file alone
            kit.pieces = pieces;
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Wayfarer] village kit: {pieces.Count} pieces");
        }
    }
}
