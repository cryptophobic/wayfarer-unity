using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Wayfarer.Editor
{
    /// Wayfarer > Apply Battle Look: the mood of the battle scene. Warm sun, soft sky light, a light
    /// haze in the distance and post-processing (colour, bloom, vignette) from a Volume Profile
    /// asset. Run it again any time; it only sets things, it never deletes. The profile is created
    /// once and then left alone, so tweaks made to it in the Inspector stay.
    public static class BattleLookSetup
    {
        public const string ProfilePath = "Assets/Wayfarer/Look/BattleLook.asset";
        const string ScenePath = "Assets/Scenes/Battle.unity";

        [MenuItem("Wayfarer/Apply Battle Look")]
        static void ApplyToBattleScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Apply();
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Wayfarer] battle look applied; press Play");
        }

        /// Applies to the scene that is open now (BattleSceneSetup calls it on a new scene).
        public static void Apply()
        {
            // sun: warm, from the side, so the units get shape and long-ish shadows
            foreach (var light in Object.FindObjectsByType<Light>())
            {
                if (light.type != LightType.Directional) continue;
                light.color = new Color(1f, 0.93f, 0.8f);
                light.intensity = 1.35f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.75f;
                light.transform.rotation = Quaternion.Euler(48f, -40f, 0f);
                EditorUtility.SetDirty(light);
                EditorUtility.SetDirty(light.transform);
            }

            // sky light from three directions instead of the grey default
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.74f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.62f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.32f, 0.24f);
            // a light haze far away, so the field fades instead of ending
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.74f, 0.83f, 0.86f);
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 90f;

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = RenderSettings.fogColor;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                EditorUtility.SetDirty(cam);
                EditorUtility.SetDirty(data);
            }

            var volume = Object.FindFirstObjectByType<Volume>();
            if (volume == null) volume = new GameObject("Look (post-processing)").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();
            EditorUtility.SetDirty(volume);

            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        static VolumeProfile Profile()
        {
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (existing != null) return existing;

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ProfilePath)!);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);

            var tone = Add<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);

            var color = Add<ColorAdjustments>(profile);
            color.postExposure.Override(0.25f);
            color.contrast.Override(12f);
            color.saturation.Override(18f);

            var white = Add<WhiteBalance>(profile);
            white.temperature.Override(8f);

            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.65f);

            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.45f);

            AssetDatabase.SaveAssets();
            return profile;
        }

        static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            c.name = typeof(T).Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }
    }
}
