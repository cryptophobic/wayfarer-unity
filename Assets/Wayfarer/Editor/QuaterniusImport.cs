using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Wayfarer.Editor
{
    /// Import settings for the Quaternius packs (Assets/ThirdParty/Quaternius): the animals' resting
    /// clips loop; the people (Universal Base Characters, Modular Outfits) and the Universal
    /// Animation Library are imported as Humanoid, so any of those clips plays on any of those
    /// bodies; their "_Loop" clips loop and stay in place. Bump the version to reimport after a change.
    sealed class QuaterniusImport : AssetPostprocessor
    {
        public const string Folder = "Assets/ThirdParty/Quaternius/";
        static readonly string[] Looping =
            { "Idle", "Idle_2", "Idle_2_HeadLow", "Idle_Headlow", "Walk", "Gallop", "Eating" };
        static readonly string[] HumanPacks = { "UniversalBaseCharacters/Base Characters", "ModularOutfitsFantasy", "UniversalAnimationLibrary" };

        public override uint GetVersion() => 4;
        public override int GetPostprocessOrder() => 1000;   // after URP has made its Lit material

        public static string Short(string clip) => clip.Substring(clip.LastIndexOf('|') + 1);

        static bool Human(string path) => path.StartsWith(Folder) && HumanPacks.Any(p => path.Substring(Folder.Length).StartsWith(p));
        static bool Library(string path) => path.StartsWith(Folder + "UniversalAnimationLibrary") && path.Contains("UAL");

        void OnPreprocessModel()
        {
            if (!Human(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = Library(assetPath);
            importer.materialSearch = ModelImporterMaterialSearch.Everywhere;   // the textures sit in a folder of their own
            if (assetPath.Contains("FullBody")) importer.isReadable = true;   // their heads are cut out at run time
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            bool library = Library(assetPath);
            foreach (var c in clips)
            {
                var name = Short(c.name);
                c.loopTime = Looping.Contains(name) || name.EndsWith("_Loop");
                if (library)
                {
                    // the body stays where the game puts it (no drifting, no turning)
                    c.lockRootRotation = true;
                    c.lockRootHeightY = true;
                    c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = true;
                    c.keepOriginalPositionY = true;
                    c.keepOriginalPositionXZ = true;
                }
            }
            importer.clipAnimations = clips;
        }

        /// The people's models name their textures by paths on the author's computer: find each
        /// texture by its file name inside the pack instead.
        public void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            var pack = Pack(assetPath);
            if (pack == null) return;
            if (material.shader == null || !material.shader.name.StartsWith("Universal Render Pipeline"))
                material.shader = Shader.Find("Universal Render Pipeline/Lit");
            if (description.TryGetProperty("DiffuseColor", out TexturePropertyDescription diffuse))
            {
                var tex = diffuse.texture != null ? diffuse.texture : FindTexture(pack, diffuse.path ?? diffuse.relativePath);
                if (tex != null)
                {
                    material.SetTexture("_BaseMap", tex);
                    material.SetColor("_BaseColor", Color.white);
                }
                else Debug.LogWarning($"[Wayfarer] {Path.GetFileName(assetPath)}: no texture {diffuse.path} for {description.materialName}");
            }
            if (description.TryGetProperty("NormalMap", out TexturePropertyDescription normal) || description.TryGetProperty("Bump", out normal))
            {
                var tex = normal.texture != null ? normal.texture : FindTexture(pack, normal.path ?? normal.relativePath);
                if (tex != null)
                {
                    material.SetTexture("_BumpMap", tex);
                    material.EnableKeyword("_NORMALMAP");
                }
            }
            material.SetFloat("_Smoothness", 0.25f);   // cloth and skin, not plastic
        }

        static string Pack(string path)
        {
            if (!path.StartsWith(Folder)) return null;
            var rest = path.Substring(Folder.Length);
            int slash = rest.IndexOf('/');
            var pack = slash > 0 ? rest.Substring(0, slash) : null;
            return pack == "UniversalBaseCharacters" || pack == "ModularOutfitsFantasy" ? Folder + pack : null;
        }

        static Texture2D FindTexture(string pack, string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            var file = Path.GetFileName(path.Replace('\\', '/'));
            var name = Path.GetFileNameWithoutExtension(file);
            // the body textures live in both packs: prefer this pack, then the other
            foreach (var root in new[] { pack, Folder + "ModularOutfitsFantasy", Folder + "UniversalBaseCharacters" })
                foreach (var guid in AssetDatabase.FindAssets(name + " t:Texture2D", new[] { root }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileName(p) == file && !p.Contains("Unreal")) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                }
            return null;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder + "UniversalBaseCharacters") && !assetPath.StartsWith(Folder + "ModularOutfitsFantasy")) return;
            var importer = (TextureImporter)assetImporter;
            if (assetPath.Contains("_Normal")) importer.textureType = TextureImporterType.NormalMap;
            importer.maxTextureSize = 1024;   // seen from above at a distance
        }
    }
}
