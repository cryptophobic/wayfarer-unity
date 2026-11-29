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
        };

        const string Animals = QuaterniusImport.Folder + "UltimateAnimatedAnimals/";

        // animal kinds: model, size on the board, a natural coat (by material name)
        static readonly (string kind, string model, float length, UnitModels.Tint[] coat)[] Beasts =
        {
            ("wolf", "Wolf", 1.45f, new[]   // about waist-high to the KayKit heroes
            {
                new UnitModels.Tint("Main", new Color(0.50f, 0.46f, 0.41f)),        // grey-brown back
                new UnitModels.Tint("Main_Light", new Color(0.84f, 0.79f, 0.70f)),  // cream belly and muzzle
                new UnitModels.Tint("Nose", new Color(0.10f, 0.09f, 0.09f)),
            }),
        };

        /// Which clip of a four-legged animal plays each UnitAnims state: every blow is its attack,
        /// sitting and listening is idling with the head low, a guard is just standing alert.
        static string AnimalClip(string state) => state switch
        {
            UnitAnims.Idle => "Idle",
            UnitAnims.Walk => "Walk",
            UnitAnims.Guarding or UnitAnims.Block or UnitAnims.StandUp or UnitAnims.Cheer => "Idle_2",
            UnitAnims.Sitting or UnitAnims.SitDown => "Idle_2_HeadLow",
            UnitAnims.Hit => "Idle_HitReact_Left",
            UnitAnims.BlockHit => "Idle_HitReact_Right",
            UnitAnims.Death => "Death",
            UnitAnims.Interact => "Eating",
            UnitAnims.Dodge => "Gallop_Jump",
            _ => "Attack",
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
                entry.fitLength = length;
                entry.colors = coat;
                entry.colorVariation = 0.12f;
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
                if (!clips.TryGetValue(clipFor(name), out var clip)) { Debug.LogWarning($"[Wayfarer] {model}: no clip {clipFor(name)} for {name}"); return null; }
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
