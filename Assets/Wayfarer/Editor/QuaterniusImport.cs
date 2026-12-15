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
            { "Idle", "Idle_2", "Idle_2_HeadLow", "Idle_Headlow", "Walk", "Gallop", "Eating", "Run", "WalkSlow", "Idle_Eating", "Jump_Loop" };   // (Run, WalkSlow: the farm pack; Idle_Eating: the sheep)
        static readonly string[] HumanPacks = { "UniversalBaseCharacters/Base Characters", "ModularOutfitsFantasy", "UniversalAnimationLibrary" };

        public override uint GetVersion() => 11;
        public override int GetPostprocessOrder() => 1000;   // after URP has made its Lit material

        public static string Short(string clip) => Wayfarer.Battle.UnitModels.ClipName(clip);

        // (the outfits' loose parts, arms or a body without legs, are no whole skeleton: not Humanoid, not used)
        static bool Human(string path) => path.StartsWith(Folder) && HumanPacks.Any(p => path.Substring(Folder.Length).StartsWith(p))
                                          && !path.Contains("/Modular Parts/");
        static bool Library(string path) => path.StartsWith(Folder + "UniversalAnimationLibrary") && path.Contains("UAL");
        public const string Nature = Folder + "StylizedNatureMegaKit/";
        public const string Props = Folder + "FantasyPropsMegaKit/";
        public const string Village = Folder + "MedievalVillageMegaKit/";
        public const string Food = Folder + "UltimateFoodPack/";   // the fair's wares (CC0)

        void OnPreprocessModel()
        {
            if (assetPath.StartsWith(Nature))
            {
                var nature = (ModelImporter)assetImporter;
                nature.animationType = ModelImporterAnimationType.None;
                nature.importAnimation = false;
                nature.importCameras = nature.importLights = false;
                nature.materialSearch = ModelImporterMaterialSearch.Everywhere;
                // simpler shapes far from the camera (a forest of the world map is thousands of trees)
                nature.generateMeshLods = true;
                // the broadleaf trees are also the orchard's: apples are hung on their leaves (WorldVillageLife)
                nature.isReadable = Path.GetFileName(assetPath).StartsWith("CommonTree_");
                return;
            }
            if (assetPath.StartsWith(Village))
            {
                // the pieces houses are put together from (View/KitHouse.cs): still models
                var village = (ModelImporter)assetImporter;
                village.animationType = ModelImporterAnimationType.None;
                village.importAnimation = false;
                village.importCameras = village.importLights = false;
                village.materialSearch = ModelImporterMaterialSearch.Everywhere;
                return;
            }
            if (assetPath.StartsWith(Props))
            {
                // things in the hands: still models; readable, their corner colours are made into parts at run time
                var props = (ModelImporter)assetImporter;
                props.animationType = ModelImporterAnimationType.None;
                props.importAnimation = false;
                props.importCameras = props.importLights = false;
                props.materialSearch = ModelImporterMaterialSearch.Everywhere;
                props.isReadable = true;
                return;
            }
            if (assetPath.StartsWith(Folder + "ModularOutfitsFantasy") && assetPath.Contains("/Modular Parts/"))
            {
                // loose parts (arms, a body without legs): no whole skeleton to make a Humanoid of
                ((ModelImporter)assetImporter).animationType = ModelImporterAnimationType.Generic;
                return;
            }
            if (!Human(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = Library(assetPath);
            importer.materialSearch = ModelImporterMaterialSearch.Everywhere;   // the textures sit in a folder of their own
            if (assetPath.Contains("FullBody")) importer.isReadable = true;   // their heads are cut out at run time
            // Unity's guess leaves out the head of a headless outfit now and then (Female_Peasant): the bone is there
            var hd = importer.humanDescription;
            if (hd.human != null && hd.human.Length > 0 && !hd.human.Any(b => b.humanName == "Head"))
            {
                var head = new HumanBone { boneName = "Head", humanName = "Head" };
                head.limit.useDefaultValues = true;
                hd.human = hd.human.Append(head).ToArray();
                importer.humanDescription = hd;
            }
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
                // the free kit's bush wears the twisted tree's red leaves (the paid one tints them in a shader)
                if (tex != null && tex.name == "Leaves_TwistedTree_C" && assetPath.Contains("Bush"))
                    tex = FindTexture(pack, "Leaves_NormalTree_C.png") ?? tex;
                if (tex != null)
                {
                    material.SetTexture("_BaseMap", tex);
                    material.SetColor("_BaseColor", Color.white);
                    if (pack == Nature.TrimEnd('/') && Cutout(tex.name)) CutOut(material);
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
            material.SetFloat("_Smoothness", pack == Nature.TrimEnd('/') ? 0.05f : 0.25f);   // cloth and skin, bark and stone: not plastic
            if (pack == Village.TrimEnd('/')) VillageMaterial(description.materialName, material);
            material.enableInstancing = true;
        }

        /// The village kit tints in its shaders what Unity's Lit cannot: the vine's grey leaves get
        /// their green and a cut-out, the window glass (almost clear there) a dark pane; plaster and
        /// stone stay matte.
        static void VillageMaterial(string name, Material m)
        {
            m.SetFloat("_Smoothness", 0.1f);
            if (name == "MI_Vine")
            {
                m.SetColor("_BaseColor", new Color(0.30f, 0.46f, 0.16f));
                CutOut(m);
            }
            else if (name == "MI_WindowGlass")
            {
                m.SetColor("_BaseColor", new Color(0.13f, 0.15f, 0.17f));
                m.SetFloat("_Smoothness", 0.7f);
            }
        }

        /// Leaves, grass and flowers are pictures with holes: their alpha cuts them out.
        static bool Cutout(string texture) => texture.StartsWith("Lea") || texture.StartsWith("Grass") || texture.StartsWith("Flowers");

        static void CutOut(Material m)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);   // both sides of a leaf card
            m.doubleSidedGI = true;
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }

        static string Pack(string path)
        {
            if (!path.StartsWith(Folder)) return null;
            var rest = path.Substring(Folder.Length);
            int slash = rest.IndexOf('/');
            var pack = slash > 0 ? rest.Substring(0, slash) : null;
            return pack is "UniversalBaseCharacters" or "ModularOutfitsFantasy" or "StylizedNatureMegaKit" or "FantasyPropsMegaKit"
                or "MedievalVillageMegaKit" ? Folder + pack : null;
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
            if (!assetPath.StartsWith(Folder + "UniversalBaseCharacters") && !assetPath.StartsWith(Folder + "ModularOutfitsFantasy")
                && !assetPath.StartsWith(Nature) && !assetPath.StartsWith(Props) && !assetPath.StartsWith(Village)) return;
            var importer = (TextureImporter)assetImporter;
            // a normal map ends so ("Bark_NormalTree" is the bark of a normal tree, not one)
            var name = Path.GetFileNameWithoutExtension(assetPath);
            importer.textureType = name.EndsWith("_Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.maxTextureSize = assetPath.StartsWith(Props) ? 512 : 1024;   // seen from above at a distance (a sword in a hand: smaller still)
        }

        /// New village pieces: list them in Resources/VillageKit.asset, which the game loads them from.
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Any(p => p.StartsWith(Village) && p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)))
                EditorApplication.delayCall += VillageKitSetup.Build;
        }
    }
}
