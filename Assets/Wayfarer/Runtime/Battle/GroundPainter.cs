using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.Battle
{
    /// Paints the ground of a battle as one big picture: grass that is lighter and darker in
    /// patches, sun-dried spots, bald earth, dark moss in the shade of trees, and a fine grain, so
    /// the ground is no flat cloth. The board itself is a clearing of its own colour that fades
    /// into the grass around it.
    public static class GroundPainter
    {
        public struct Recipe
        {
            public Color Grass, Clearing;          // around the board; on the board
            public float Dry, Earth, Moss;         // how much of each (0..1)
            public Color DryColor, EarthColor;
            public float Detail;                   // 0: flat colour, 1: as painted
        }

        public static Recipe For(string biome, Color grass, Color clearing, float detail)
        {
            var r = new Recipe
            {
                Grass = grass, Clearing = clearing, Detail = detail,
                DryColor = new Color(0.47f, 0.45f, 0.28f), EarthColor = new Color(0.33f, 0.28f, 0.21f),
            };
            (r.Dry, r.Earth, r.Moss) = biome switch
            {
                "meadow" or "village" => (0.5f, 0.25f, 0.4f),
                "lake" => (0.3f, 0.2f, 0.5f),
                "forest" => (0.12f, 0.4f, 0.8f),
                "swamp" => (0.05f, 0.3f, 0.9f),
                "hills" => (0.6f, 0.45f, 0.3f),
                _ => (0.45f, 0.6f, 0.3f),   // ruins, the tower
            };
            if (biome == "swamp") r.EarthColor = new Color(0.22f, 0.21f, 0.15f);   // mud
            if (biome is "ruins" or "tower" or "hills") r.EarthColor = new Color(0.38f, 0.36f, 0.32f);   // stony
            return r;
        }

        /// A picture of `area` (world x, z) at `res` pixels a side. `board` is the clearing;
        /// `shade` are trees whose shadow leaves moss under them.
        public static Texture2D Paint(Recipe k, Rect area, Rect board, IReadOnlyList<Vector3> shade, int seed, int res = 2048)
        {
            // the broad patches at an eighth of the size, then smoothly enlarged
            int lo = res / 8;
            var bright = new float[lo * lo];
            var dry = new float[lo * lo];
            var earth = new float[lo * lo];
            var moss = new float[lo * lo];
            float ox = (seed % 997) * 1.37f, oz = (seed % 613) * 2.11f;
            float px = area.width / lo, pz = area.height / lo;   // world units per low pixel
            System.Threading.Tasks.Parallel.For(0, lo, j =>   // rows on all the processor's cores
            {
            for (int i = 0; i < lo; i++)
            {
                float x = area.xMin + (i + 0.5f) * px, z = area.yMin + (j + 0.5f) * pz;
                int n = j * lo + i;
                bright[n] = Fbm(x * 0.09f + ox, z * 0.09f + oz) * 2f - 1f;
                dry[n] = Smooth(0.58f, 0.74f, Fbm(x * 0.13f + 31f + ox, z * 0.13f - 17f + oz)) * k.Dry;
                earth[n] = Smooth(0.66f, 0.76f, Fbm(x * 0.21f - 53f + ox, z * 0.21f + 29f + oz)) * k.Earth;
            }
            });
            // moss under the trees: soft dark blobs
            foreach (var t in shade)
            {
                float radius = 1.8f;
                int ci = Mathf.FloorToInt((t.x - area.xMin) / px), cj = Mathf.FloorToInt((t.z - area.yMin) / pz);
                int ri = Mathf.CeilToInt(radius / px) + 1;
                for (int j = cj - ri; j <= cj + ri; j++)
                for (int i = ci - ri; i <= ci + ri; i++)
                {
                    if (i < 0 || j < 0 || i >= lo || j >= lo) continue;
                    float x = area.xMin + (i + 0.5f) * px, z = area.yMin + (j + 0.5f) * pz;
                    float d = Mathf.Sqrt((x - t.x) * (x - t.x) + (z - t.z) * (z - t.z)) / radius;
                    if (d < 1f) moss[j * lo + i] = Mathf.Max(moss[j * lo + i], (1f - d * d) * k.Moss);
                }
            }

            var shadeColor = new Color(k.Grass.r * 0.62f, k.Grass.g * 0.72f, k.Grass.b * 0.66f);
            var pixels = new Color32[res * res];
            float fx = area.width / res, fz = area.height / res;
            // where each column and row of the picture falls in the coarse grid (the same for all rows)
            int step = res / lo;
            var at0 = new int[res];
            var frac = new float[res];
            for (int i = 0; i < res; i++)
            {
                float l = Mathf.Clamp((i + 0.5f) / step - 0.5f, 0f, lo - 1.001f);
                at0[i] = (int)l;
                frac[i] = l - (int)l;
            }
            float detail = k.Detail;
            System.Threading.Tasks.Parallel.For(0, res, j =>   // rows on all the processor's cores
            {
                float z = area.yMin + (j + 0.5f) * fz;
                int r0 = at0[j] * lo, r1 = r0 + lo;
                float tj = frac[j];
                float outZ = Mathf.Max(board.yMin - z, z - board.yMax, 0f);
                for (int i = 0; i < res; i++)
                {
                    float x = area.xMin + (i + 0.5f) * fx;
                    int c0 = at0[i];
                    float ti = frac[i];
                    int a00 = r0 + c0, a01 = a00 + 1, a10 = r1 + c0, a11 = a10 + 1;
                    float w00 = (1f - ti) * (1f - tj), w01 = ti * (1f - tj), w10 = (1f - ti) * tj, w11 = ti * tj;
                    float vb = bright[a00] * w00 + bright[a01] * w01 + bright[a10] * w10 + bright[a11] * w11;
                    float vd = dry[a00] * w00 + dry[a01] * w01 + dry[a10] * w10 + dry[a11] * w11;
                    float ve = earth[a00] * w00 + earth[a01] * w01 + earth[a10] * w10 + earth[a11] * w11;
                    float vm = moss[a00] * w00 + moss[a01] * w01 + moss[a10] * w10 + moss[a11] * w11;

                    // inside the board: its own colour, fading out over a cell and a half
                    float outX = Mathf.Max(board.xMin - x, x - board.xMax, 0f);
                    float o = Mathf.Sqrt(outX * outX + outZ * outZ) / 1.5f;
                    float inside = o >= 1f ? 0f : 1f - o * o * (3f - 2f * o);
                    float calm = 1f - inside * 0.6f;   // the clearing is calmer: its cells must read
                    float cr = k.Grass.r + (k.Clearing.r - k.Grass.r) * inside;
                    float cg = k.Grass.g + (k.Clearing.g - k.Grass.g) * inside;
                    float cb = k.Grass.b + (k.Clearing.b - k.Grass.b) * inside;

                    float m = 1f + vb * 0.12f * detail;
                    cr *= m; cg *= m; cb *= m;
                    float t = vd * 0.55f * detail * calm;
                    cr += (k.DryColor.r - cr) * t; cg += (k.DryColor.g - cg) * t; cb += (k.DryColor.b - cb) * t;
                    t = ve * 0.8f * detail * calm;
                    cr += (k.EarthColor.r - cr) * t; cg += (k.EarthColor.g - cg) * t; cb += (k.EarthColor.b - cb) * t;
                    t = vm * 0.6f * detail;
                    cr += (shadeColor.r - cr) * t; cg += (shadeColor.g - cg) * t; cb += (shadeColor.b - cb) * t;
                    // clumps of grass and a fine grain, as brush strokes would leave
                    float clump = Mathf.PerlinNoise(x * 1.7f + ox, z * 2.3f + oz) * 2f - 1f;
                    float grain = Hash(i, j, seed) * 2f - 1f;
                    m = 1f + (clump * 0.07f + grain * 0.035f) * detail;
                    cr *= m; cg *= m; cb *= m;
                    // towards the picture's edge, plain grass (the unpainted ground beyond it)
                    float edge = Mathf.Min(Mathf.Min(x - area.xMin, area.xMax - x), Mathf.Min(z - area.yMin, area.yMax - z));
                    float keep = Mathf.Clamp01(edge / 4f);
                    cr = k.Grass.r + (cr - k.Grass.r) * keep;
                    cg = k.Grass.g + (cg - k.Grass.g) * keep;
                    cb = k.Grass.b + (cb - k.Grass.b) * keep;
                    pixels[j * res + i] = new Color32(Byte(cr), Byte(cg), Byte(cb), 255);
                }
            });
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, true)
            {
                name = "Battle ground", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4,
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        /// A flat rectangle over `area` (world x, z) whose picture lies on it the right way round.
        public static Mesh Quad(Rect area, float y)
        {
            var m = new Mesh { name = "Ground" };
            m.vertices = new[]
            {
                new Vector3(area.xMin, y, area.yMin), new Vector3(area.xMax, y, area.yMin),
                new Vector3(area.xMin, y, area.yMax), new Vector3(area.xMax, y, area.yMax),
            };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.RecalculateBounds();
            return m;
        }

        static byte Byte(float v) => (byte)(v <= 0f ? 0 : v >= 1f ? 255 : (int)(v * 255f + 0.5f));

        static float Fbm(float x, float z) =>
            (Mathf.PerlinNoise(x, z) * 0.55f + Mathf.PerlinNoise(x * 2.03f + 7.1f, z * 2.03f - 3.3f) * 0.3f
             + Mathf.PerlinNoise(x * 4.1f - 11.7f, z * 4.1f + 5.9f) * 0.15f);

        static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }
    }
}
