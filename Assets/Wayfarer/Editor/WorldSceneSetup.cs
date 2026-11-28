using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Wayfarer.View;

namespace Wayfarer.Editor
{
    /// Wayfarer > Create World Scene: a scene with light, a MapCamera and a WorldView fed Worlds/world_42/.
    public static class WorldSceneSetup
    {
        const string ScenePath = "Assets/Scenes/World.unity";
        const string ManifestPath = "Assets/Wayfarer/Worlds/world_42/manifest.json";
        const string MaterialPath = "Assets/Wayfarer/Materials/WorldLit.mat";

        [MenuItem("Wayfarer/Create World Scene")]
        static void Create()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var manifest = AssetDatabase.LoadAssetAtPath<TextAsset>(ManifestPath);
            if (manifest == null) { Debug.LogError($"[Wayfarer] {ManifestPath} not found"); return; }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent<Light>(out var light))
                {
                    light.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
                    light.shadows = LightShadows.Soft;
                }
            }

            var worldGo = new GameObject("World");
            var view = worldGo.AddComponent<WorldView>();
            var so = new SerializedObject(view);
            so.FindProperty("manifest").objectReferenceValue = manifest;   // OnValidate collects the documents
            so.FindProperty("baseMaterial").objectReferenceValue = LitMaterial();
            so.ApplyModifiedPropertiesWithoutUndo();

            var cam = Camera.main;
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 600f;
            var mapCam = cam.gameObject.AddComponent<MapCamera>();
            var cso = new SerializedObject(mapCam);
            cso.FindProperty("world").objectReferenceValue = view;
            cso.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[Wayfarer] created {ScenePath}; press Play to build the world");
        }

        /// A material asset (not Shader.Find at runtime), so player builds keep the URP Lit shader.
        internal static Material LitMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat != null) return mat;
            var shader = GraphicsSettings.currentRenderPipeline != null
                ? GraphicsSettings.currentRenderPipeline.defaultShader
                : Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader) { name = "WorldLit" };
            System.IO.Directory.CreateDirectory("Assets/Wayfarer/Materials");
            AssetDatabase.CreateAsset(mat, MaterialPath);
            return mat;
        }
    }
}
