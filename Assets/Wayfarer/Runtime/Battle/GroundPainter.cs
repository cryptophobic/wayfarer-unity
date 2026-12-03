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
            // the broad patches at a quarter of the size, then smoothly enlarged
            int lo = res / 4;
            var bright = new float[lo * lo];
            var dry = new float[lo * lo];
            var earth = new float[lo * lo];
            var moss = new float[lo * lo];
            float ox = (seed % 997) * 1.37f, oz = (seed % 613) * 2.11f;
            float px = area.width / lo, pz = area.height / lo;   // world units per low pixel
            for (int j = 0; j < lo; j++)
            for (int i = 0; i < lo; i++)
            {
                float x = area.xMin + (i + 0.5f) * px, z = area.yMin + (j + 0.5f) * pz;
                int n = j * lo + i;
                bright[n] = Fbm(x * 0.09f + ox, z * 0.09f + oz) * 2f - 1f;
                dry[n] = Smooth(0.58f, 0.74f, Fbm(x * 0.13f + 31f + ox, z * 0.13f - 17f + oz)) * k.Dry;
                earth[n] = Smooth(0.66f, 0.76f, Fbm(x * 0.21f - 53f + ox, z * 0.21f + 29f + oz)) * k.Earth;
            }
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
            for (int j = 0; j < res; j++)
            {
                float z = area.yMin + (j + 0.5f) * fz;
                float lj = Mathf.Clamp((j + 0.5f) / 4f - 0.5f, 0f, lo - 1.001f);
                int j0 = (int)lj; float tj = lj - j0;
                for (int i = 0; i < res; i++)
                {
                    float x = area.xMin + (i + 0.5f) * fx;
                    float li = Mathf.Clamp((i + 0.5f) / 4f - 0.5f, 0f, lo - 1.001f);
                    int i0 = (int)li; float ti = li - i0;
                    float B(float[] a) => Mathf.Lerp(Mathf.Lerp(a[j0 * lo + i0], a[j0 * lo + i0 + 1], ti),
                                                     Mathf.Lerp(a[(j0 + 1) * lo + i0], a[(j0 + 1) * lo + i0 + 1], ti), tj);

                    // inside the board: its own colour, fading out over a cell and a half
                    float outX = Mathf.Max(board.xMin - x, x - board.xMax, 0f), outZ = Mathf.Max(board.yMin - z, z - board.yMax, 0f);
                    float inside = 1f - Smooth(0f, 1.5f, Mathf.Sqrt(outX * outX + outZ * outZ));
                    var c = Color.Lerp(k.Grass, k.Clearing, inside);
                    float calm = 1f - inside * 0.6f;   // the clearing is calmer: its cells must read

                    float detail = k.Detail;
                    c *= 1f + B(bright) * 0.12f * detail;
                    c = Color.Lerp(c, k.DryColor, B(dry) * 0.55f * detail * calm);
                    c = Color.Lerp(c, k.EarthColor, B(earth) * 0.8f * detail * calm);
                    c = Color.Lerp(c, shadeColor, B(moss) * 0.6f * detail);
                    // clumps of grass and a fine grain, as brush strokes would leave
                    float clump = Mathf.PerlinNoise(x * 1.7f + ox, z * 2.3f + oz) * 2f - 1f;
                    float grain = Hash(i, j, seed) * 2f - 1f;
                    c *= 1f + (clump * 0.07f + grain * 0.035f) * detail;
                    pixels[j * res + i] = new Color(c.r, c.g, c.b, 1f);
                }
            }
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
