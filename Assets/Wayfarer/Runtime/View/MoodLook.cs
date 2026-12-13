using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Wayfarer.View
{
    /// The mood of a place: colour grading, the sun, the ambient light and the haze, per biome, so a
    /// sunny village and a grim ruin sit side by side (as BG3 plays light against dark). Crossing
    /// into another region the picture flows into its mood over a couple of seconds. It drives a
    /// Volume of its own on top of the scene's look (Apply Look) and the scene's sun and fog; the
    /// scene's own values come back when it is switched off. Moods and which biome wears which are
    /// in the Inspector; "Показать одно настроение" shows one everywhere, to compare.
    [DisallowMultipleComponent]
    public sealed class MoodLook : MonoBehaviour
    {
        [Serializable]
        public sealed class Mood
        {
            public string name = "Настрій";
            [Header("Колір")]
            [Range(-100f, 60f)] public float saturation;
            [Range(-50f, 60f)] public float contrast = 10f;
            [Range(-1.5f, 1.5f)] public float exposure;
            [Tooltip("Тёплый (+) или холодный (−) свет кадра")]
            [Range(-60f, 60f)] public float temperature;
            [Tooltip("Цвет теней (раздельное тонирование)")]
            public Color shadows = new(0.5f, 0.5f, 0.5f);
            [Tooltip("Цвет светлых мест")]
            public Color highlights = new(0.5f, 0.5f, 0.5f);
            [Tooltip("Общий оттенок кадра (белый — без оттенка)")]
            public Color filter = Color.white;
            [Range(0f, 0.6f)] public float vignette = 0.24f;
            [Header("Сонце")]
            public Color sun = new(1f, 0.93f, 0.8f);
            [Range(0f, 2.5f)] public float sunIntensity = 1.35f;
            [Tooltip("Высота солнца: 15 — низкое, длинные тени; 60 — полдень")]
            [Range(8f, 80f)] public float sunHeight = 48f;
            [Range(0f, 1f)] public float shadowStrength = 0.75f;
            [Header("Навколишнє світло й серпанок")]
            public Color ambientSky = new(0.64f, 0.74f, 0.88f);
            public Color ambientEquator = new(0.56f, 0.62f, 0.50f);
            public Color ambientGround = new(0.30f, 0.32f, 0.24f);
            public Color fog = new(0.74f, 0.83f, 0.86f);
            [Tooltip("Дальность дымки: 1 — как в сцене, 0.5 — вдвое ближе (плотнее)")]
            [Range(0.2f, 2f)] public float fogDistance = 1f;

            public Mood Copy() => (Mood)MemberwiseClone();

            public static Mood Lerp(Mood a, Mood b, float t)
            {
                var m = a.Copy();
                m.saturation = Mathf.Lerp(a.saturation, b.saturation, t);
                m.contrast = Mathf.Lerp(a.contrast, b.contrast, t);
                m.exposure = Mathf.Lerp(a.exposure, b.exposure, t);
                m.temperature = Mathf.Lerp(a.temperature, b.temperature, t);
                m.shadows = Color.Lerp(a.shadows, b.shadows, t);
                m.highlights = Color.Lerp(a.highlights, b.highlights, t);
                m.filter = Color.Lerp(a.filter, b.filter, t);
                m.vignette = Mathf.Lerp(a.vignette, b.vignette, t);
                m.sun = Color.Lerp(a.sun, b.sun, t);
                m.sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t);
                m.sunHeight = Mathf.Lerp(a.sunHeight, b.sunHeight, t);
                m.shadowStrength = Mathf.Lerp(a.shadowStrength, b.shadowStrength, t);
                m.ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t);
                m.ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t);
                m.ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t);
                m.fog = Color.Lerp(a.fog, b.fog, t);
                m.fogDistance = Mathf.Lerp(a.fogDistance, b.fogDistance, t);
                return m;
            }
        }

        [Serializable]
        public sealed class BiomeMood
        {
            public string biome;
            public string mood;
        }

        [Tooltip("Включить настроения (выключено — картинка как была)")]
        [SerializeField] bool moodsOn = true;
        [Tooltip("Показать одно настроение везде (для сравнения): его имя из списка ниже; пусто — по биомам")]
        [SerializeField] string showOnly = "";
        [Tooltip("За сколько секунд картинка перетекает в настроение нового места")]
        [Range(0.2f, 6f)] [SerializeField] float blendSeconds = 2f;
        // renamed from "moods" so retuned defaults reach the scene (Unity keeps a field's old values)
        [SerializeField] List<Mood> moodList = DefaultMoods();
        // renamed from "biomes" so the village's feast night reaches the scene (Unity keeps a field's old values)
        [SerializeField] List<BiomeMood> biomeMoods = new()
        {
            new() { biome = "village", mood = "Святкова ніч" },
            new() { biome = "meadow", mood = "Ясний день" },
            new() { biome = "lake", mood = "Ясний день" },
            new() { biome = "forest", mood = "Лісова тінь" },
            new() { biome = "hills", mood = "Вітряні пагорби" },
            new() { biome = "swamp", mood = "Болото" },
            new() { biome = "ruins", mood = "Руїни" },
            new() { biome = "tower", mood = "Надвечір'я" },
        };

        static List<Mood> DefaultMoods() => new()
        {
            new Mood   // the village: warm and sunny, a place to breathe, but the grass no longer acid
            {
                name = "Сонячне село", saturation = -10f, contrast = 14f, exposure = 0.12f, temperature = 14f,
                shadows = new Color(0.5f, 0.46f, 0.46f), highlights = new Color(0.58f, 0.52f, 0.42f), vignette = 0.24f,
                filter = new Color(1f, 0.97f, 0.9f),
                sun = new Color(1f, 0.88f, 0.7f), sunIntensity = 1.45f, sunHeight = 46f, shadowStrength = 0.78f,
                ambientSky = new Color(0.62f, 0.68f, 0.8f), ambientEquator = new Color(0.58f, 0.56f, 0.46f),
                fog = new Color(0.82f, 0.8f, 0.72f),
            },
            new Mood   // open country: clear, a little drier than the village
            {
                name = "Ясний день", saturation = -12f, contrast = 16f, exposure = 0.1f, temperature = 4f,
                shadows = new Color(0.44f, 0.5f, 0.56f), highlights = new Color(0.56f, 0.52f, 0.45f), vignette = 0.26f,
                sun = new Color(1f, 0.94f, 0.82f), sunIntensity = 1.35f, sunHeight = 44f, shadowStrength = 0.8f,
                ambientSky = new Color(0.6f, 0.68f, 0.8f), ambientEquator = new Color(0.5f, 0.54f, 0.46f),
            },
            new Mood   // the forest: green dusk under the trees, cool shadows
            {
                name = "Лісова тінь", saturation = -22f, contrast = 22f, exposure = -0.15f, temperature = -4f,
                shadows = new Color(0.4f, 0.52f, 0.5f), highlights = new Color(0.55f, 0.55f, 0.44f), vignette = 0.34f,
                filter = new Color(0.94f, 1f, 0.94f),
                sun = new Color(0.95f, 0.95f, 0.82f), sunIntensity = 1.15f, sunHeight = 40f, shadowStrength = 0.88f,
                ambientSky = new Color(0.48f, 0.58f, 0.6f), ambientEquator = new Color(0.38f, 0.46f, 0.38f), ambientGround = new Color(0.2f, 0.24f, 0.18f),
                fog = new Color(0.56f, 0.66f, 0.62f), fogDistance = 0.8f,
            },
            new Mood   // the hills: overcast, wind, cold grey
            {
                name = "Вітряні пагорби", saturation = -32f, contrast = 14f, exposure = -0.05f, temperature = -12f,
                shadows = new Color(0.42f, 0.48f, 0.58f), highlights = new Color(0.52f, 0.52f, 0.52f), vignette = 0.3f,
                sun = new Color(0.86f, 0.9f, 0.96f), sunIntensity = 0.95f, sunHeight = 36f, shadowStrength = 0.55f,
                ambientSky = new Color(0.62f, 0.66f, 0.72f), ambientEquator = new Color(0.5f, 0.52f, 0.5f), ambientGround = new Color(0.28f, 0.29f, 0.27f),
                fog = new Color(0.66f, 0.7f, 0.74f), fogDistance = 0.7f,
            },
            new Mood   // the swamp: sickly yellow-green, a close haze
            {
                name = "Болото", saturation = -36f, contrast = 18f, exposure = -0.25f, temperature = 6f,
                shadows = new Color(0.44f, 0.5f, 0.42f), highlights = new Color(0.58f, 0.56f, 0.4f), vignette = 0.38f,
                filter = new Color(0.96f, 1f, 0.86f),
                sun = new Color(0.92f, 0.9f, 0.72f), sunIntensity = 0.9f, sunHeight = 30f, shadowStrength = 0.6f,
                ambientSky = new Color(0.5f, 0.54f, 0.46f), ambientEquator = new Color(0.42f, 0.44f, 0.34f), ambientGround = new Color(0.22f, 0.22f, 0.16f),
                fog = new Color(0.58f, 0.62f, 0.5f), fogDistance = 0.45f,
            },
            new Mood   // the ruins: cold, drained, something is wrong here
            {
                name = "Руїни", saturation = -40f, contrast = 22f, exposure = -0.1f, temperature = -16f,
                shadows = new Color(0.4f, 0.44f, 0.56f), highlights = new Color(0.52f, 0.52f, 0.55f), vignette = 0.38f,
                sun = new Color(0.8f, 0.84f, 0.96f), sunIntensity = 1.0f, sunHeight = 26f, shadowStrength = 0.85f,
                ambientSky = new Color(0.5f, 0.54f, 0.64f), ambientEquator = new Color(0.42f, 0.44f, 0.48f), ambientGround = new Color(0.22f, 0.22f, 0.24f),
                fog = new Color(0.46f, 0.5f, 0.58f), fogDistance = 0.55f,
            },
            new Mood   // the village on the feast night: moonlight and blue dusk, warm lanterns
            {
                name = "Святкова ніч", saturation = -18f, contrast = 18f, exposure = -0.55f, temperature = -18f,
                shadows = new Color(0.36f, 0.42f, 0.62f), highlights = new Color(0.6f, 0.52f, 0.42f), vignette = 0.4f,
                filter = new Color(0.82f, 0.88f, 1f),
                sun = new Color(0.62f, 0.72f, 1f), sunIntensity = 0.45f, sunHeight = 52f, shadowStrength = 0.6f,
                ambientSky = new Color(0.2f, 0.26f, 0.42f), ambientEquator = new Color(0.16f, 0.2f, 0.3f), ambientGround = new Color(0.08f, 0.09f, 0.12f),
                fog = new Color(0.12f, 0.16f, 0.27f), fogDistance = 0.8f,
            },
            new Mood   // the tower: late gold, long shadows, the end of the road
            {
                name = "Надвечір'я", saturation = -8f, contrast = 20f, exposure = -0.1f, temperature = 24f,
                shadows = new Color(0.46f, 0.42f, 0.56f), highlights = new Color(0.62f, 0.5f, 0.38f), vignette = 0.34f,
                sun = new Color(1f, 0.72f, 0.45f), sunIntensity = 1.5f, sunHeight = 14f, shadowStrength = 0.85f,
                ambientSky = new Color(0.56f, 0.52f, 0.62f), ambientEquator = new Color(0.56f, 0.46f, 0.4f), ambientGround = new Color(0.24f, 0.2f, 0.2f),
                fog = new Color(0.86f, 0.66f, 0.52f), fogDistance = 0.85f,
            },
        };

        Volume volume;
        VolumeProfile profile;
        ColorAdjustments color;
        WhiteBalance white;
        SplitToning split;
        Vignette vignetteFx;
        Light sunLight;
        float sunYaw;
        float fogStart, fogEnd;
        (Color sky, Color eq, Color ground, Color fog, AmbientMode mode, bool fogOn, Color sun, float intensity, float strength, Quaternion rot) original;
        Mood current, target;
        string biome = "";

        /// The hero stepped into a region of this biome.
        public void EnterBiome(string b) => EnterBiome(b, false);

        /// instant: no flowing over, the mood is there at once (a battle opening behind a fade).
        public void EnterBiome(string b, bool instant)
        {
            biome = b ?? "";
            target = Pick();
            if (instant && volume != null)
            {
                current = target.Copy();
                Apply(current);
            }
        }

        /// The next mood to show everywhere (the L key, to see a place in another light); after the
        /// last, back to each place its own. Returns what is shown now.
        public string NextLook()
        {
            int i = string.IsNullOrEmpty(showOnly) ? -1 : moodList.FindIndex(m => m.name == showOnly);
            i++;
            showOnly = i < moodList.Count ? moodList[i].name : "";
            bool en = Lang.Current == "en";
            if (string.IsNullOrEmpty(showOnly)) return en ? "light: as meant for each place" : "свет: как задумано для места";
            return (en ? "light: " : "свет: ") + Shown(showOnly, en);
        }

        // the moods' names for work on the look, in Russian and English (the list keeps its own names)
        static readonly Dictionary<string, (string ru, string en)> Names = new()
        {
            ["Сонячне село"] = ("Солнечная деревня", "Sunny village"),
            ["Ясний день"] = ("Ясный день", "Clear day"),
            ["Лісова тінь"] = ("Лесная тень", "Forest shade"),
            ["Вітряні пагорби"] = ("Ветреные холмы", "Windy hills"),
            ["Болото"] = ("Болото", "Swamp"),
            ["Руїни"] = ("Руины", "Ruins"),
            ["Святкова ніч"] = ("Праздничная ночь", "Festive night"),
            ["Надвечір'я"] = ("Предвечерье", "Late afternoon"),
        };

        static string Shown(string name, bool en) => Names.TryGetValue(name, out var n) ? (en ? n.en : n.ru) : name;

        Mood Pick()
        {
            string name = !string.IsNullOrEmpty(showOnly) ? showOnly : biomeMoods.Find(x => x.biome == biome)?.mood;
            return moodList.Find(m => m.name == name) ?? moodList.Find(m => m.name == "Ясний день") ?? (moodList.Count > 0 ? moodList[0] : new Mood());
        }

        /// Moods added to the code after the scene was saved: the scene's list gets them (by name),
        /// the ones already there stay as tuned.
        void AddNewMoods()
        {
            foreach (var m in DefaultMoods())
                if (!moodList.Exists(x => x.name == m.name)) moodList.Add(m);
        }

        void OnValidate() => AddNewMoods();

        void OnEnable()
        {
            AddNewMoods();
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Mood";
            color = profile.Add<ColorAdjustments>(true);
            white = profile.Add<WhiteBalance>(true);
            split = profile.Add<SplitToning>(true);
            vignetteFx = profile.Add<Vignette>(true);
            var go = new GameObject("Mood (post-processing)") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;   // over the scene's look
            volume.sharedProfile = profile;

            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional && l.gameObject.scene == gameObject.scene) { sunLight = l; break; }
            original = (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor,
                        RenderSettings.fogColor, RenderSettings.ambientMode, RenderSettings.fog,
                        sunLight ? sunLight.color : Color.white, sunLight ? sunLight.intensity : 1f,
                        sunLight ? sunLight.shadowStrength : 1f, sunLight ? sunLight.transform.rotation : Quaternion.identity);
            sunYaw = sunLight ? sunLight.transform.eulerAngles.y : -40f;
            fogStart = RenderSettings.fogStartDistance;
            fogEnd = RenderSettings.fogEndDistance;
            current = Pick().Copy();
            target = Pick();
            Apply(current);
        }

        void OnDisable()
        {
            if (volume != null) Destroy(volume.gameObject);
            if (profile != null) Destroy(profile);
            // the scene's own light and haze back
            RenderSettings.ambientMode = original.mode;
            RenderSettings.ambientSkyColor = original.sky;
            RenderSettings.ambientEquatorColor = original.eq;
            RenderSettings.ambientGroundColor = original.ground;
            RenderSettings.fogColor = original.fog;
            RenderSettings.fog = original.fogOn;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            if (sunLight != null)
            {
                sunLight.color = original.sun;
                sunLight.intensity = original.intensity;
                sunLight.shadowStrength = original.strength;
                sunLight.transform.rotation = original.rot;
            }
        }

        void Update()
        {
            if (!moodsOn) { volume.weight = 0f; return; }
            volume.weight = 1f;
            target = Pick();   // the Inspector may have changed it (showOnly, a mood's values)
            current = Mood.Lerp(current, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 3f / blendSeconds));
            Apply(current);
        }

        void Apply(Mood m)
        {
            color.saturation.Override(m.saturation);
            color.contrast.Override(m.contrast);
            color.postExposure.Override(m.exposure);
            color.colorFilter.Override(m.filter);
            white.temperature.Override(m.temperature);
            split.shadows.Override(m.shadows);
            split.highlights.Override(m.highlights);
            vignetteFx.intensity.Override(m.vignette);
            vignetteFx.smoothness.Override(0.45f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = m.ambientSky;
            RenderSettings.ambientEquatorColor = m.ambientEquator;
            RenderSettings.ambientGroundColor = m.ambientGround;
            RenderSettings.fogColor = m.fog;
            RenderSettings.fogStartDistance = fogStart * m.fogDistance;
            RenderSettings.fogEndDistance = fogEnd * m.fogDistance;
            var cam = Camera.main;
            if (cam != null && cam.clearFlags == CameraClearFlags.SolidColor) cam.backgroundColor = m.fog;
            if (sunLight != null)
            {
                sunLight.color = m.sun;
                sunLight.intensity = m.sunIntensity;
                sunLight.shadowStrength = m.shadowStrength;
                sunLight.transform.rotation = Quaternion.Euler(m.sunHeight, sunYaw, 0f);
            }
        }
    }
}
