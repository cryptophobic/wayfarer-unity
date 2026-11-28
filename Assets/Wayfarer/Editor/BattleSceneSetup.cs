using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Wayfarer.Battle;
using Wayfarer.View;

namespace Wayfarer.Editor
{
    /// Wayfarer > Create Battle Scene: light, a MapCamera and a BattleView fed every battle in
    /// Assets/Wayfarer/Battles (written by tools/export_battle.py) and the unit models (built by
    /// Wayfarer > Build Unit Models if missing). Run it again after adding battles.
    public static class BattleSceneSetup
    {
        const string ScenePath = "Assets/Scenes/Battle.unity";
        const string BattlesFolder = "Assets/Wayfarer/Battles";

        [MenuItem("Wayfarer/Create Battle Scene")]
        static void Create()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var battles = AssetDatabase.FindAssets("t:TextAsset", new[] { BattlesFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".json"))
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<TextAsset>)
                .ToArray();
            if (battles.Length == 0) Debug.LogWarning($"[Wayfarer] no battles in {BattlesFolder}");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent<Light>(out var light))
                {
                    light.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
                    light.shadows = LightShadows.Soft;
                }

            var cam = Camera.main;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            var mapCam = cam.gameObject.AddComponent<MapCamera>();
            var cso = new SerializedObject(mapCam);
            cso.FindProperty("pitch").floatValue = 58f;
            cso.FindProperty("distanceRange").vector2Value = new Vector2(5f, 60f);
            cso.ApplyModifiedPropertiesWithoutUndo();

            var go = new GameObject("Battle Replay");
            var view = go.AddComponent<BattleView>();
            var so = new SerializedObject(view);
            var list = so.FindProperty("battles");
            list.arraySize = battles.Length;
            for (int i = 0; i < battles.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = battles[i];
            so.FindProperty("baseMaterial").objectReferenceValue = WorldSceneSetup.LitMaterial();
            so.FindProperty("mapCamera").objectReferenceValue = mapCam;
            var models = AssetDatabase.LoadAssetAtPath<UnitModels>(UnitModelsSetup.AssetPath);
            so.FindProperty("models").objectReferenceValue = models != null ? models : UnitModelsSetup.Build();
            so.ApplyModifiedPropertiesWithoutUndo();

            BattleLookSetup.Apply();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[Wayfarer] created {ScenePath} with {battles.Length} battles; press Play");
        }
    }
}
