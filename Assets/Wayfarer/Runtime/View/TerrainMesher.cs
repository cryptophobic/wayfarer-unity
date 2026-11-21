using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// Unique colours packed into a small point-filtered texture; vertices pick a colour by UV.
    /// This lets the stock URP Lit shader (lighting, shadows) draw per-tile colours.
    public sealed class ColorAtlas
    {
        public const int Size = 64;
        readonly Dictionary<uint, int> index = new();
        readonly List<Color32> colors = new();

        public Vector2 UV(Color32 c)
        {
            uint key = (uint)(c.r << 24 | c.g << 16 | c.b << 8 | c.a);
            if (!index.TryGetValue(key, out int i))
            {
                i = colors.Count;
                if (i >= Size * Size) i = Size * Size - 1; // overflow: reuse the last slot
                else { colors.Add(c); index[key] = i; }
            }
            return new Vector2((i % Size + 0.5f) / Size, (i / Size + 0.5f) / Size);
        }

        public Texture2D ToTexture()
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "WorldColorAtlas",
            };
            var px = new Color32[Size * Size];
            colors.CopyTo(px);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }

    /// Builds the tile map as chunked meshes: one top quad per tile, plus side walls wherever a
    /// tile stands higher than its neighbour. Heights come from a callback, so the same code
    /// draws flat ground, blockers as boxes, and (later) real terrain elevation.
    public static class TerrainMesher
    {
        public const float SideShade = 0.8f;
        const float EdgeBase = -1f;   // sides at the map border go down to here

        public static List<(Mesh mesh, RectInt rect)> Build(
            WorldData w, int chunkSize, Func<int, int, float> top, Func<int, int, Color32> color, ColorAtlas atlas)
        {
            var result = new List<(Mesh, RectInt)>();
            for (int y0 = 0; y0 < w.Height; y0 += chunkSize)
            for (int x0 = 0; x0 < w.Width; x0 += chunkSize)
            {
                var rect = new RectInt(x0, y0, Mathf.Min(chunkSize, w.Width - x0), Mathf.Min(chunkSize, w.Height - y0));
                var mesh = BuildChunk(w, rect, top, color, atlas);
                mesh.name = $"Terrain {x0},{y0}";
                result.Add((mesh, rect));
            }
            return result;
        }

        static Mesh BuildChunk(WorldData w, RectInt r, Func<int, int, float> top, Func<int, int, Color32> color, ColorAtlas atlas)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 uv)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                for (int k = 0; k < 4; k++) { normals.Add(n); uvs.Add(uv); }
                // Unity front faces are clockwise; fix the order instead of trusting the caller.
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) >= 0)
                {
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
                }
                else
                {
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                    tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
                }
            }

            float H = w.Height;
            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
            {
                float h = top(x, y);
                Color32 c = color(x, y);
                float x0 = x, x1 = x + 1, zS = H - y - 1, zN = H - y;
                Quad(new(x0, h, zS), new(x0, h, zN), new(x1, h, zN), new(x1, h, zS), Vector3.up, atlas.UV(c));

                Color32 sc = Shade(c, SideShade);
                Vector2 suv = atlas.UV(sc);
                void Side(int nx, int ny, Vector3 p, Vector3 q, Vector3 n)
                {
                    float hn = w.InBounds(nx, ny) ? top(nx, ny) : EdgeBase;
                    if (hn >= h) return;
                    Quad(new(p.x, hn, p.z), new(p.x, h, p.z), new(q.x, h, q.z), new(q.x, hn, q.z), n, suv);
                }
                Side(x, y - 1, new(x0, 0, zN), new(x1, 0, zN), Vector3.forward); // north
                Side(x, y + 1, new(x0, 0, zS), new(x1, 0, zS), Vector3.back);    // south
                Side(x - 1, y, new(x0, 0, zS), new(x0, 0, zN), Vector3.left);    // west
                Side(x + 1, y, new(x1, 0, zS), new(x1, 0, zN), Vector3.right);   // east
            }

            var mesh = new Mesh { indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Color32 Shade(Color32 c, float k) =>
            new((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), c.a);
    }
}
