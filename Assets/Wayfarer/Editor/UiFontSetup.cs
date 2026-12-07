using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Wayfarer.Editor
{
    /// Wayfarer > Build UI Font: a static TextMeshPro font with every letter the game writes
    /// (Latin, Ukrainian and Russian Cyrillic, quotes, dashes) from LiberationSans, made the
    /// default for all text. The stock setup draws Cyrillic from a dynamic fallback that adds
    /// glyphs while playing and rewrites its asset ("generated inconsistent result" warnings, a
    /// file that is always modified in git); a static font is never written to.
    public static class UiFontSetup
    {
        const string SourcePath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";
        const string AssetPath = "Assets/Wayfarer/Fonts/Wayfarer UI SDF.asset";

        static string Characters()
        {
            var sb = new StringBuilder();
            for (char c = (char)0x20; c <= 0x7E; c++) sb.Append(c);            // ASCII
            for (char c = (char)0xA0; c <= 0xFF; c++) sb.Append(c);            // Latin-1: « » · ° ...
            for (char c = (char)0x400; c <= 0x45F; c++) sb.Append(c);          // Cyrillic: А-я, Ё, Є, І, Ї ...
            sb.Append("ҐґЎў");
            sb.Append("–—‘’‚“”„…•′″€№™−→←↑↓↔■□●○♦◊♥");   // WGL4 signs the menus use
            return sb.ToString();
        }

        const string StockFallbackPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset";

        [MenuItem("Wayfarer/Build UI Font")]
        public static void Build()
        {
            FreezeStockFallback();
            var font = AssetDatabase.LoadAssetAtPath<Font>(SourcePath);
            if (font == null) { Debug.LogError($"[Wayfarer] {SourcePath} not found"); return; }

            // Rebuilt only when the letters change: every build writes new internal ids, which git
            // would show as a change to the whole file.
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
            if (existing != null && HasExactly(existing, Characters()))
            {
                MakeDefault(existing);
                Debug.Log($"[Wayfarer] {AssetPath} already has every letter; left as it is");
                return;
            }

            var asset = TMP_FontAsset.CreateFontAsset(font, 64, 6, GlyphRenderMode.SDFAA, 2048, 2048,
                                                      AtlasPopulationMode.Dynamic, false);
            asset.name = Path.GetFileNameWithoutExtension(AssetPath);
            asset.TryAddCharacters(Characters(), out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning($"[Wayfarer] the font has no glyphs for: {missing}");
            asset.atlasPopulationMode = AtlasPopulationMode.Static;   // never written to again

            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath)!);
            AssetDatabase.DeleteAsset(AssetPath);
            AssetDatabase.CreateAsset(asset, AssetPath);
            foreach (var tex in asset.atlasTextures)
            {
                tex.name = asset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(tex, asset);
            }
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();

            MakeDefault(asset);
            Debug.Log($"[Wayfarer] {AssetPath}: {asset.characterTable.Count} characters, now the default font");
        }

        static void MakeDefault(TMP_FontAsset asset)
        {
            var settings = new SerializedObject(TMP_Settings.instance);
            var prop = settings.FindProperty("m_defaultFontAsset");
            if (prop.objectReferenceValue == asset) return;
            prop.objectReferenceValue = asset;
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        /// The font holds exactly `chars`, less those LiberationSans has no glyph for.
        static bool HasExactly(TMP_FontAsset asset, string chars)
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(SourcePath);
            var have = new System.Collections.Generic.HashSet<uint>();
            foreach (var c in asset.characterTable) have.Add(c.unicode);
            var want = new System.Collections.Generic.HashSet<uint>();
            foreach (char c in chars)
                if (have.Contains(c) || source == null || source.HasCharacter(c)) want.Add(c);
            return have.SetEquals(want);
        }

        /// TextMesh Pro's stock fallback adds letters to itself while playing and so is always
        /// modified in git. Our own font has every letter, so the fallback is frozen as it is.
        static void FreezeStockFallback()
        {
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(StockFallbackPath);
            if (fallback == null || fallback.atlasPopulationMode == AtlasPopulationMode.Static) return;
            fallback.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(fallback);
            AssetDatabase.SaveAssetIfDirty(fallback);
            Debug.Log($"[Wayfarer] {StockFallbackPath}: frozen (no letters added while playing)");
        }
    }
}
