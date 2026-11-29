using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// Settings of the land around the map (WorldView fills them from its Inspector fields).
    public struct OutskirtsSettings
    {
        public int Width;           // tiles of land on every side of the map
        public float HillHeight;    // how high the hills toward the horizon rise
        public float Forest;        // 0..1: how much of the land is forest
        public Color Grass, ForestFloor, Rock;
    }

    /// The land around the map, so the world does not end at a cliff over the void: a coarse,
    /// flat-shaded heightfield that starts at the map's own edge heights and rolls into hills toward
    /// the horizon, with forests (tree and pine placements for PropMesher) near the map. Nothing out
    /// here is part of the game; it is scenery.
    public static class Outskirts
    {
        const int Step = 3;   // tiles per quad; the map's size is a multiple of it (180 x 132)

        /// edge(tx, ty): the map's ground height at a point on (or clamped to) the map.
        public static Mesh Build(WorldData w, Func<float, float, float> edge, OutskirtsSettings s, ColorAtlas atlas,
                                 List<PropMesher.Placement> trees)
        {
            int margin = s.Width / Step * Step;
            float ox = w.Seed * 0.513f % 50f, oy = w.Seed * 0.271f % 50f;

            float Outside(float tx, float ty)   // tiles from the map's rectangle
            {
                float dx = Mathf.Max(0f, Mathf.Max(-tx, tx - w.Width));
                float dy = Mathf.Max(0f, Mathf.Max(-ty, ty - w.Height));
                return Mathf.Sqrt(dx * dx + dy * dy);
            }

            float Height(float tx, float ty)
            {
                // just below the map's rim, so the map's own edge walls cover any seam
                float rim = edge(Mathf.Clamp(tx, 0f, w.Width), Mathf.Clamp(ty, 0f, w.Height)) - 0.06f;
                float d = Outside(tx, ty);
                if (d <= 0f) return rim;
                float n = Mathf.PerlinNoise(ox + tx * 0.025f, oy + ty * 0.025f);
                float hills = s.HillHeight * 1.5f * n * n + d * 0.03f + 0.4f * Mathf.PerlinNoise(ox + 7f + tx * 0.1f, oy + 3f + ty * 0.1f);
                return Mathf.Lerp(rim, hills, Mathf.SmoothStep(0f, 1f, d / 25f));
            }

            bool IsForest(float tx, float ty) => Mathf.PerlinNoise(ox + 31f + tx * 0.05f, oy + 17f + ty * 0.05f) > 1f - s.Forest;

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 uv)
            {
                var n = Vector3.Cross(b - a, c - a);
                if (n.y < 0f) { (b, c) = (c, b); n = -n; }   // facing up
                n.Normalize();
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                normals.Add(n); normals.Add(n); normals.Add(n);
                uvs.Add(uv); uvs.Add(uv); uvs.Add(uv);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            var rng = new System.Random(w.Seed * 92821 + 7);
            for (int y = -margin; y < w.Height + margin; y += Step)
            for (int x = -margin; x < w.Width + margin; x += Step)
            {
                if (x >= 0 && y >= 0 && x + Step <= w.Width && y + Step <= w.Height) continue;   // the map itself

                float hNW = Height(x, y), hNE = Height(x + Step, y), hSW = Height(x, y + Step), hSE = Height(x + Step, y + Step);
                float cx = x + Step / 2f, cy = y + Step / 2f;
                float d = Outside(cx, cy);
                float drop = Mathf.Max(Mathf.Max(hNW, hNE), Mathf.Max(hSW, hSE)) - Mathf.Min(Mathf.Min(hNW, hNE), Mathf.Min(hSW, hSE));
                bool forest = IsForest(cx, cy) && d > 1.5f;

                Color c;
                if (drop > Step * 0.9f) c = s.Rock;
                else if (forest) c = s.ForestFloor;
                else c = s.Grass;
                float shade = Mathf.Floor(Mathf.PerlinNoise(ox + 50f + cx * 0.2f, oy + 50f + cy * 0.2f) * 4f) / 3f;   // 4 shades
                c *= 0.92f + 0.12f * shade;
                c.a = 1f;
                var uv = atlas.UV(c);

                var nw = w.ToWorld(x, y, hNW);
                var ne = w.ToWorld(x + Step, y, hNE);
                var sw = w.ToWorld(x, y + Step, hSW);
                var se = w.ToWorld(x + Step, y + Step, hSE);
                Tri(sw, nw, ne, uv);
                Tri(sw, ne, se, uv);

                // trees: thick near the map, thinner further out, none at the horizon (the haze is there)
                if (!forest || drop > Step * 0.9f || d > 90f) continue;
                int count = d < 40f ? 3 : 1;
                for (int i = 0; i < count; i++)
                {
                    float tx = x + (float)rng.NextDouble() * Step, ty = y + (float)rng.NextDouble() * Step;
                    // the ground under the tree, from the quad's own plane (bilinear is close enough)
                    float fx = (tx - x) / Step, fy = (ty - y) / Step;
                    float h = Mathf.Lerp(Mathf.Lerp(hNW, hNE, fx), Mathf.Lerp(hSW, hSE, fx), fy) - 0.1f;
                    bool pine = Mathf.PerlinNoise(ox + 90f + tx * 0.08f, oy + 90f + ty * 0.08f) > 0.55f || h > s.HillHeight * 0.6f;
                    trees.Add(new(pine ? PropKind.Pine : PropKind.Tree, w.ToWorld(tx, ty, h), rng.Next()));
                }
            }

            var mesh = new Mesh { name = "Outskirts", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
