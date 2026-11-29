using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Wayfarer.Editor
{
    /// Wayfarer > Apply Look: the mood of the battle and the world scenes. Warm sun, soft sky light,
    /// a haze in the distance and post-processing (colour, bloom, vignette) from one Volume Profile
    /// asset both scenes share; also puts both scenes in the build. Run it again any time; it only
    /// sets things, it never deletes. The profile is created once and then left alone, so tweaks
    /// made to it in the Inspector stay.
    public static class BattleLookSetup
    {
        public const string ProfilePath = "Assets/Wayfarer/Look/BattleLook.asset";
        const string BattleScene = "Assets/Scenes/Battle.unity";
        const string WorldScene = "Assets/Scenes/World.unity";

        [MenuItem("Wayfarer/Apply Look (Battle and World)")]
        static void ApplyToScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var current = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;

            var battle = EditorSceneManager.OpenScene(BattleScene, OpenSceneMode.Single);
            Apply();
            EditorSceneManager.SaveScene(battle);

            // the world is big: the haze starts far away, and its sky stays (a gradient, not a flat colour)
            var world = EditorSceneManager.OpenScene(WorldScene, OpenSceneMode.Single);
            Apply(fogStart: 90f, fogEnd: 300f, keepSky: true);
            EditorSceneManager.SaveScene(world);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(WorldScene, true),
                new EditorBuildSettingsScene(BattleScene, true),
            };
            if (!string.IsNullOrEmpty(current)) EditorSceneManager.OpenScene(current, OpenSceneMode.Single);
            Debug.Log("[Wayfarer] look applied to Battle and World, both in the build; press Play");
        }

        /// Applies to the scene that is open now (BattleSceneSetup calls it on a new scene).
        public static void Apply(float fogStart = 30f, float fogEnd = 90f, bool keepSky = false)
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
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;

            var cam = Camera.main;
            if (cam != null)
            {
                if (!keepSky)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = RenderSettings.fogColor;
                }
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                EditorUtility.SetDirty(cam);
                EditorUtility.SetDirty(data);
            }

            var volume = Object.FindAnyObjectByType<Volume>();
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
