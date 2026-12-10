using System.Linq;
using UnityEditor;
using UnityEngine;
using Wayfarer.View;

namespace Wayfarer.Editor
{
    /// Resources/VillageKit.asset: every model of the Medieval Village MegaKit in the project, so the
    /// game can put houses together from them (View/KitHouse.cs). Made by itself when the pieces are
    /// imported; the menu remakes it.
    static class VillageKitSetup
    {
        const string AssetPath = "Assets/Wayfarer/Resources/VillageKit.asset";

        [MenuItem("Wayfarer/Build Village Kit")]
        public static void Build()
        {
            var pieces = AssetDatabase.FindAssets("t:Model", new[] { QuaterniusImport.Village.TrimEnd('/') })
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
