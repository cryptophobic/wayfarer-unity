using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Wayfarer.Battle;

namespace Wayfarer.Editor
{
    /// Wayfarer > Build Unit Models: an Animator controller per model (the states of UnitAnims,
    /// filled with the model's own clips) and the UnitModels asset that maps unit kinds to models.
    /// KayKit characters have clips named like the states; animals (Quaternius) get theirs through
    /// a clip map. Safe to run again.
    public static class UnitModelsSetup
    {
        public const string AssetPath = "Assets/Wayfarer/Animation/UnitModels.asset";
        const string ControllerFolder = "Assets/Wayfarer/Animation";
        const string Models = KayKitImport.Folder + "Adventurers/";

        // unit kind -> KayKit model and the props it holds
        static readonly (string kind, string model, string[] props)[] Cast =
        {
            ("knight", "Knight", new[] { "1H_Sword", "Badge_Shield" }),               // Гарт
            ("rogue", "Rogue", new[] { "Knife", "Knife_Offhand" }),                    // Рен
            ("mage", "Mage", new[] { "2H_Staff" }),                                    // Каел
            ("monk", "RogueHooded", new string[0]),                                    // Елі: never strikes
            ("brigand", "Barbarian", new[] { "1H_Axe", "Barbarian_Round_Shield" }),
            // people of the world map (entities.json npc kinds); "villager" stands in for unknown kinds
            ("shepherd", "RogueHooded", new string[0]),
            ("woodcutter", "Barbarian", new[] { "1H_Axe" }),
            ("beekeeper", "Barbarian", new[] { "Mug" }),
            ("frog catcher", "Rogue", new string[0]),
            ("villager", "RogueHooded", new string[0]),
            ("scholar", "Mage", new[] { "Spellbook_open" }),
            ("farmer", "Barbarian", new string[0]),
            ("hunter", "Rogue", new[] { "1H_Crossbow" }),
            ("treasure hunter", "RogueHooded", new[] { "Knife" }),
        };

        static UnitModels.Swatch S(int index, float r, float g, float b, string note) => new(index, new Color(r, g, b), note);

        // what the people wear and carry on the world map (UnitModels.Entry.accessories); filled into an empty list only
        static readonly (string kind, string[] things)[] Accessories =
        {
            ("shepherd", new[] { "crook" }),
            ("beekeeper", new[] { "veil hat" }),
            ("farmer", new[] { "straw hat", "pitchfork" }),
            ("frog catcher", new[] { "net" }),
            ("hunter", new[] { "quiver" }),
            ("treasure hunter", new[] { "lantern" }),
            ("villager", new[] { "basket" }),
        };

        // the people's own looks: recoloured palette strips (which strip is which part was read from
        // the models' UVs) and parts taken off. Filled only into an empty entry, so tweaks survive a rebuild.
        static readonly (string kind, UnitModels.Swatch[] swatches, string[] hide)[] Looks =
        {
            ("shepherd", new[]
            {
                S(9, 0.55f, 0.40f, 0.26f, "капюшон и плащ"),
                S(8, 0.78f, 0.70f, 0.55f, "туника и рукава"),
                S(15, 0.36f, 0.26f, 0.18f, "штаны"),
            }, new string[0]),
            ("woodcutter", new[]
            {
                S(8, 0.62f, 0.22f, 0.18f, "рубаха"),
                S(9, 0.52f, 0.18f, 0.15f, "рубаха, тень"),
                S(15, 0.40f, 0.30f, 0.22f, "штаны"),
            }, new string[0]),
            ("beekeeper", new[]
            {
                S(8, 0.86f, 0.68f, 0.25f, "рубаха"),
                S(9, 0.78f, 0.60f, 0.20f, "рубаха, тень"),
                S(1, 0.55f, 0.38f, 0.22f, "волосы"),
            }, new[] { "Barbarian_Hat", "Barbarian_Cape" }),
            ("frog catcher", new[]
            {
                S(8, 0.42f, 0.48f, 0.25f, "куртка"),
                S(9, 0.50f, 0.56f, 0.30f, "куртка и плащ"),
                S(1, 0.65f, 0.30f, 0.15f, "волосы"),
            }, new string[0]),
            ("villager", new[]
            {
                S(9, 0.35f, 0.42f, 0.55f, "капюшон и плащ"),
                S(8, 0.30f, 0.36f, 0.46f, "туника"),
            }, new string[0]),
            ("scholar", new[]                       // a reader in a plain robe, no wizard's hat
            {
                S(8, 0.46f, 0.41f, 0.35f, "мантия"),
                S(9, 0.40f, 0.35f, 0.30f, "мантия, тень"),
                S(10, 0.20f, 0.26f, 0.42f, "плащ"),
                S(15, 0.30f, 0.27f, 0.24f, "низ мантии"),
            }, new[] { "Mage_Hat" }),
            ("farmer", new[]
            {
                S(8, 0.46f, 0.56f, 0.30f, "рубаха"),
                S(9, 0.40f, 0.49f, 0.26f, "рубаха, тень"),
                S(15, 0.45f, 0.33f, 0.22f, "штаны"),
                S(1, 0.78f, 0.62f, 0.32f, "волосы"),
            }, new[] { "Barbarian_Hat", "Barbarian_Cape" }),
            ("hunter", new[]
            {
                S(8, 0.34f, 0.38f, 0.22f, "куртка"),
                S(9, 0.42f, 0.32f, 0.20f, "куртка и плащ"),
                S(15, 0.30f, 0.24f, 0.18f, "штаны"),
            }, new string[0]),
            ("treasure hunter", new[]
            {
                S(9, 0.50f, 0.18f, 0.15f, "капюшон и плащ"),
                S(8, 0.26f, 0.23f, 0.21f, "туника"),
                S(15, 0.22f, 0.20f, 0.18f, "штаны"),
            }, new string[0]),
        };

        const string Animals = QuaterniusImport.Folder + "UltimateAnimatedAnimals/";

        // animal kinds: model, size on the board, a natural coat (by material name)
        // (lengths are in battle cells next to the KayKit heroes; the world map scales them down with its people)
        static readonly (string kind, string model, float length, UnitModels.Tint[] coat)[] Beasts =
        {
            ("wolf", "Wolf", 1.45f, new[]   // about waist-high to the KayKit heroes
            {
                new UnitModels.Tint("Main", new Color(0.5f, 0.46f, 0.41f)),        // grey-brown back
                new UnitModels.Tint("Main_Light", new Color(0.84f, 0.79f, 0.7f)),  // cream belly and muzzle
                new UnitModels.Tint("Nose", new Color(0.1f, 0.09f, 0.09f)),
            }),
            ("fox", "Fox", 0.85f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.84f, 0.42f, 0.16f)),        // red coat
                new UnitModels.Tint("Main_Light", new Color(0.95f, 0.92f, 0.86f)),  // white chest and tail tip
                new UnitModels.Tint("Black", new Color(0.13f, 0.11f, 0.1f)),       // dark legs and ear tips
            }),
            ("deer", "Deer", 1.5f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.62f, 0.42f, 0.25f)),
                new UnitModels.Tint("Main_Dark", new Color(0.43f, 0.29f, 0.18f)),
                new UnitModels.Tint("Main_Light", new Color(0.9f, 0.85f, 0.75f)),
                new UnitModels.Tint("Muzzle", new Color(0.2f, 0.15f, 0.12f)),
            }),
            ("stag", "Stag", 1.7f, new UnitModels.Tint[0]),          // its own colours (unnamed materials)
            ("cow", "Cow", 1.7f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.56f, 0.36f, 0.22f)),        // brown with white patches
                new UnitModels.Tint("Main_Light", new Color(0.92f, 0.89f, 0.82f)),
                new UnitModels.Tint("Muzzle", new Color(0.84f, 0.64f, 0.58f)),
                new UnitModels.Tint("Horns", new Color(0.86f, 0.81f, 0.7f)),
                new UnitModels.Tint("Hooves", new Color(0.2f, 0.18f, 0.16f)),
            }),
            ("bull", "Bull", 1.8f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.24f, 0.19f, 0.16f)),
                new UnitModels.Tint("Main_Light", new Color(0.44f, 0.34f, 0.27f)),
                new UnitModels.Tint("Muzzle", new Color(0.3f, 0.25f, 0.23f)),
                new UnitModels.Tint("Horns", new Color(0.86f, 0.81f, 0.7f)),
                new UnitModels.Tint("Hooves", new Color(0.18f, 0.16f, 0.14f)),
            }),
            ("horse", "Horse", 1.9f, new[]                          // bay
            {
                new UnitModels.Tint("Main", new Color(0.46f, 0.27f, 0.15f)),
                new UnitModels.Tint("Main_Dark", new Color(0.3f, 0.18f, 0.1f)),
                new UnitModels.Tint("Main_Light", new Color(0.56f, 0.35f, 0.2f)),
                new UnitModels.Tint("Hair", new Color(0.1f, 0.08f, 0.07f)),             // black mane and tail
                new UnitModels.Tint("Muzzle", new Color(0.25f, 0.18f, 0.14f)),
                new UnitModels.Tint("Hooves", new Color(0.2f, 0.18f, 0.16f)),
            }),
            ("white horse", "Horse_White", 1.9f, new UnitModels.Tint[0]),
            ("donkey", "Donkey", 1.4f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.5f, 0.47f, 0.44f)),
                new UnitModels.Tint("Main_Dark", new Color(0.31f, 0.29f, 0.27f)),
                new UnitModels.Tint("Main_Light", new Color(0.82f, 0.8f, 0.76f)),
                new UnitModels.Tint("Hair", new Color(0.2f, 0.18f, 0.17f)),
                new UnitModels.Tint("Muzzle", new Color(0.86f, 0.84f, 0.8f)),
            }),
            ("alpaca", "Alpaca", 1.3f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.88f, 0.82f, 0.7f)),
                new UnitModels.Tint("Main_Dark", new Color(0.6f, 0.5f, 0.38f)),
                new UnitModels.Tint("Main_Light", new Color(0.95f, 0.92f, 0.85f)),
                new UnitModels.Tint("Muzzle", new Color(0.5f, 0.4f, 0.32f)),
            }),
            ("husky", "Husky", 1.05f, new UnitModels.Tint[0]),
            ("shiba", "ShibaInu", 0.85f, new[]
            {
                new UnitModels.Tint("Main", new Color(0.85f, 0.55f, 0.28f)),
                new UnitModels.Tint("Main_Light", new Color(0.96f, 0.92f, 0.85f)),
                new UnitModels.Tint("Black", new Color(0.13f, 0.11f, 0.1f)),
            }),
        };

        /// Which clip of a four-legged animal plays each UnitAnims state: every blow is its attack,
        /// sitting and listening is idling with the head low, a guard is just standing alert.
        /// Names differ a little across the pack: '|' separates the candidates, the first found wins.
        static string AnimalClip(string state) => state switch
        {
            UnitAnims.Idle => "Idle",
            UnitAnims.Walk => "Walk",
            UnitAnims.Guarding or UnitAnims.Block or UnitAnims.StandUp or UnitAnims.Cheer => "Idle_2",
            UnitAnims.Sitting or UnitAnims.SitDown => "Idle_2_HeadLow|Idle_Headlow",
            UnitAnims.Hit => "Idle_HitReact_Left",
            UnitAnims.BlockHit => "Idle_HitReact_Right|Idle_HitReact_Left",
            UnitAnims.Death => "Death",
            UnitAnims.Interact => "Eating",
            UnitAnims.Dodge => "Gallop_Jump",
            _ => "Attack|Attack_Headbutt",
        };

        [MenuItem("Wayfarer/Build Unit Models")]
        public static UnitModels Build()
        {
            Directory.CreateDirectory(ControllerFolder);
            var asset = AssetDatabase.LoadAssetAtPath<UnitModels>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<UnitModels>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }
            var controllers = new Dictionary<string, AnimatorController>();
            foreach (var (kind, model, props) in Cast)
            {
                var path = Models + model + ".fbx";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { Debug.LogWarning($"[Wayfarer] {path} not found; {kind} stays a primitive"); continue; }
                if (!controllers.TryGetValue(model, out var controller))
                    controllers[model] = controller = BuildController(model, path);
                var entry = asset.entries.Find(e => e.kind == kind);
                if (entry == null) asset.entries.Add(entry = new UnitModels.Entry { kind = kind });
                entry.model = go;
                entry.controller = controller;
                entry.props = props;
                int carry = System.Array.FindIndex(Accessories, a => a.kind == kind);
                if (carry >= 0 && entry.accessories.Length == 0) entry.accessories = Accessories[carry].things;
                int look = System.Array.FindIndex(Looks, l => l.kind == kind);
                if (look >= 0 && entry.swatches.Length == 0 && entry.hide.Length == 0)
                {
                    entry.swatches = Looks[look].swatches;
                    entry.hide = Looks[look].hide;
                }
            }
            foreach (var (kind, model, length, coat) in Beasts)
            {
                var path = Animals + model + ".fbx";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { Debug.LogWarning($"[Wayfarer] {path} not found; {kind} stays a primitive"); continue; }
                if (!controllers.TryGetValue(model, out var controller))
                    controllers[model] = controller = BuildController(model, path, AnimalClip);
                var entry = asset.entries.Find(e => e.kind == kind);
                if (entry == null) asset.entries.Add(entry = new UnitModels.Entry { kind = kind });
                entry.model = go;
                entry.controller = controller;
                entry.props = new string[0];
                if (entry.fitLength <= 0f) entry.fitLength = length;   // tweaks in the Inspector survive a rebuild
                if (entry.colors.Length == 0)
                {
                    entry.colors = coat;
                    entry.colorVariation = 0.12f;
                }
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Wayfarer] {AssetPath}: {asset.entries.Count} kinds with models");
            return asset;
        }

        /// clipFor: the clip that plays a UnitAnims state (null = the clip named like the state).
        static AnimatorController BuildController(string model, string fbxPath, System.Func<string, string> clipFor = null)
        {
            clipFor ??= s => s;
            Dictionary<string, AnimationClip> Clips() => AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .GroupBy(c => QuaterniusImport.Short(c.name)).ToDictionary(g => g.Key, g => g.First());   // "Armature|Walk" -> "Walk"
            var clips = Clips();
            if (!clips.TryGetValue(clipFor(UnitAnims.Idle), out var idleClip) || !idleClip.isLooping)
            {
                AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);   // the import postprocessors set the loops
                clips = Clips();
            }

            var path = $"{ControllerFolder}/{model}.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter(UnitAnims.RestParam, AnimatorControllerParameterType.Int);
            var sm = controller.layers[0].stateMachine;

            AnimatorState State(string name)
            {
                AnimationClip clip = null;
                foreach (var candidate in clipFor(name).Split('|'))
                    if (clips.TryGetValue(candidate, out clip)) break;
                if (clip == null) { Debug.LogWarning($"[Wayfarer] {model}: no clip {clipFor(name)} for {name}"); return null; }
                var s = sm.AddState(name);
                s.motion = clip;
                s.writeDefaultValues = true;
                return s;
            }

            var rest = new Dictionary<int, AnimatorState>();
            foreach (var name in UnitAnims.Resting)
            {
                var s = State(name);
                if (name == UnitAnims.Idle) { sm.defaultState = s; rest[UnitAnims.RestIdle] = s; }
                if (name == UnitAnims.Guarding) rest[UnitAnims.RestGuard] = s;
                if (name == UnitAnims.Sitting) rest[UnitAnims.RestSit] = s;
            }
            foreach (var name in UnitAnims.OneShot)
            {
                var s = State(name);
                if (s == null) continue;
                foreach (var (value, to) in rest)
                {
                    var t = s.AddTransition(to);
                    t.hasExitTime = true;
                    t.exitTime = 0.85f;
                    t.duration = 0.15f;
                    t.AddCondition(AnimatorConditionMode.Equals, value, UnitAnims.RestParam);
                }
            }
            foreach (var name in UnitAnims.Final) State(name);
            EditorUtility.SetDirty(controller);
            return controller;
        }
    }
}
