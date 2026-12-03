using System;
using System.Collections.Generic;
using UnityEngine;
using Wayfarer.View;

namespace Wayfarer.Battle
{
    /// The lie of the land round a battle: the board and a margin round it stay flat (the fight is
    /// on level ground), past it the land rises into gentle hills, the more so in hill country.
    /// The side toward the camera stays low (it must not hide the board); a pond and the houses
    /// of a village sit on the flat.
    public sealed class BattleRelief
    {
        public static readonly BattleRelief Flat = new(0f, 0, 0, 0, null, null);

        readonly float amp;
        readonly int width, height;
        readonly float ox, oz;
        readonly Vector3? pond;
        readonly List<PropMesher.Building> houses;

        BattleRelief(float amp, int width, int height, int seed, Vector3? pond, List<PropMesher.Building> houses)
        {
            this.amp = amp; this.width = width; this.height = height; this.pond = pond; this.houses = houses;
            ox = (seed % 911) * 0.73f; oz = (seed % 577) * 1.19f;
        }

        /// How high the hills of a biome rise (cells), times `scale` (the Inspector's).
        public static BattleRelief For(string biome, float scale, int width, int height, int seed,
                                       Vector3? pond, List<PropMesher.Building> houses)
        {
            float amp = biome switch
            {
                "hills" => 5f,
                "ruins" or "tower" => 3.5f,
                "forest" => 3.2f,
                "meadow" or "village" => 2.6f,
                "lake" => 1.8f,
                "swamp" => 0.6f,
                _ => 2.4f,
            } * scale;
            return amp <= 0f ? Flat : new BattleRelief(amp, width, height, seed, pond, houses);
        }

        public float At(float x, float z)
        {
            if (amp <= 0f) return 0f;
            float dx = Mathf.Max(-x, x - width, 0f), dz = Mathf.Max(-z, z - height, 0f);
            float d = Mathf.Sqrt(dx * dx + dz * dz) - 1.5f;   // a level margin round the board
            if (d <= 0f) return 0f;
            float rise = Smooth(d / 7f);
            float n = Mathf.PerlinNoise(x * 0.07f + ox, z * 0.07f + oz) * 0.7f + Mathf.PerlinNoise(x * 0.19f - oz, z * 0.19f + ox) * 0.3f;
            float h = amp * rise * (0.45f + 1.1f * n);
            if (z < 0f) h *= Mathf.Lerp(1f, 0.25f, Smooth(-z / 5f));   // the camera's side
            if (pond.HasValue)
            {
                float p = Vector2.Distance(new Vector2(x, z), new Vector2(pond.Value.x, pond.Value.z));
                h *= Smooth((p - 6.5f) / 4f);
            }
            if (houses != null)
                foreach (var b in houses)
                {
                    float hx = Mathf.Max(b.Min.x - x, x - b.Max.x, 0f), hz = Mathf.Max(b.Min.y - z, z - b.Max.y, 0f);
                    h *= Smooth((Mathf.Sqrt(hx * hx + hz * hz) - 1f) / 3f);
                }
            return h;
        }

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// The ground as a mesh over `area` (world x, z), a vertex every `step`; its picture covers
        /// `painted` (beyond it the picture's edge, plain grass, stretches on).
        public Mesh Mesh(Rect area, Rect painted, float step, float y)
        {
            int nx = Mathf.CeilToInt(area.width / step) + 1, nz = Mathf.CeilToInt(area.height / step) + 1;
            var verts = new Vector3[nx * nz];
            var uv = new Vector2[nx * nz];
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                float x = Mathf.Min(area.xMin + i * step, area.xMax), z = Mathf.Min(area.yMin + j * step, area.yMax);
                verts[j * nx + i] = new Vector3(x, y + At(x, z), z);
                uv[j * nx + i] = new Vector2((x - painted.xMin) / painted.width, (z - painted.yMin) / painted.height);
            }
            var tris = new int[(nx - 1) * (nz - 1) * 6];
            int t = 0;
            for (int j = 0; j < nz - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
            var m = new Mesh { name = "Ground", indexFormat = verts.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.vertices = verts;
            m.uv = uv;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
