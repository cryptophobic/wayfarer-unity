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

    /// Builds the tile map as chunked meshes. The ground is a surface through heights at the tile
    /// corners (smooth slopes, flat-shaded); on top of it every tile can stand higher or lower by an
    /// offset (blockers as boxes, a sunk water bed), with side walls wherever a tile stands higher
    /// than its neighbour. Without corner heights the ground is flat at 0, as it was before relief.
    public static class TerrainMesher
    {
        /// Slopes lit smooth (the normal at each corner follows the land), not as flat facets.
        public static bool smoothSlopes = true;
        /// How smooth (0 facets .. 1 fully smooth) the gentle ground is lit; steep ground keeps
        /// some of its facets either way.
        public static float slopeSmoothing = 0.6f;
        /// The same for stony ground (a rocky mountainside): low keeps its facets.
        public static float rockSmoothing = 0.1f;
        /// Which tiles are stony (null: none).
        public static Func<int, int, bool> stony;

        public const float SideShade = 0.8f;
        const float EdgeBase = -1f;   // sides at the map border go down to here

        public static List<(Mesh mesh, RectInt rect)> Build(
            WorldData w, int chunkSize, Func<int, int, float> top, Func<int, int, Color32> color, ColorAtlas atlas) =>
            Build(w, chunkSize, null, top, color, atlas);

        /// corners: ground height per tile corner, (Width+1) x (Height+1), corner (cx, cy) being the
        /// top-left of tile (cx, cy) (see Relief.Corners); null = flat. offset: a tile's height above the ground.
        public static List<(Mesh mesh, RectInt rect)> Build(
            WorldData w, int chunkSize, float[] corners, Func<int, int, float> offset, Func<int, int, Color32> color, ColorAtlas atlas,
            Func<Vector3, Vector2> topUV = null, Func<int, int, bool> soft = null)
        {
            var result = new List<(Mesh, RectInt)>();
            for (int y0 = 0; y0 < w.Height; y0 += chunkSize)
            for (int x0 = 0; x0 < w.Width; x0 += chunkSize)
            {
                var rect = new RectInt(x0, y0, Mathf.Min(chunkSize, w.Width - x0), Mathf.Min(chunkSize, w.Height - y0));
                var mesh = BuildMesh(w, TilesOf(rect), corners, offset, color, atlas, topUV, soft);
                mesh.name = $"Terrain {x0},{y0}";
                result.Add((mesh, rect));
            }
            return result;
        }

        /// Only the given tiles (a region's, for the fog of war), same surface as Build.
        /// topUV: map the faces onto a painted ground texture by position (GroundPainter) instead
        /// of a flat colour per tile; the sides take the colour at their tile's middle.
        public static Mesh BuildTiles(WorldData w, IEnumerable<Vector2Int> tiles, float[] corners, Func<int, int, float> offset,
                                      Func<int, int, Color32> color, ColorAtlas atlas, Func<Vector3, Vector2> topUV = null,
                                      Func<int, int, bool> soft = null) =>
            BuildMesh(w, tiles, corners, offset, color, atlas, topUV, soft);

        static IEnumerable<Vector2Int> TilesOf(RectInt r)
        {
            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
                yield return new Vector2Int(x, y);
        }


        static Mesh BuildMesh(WorldData w, IEnumerable<Vector2Int> tiles, float[] corners, Func<int, int, float> offset,
                              Func<int, int, Color32> color, ColorAtlas atlas, Func<Vector3, Vector2> topUV = null,
                              Func<int, int, bool> soft = null)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            int cw = w.Width + 1;
            float tileSmoothing = slopeSmoothing;   // this tile's (stony ground keeps its facets)
            float G(int cx, int cy) => corners == null ? 0f : corners[cy * cw + cx];

            // a flat-shaded triangle facing `facing` (its winding is fixed to match)
            // the slope of the ground at a corner (from its neighbours' heights): lit smooth across faces
            Vector3 CornerNormal(int cx, int cy)
            {
                if (corners == null) return Vector3.up;
                int ch = w.Height + 1;
                float gx = G(Mathf.Min(cx + 1, cw - 1), cy) - G(Mathf.Max(cx - 1, 0), cy);
                float gy = G(cx, Mathf.Min(cy + 1, ch - 1)) - G(cx, Mathf.Max(cy - 1, 0));
                return new Vector3(-gx * 0.5f, 1f, gy * 0.5f).normalized;   // y runs south, z north
            }

            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 facing, Vector2 uv, bool mapped = false, bool smooth = false,
                     Vector3? na = null, Vector3? nb = null, Vector3? nc = null)
            {
                var n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f) return;
                if (Vector3.Dot(n, facing) < 0f) { (b, c) = (c, b); (nb, nc) = (nc, nb); n = -n; }
                n = smooth ? Vector3.up : n.normalized;   // smooth: lit as level ground, no facets
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                if (na.HasValue && smoothSlopes)
                {
                    float k = tileSmoothing;
                    normals.Add(Vector3.Slerp(n, na.Value, k)); normals.Add(Vector3.Slerp(n, nb.Value, k)); normals.Add(Vector3.Slerp(n, nc.Value, k));
                }
                else { normals.Add(n); normals.Add(n); normals.Add(n); }
                if (mapped) { uvs.Add(topUV(a)); uvs.Add(topUV(b)); uvs.Add(topUV(c)); }
                else { uvs.Add(uv); uvs.Add(uv); uvs.Add(uv); }
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            float H = w.Height;
            foreach (var tile in tiles)
            {
                int x = tile.x, y = tile.y;
                tileSmoothing = stony != null && stony(x, y) ? rockSmoothing : slopeSmoothing;
                float o = offset(x, y);
                Color32 c = color(x, y);
                bool mapped = topUV != null;
                var uv = mapped ? topUV(new Vector3(x + 0.5f, 0f, H - y - 0.5f)) : atlas.UV(c);
                float x0 = x, x1 = x + 1, zS = H - y - 1, zN = H - y;
                // corners: NW (x, y), NE (x+1, y), SW (x, y+1), SE (x+1, y+1)
                float gNW = G(x, y), gNE = G(x + 1, y), gSW = G(x, y + 1), gSE = G(x + 1, y + 1);
                var sw = new Vector3(x0, gSW + o, zS);
                var nw = new Vector3(x0, gNW + o, zN);
                var ne = new Vector3(x1, gNE + o, zN);
                var se = new Vector3(x1, gSE + o, zS);
                if (soft != null && soft(x, y))
                {
                    // four triangles round the middle (no diagonal to favour), lit smooth: a shore
                    var mid = (sw + nw + ne + se) * 0.25f;
                    Tri(sw, nw, mid, Vector3.up, uv, mapped, true);
                    Tri(nw, ne, mid, Vector3.up, uv, mapped, true);
                    Tri(ne, se, mid, Vector3.up, uv, mapped, true);
                    Tri(se, sw, mid, Vector3.up, uv, mapped, true);
                }
                else
                {
                    Vector3 nSW = CornerNormal(x, y + 1), nNW = CornerNormal(x, y), nNE = CornerNormal(x + 1, y), nSE = CornerNormal(x + 1, y + 1);
                    Tri(sw, nw, ne, Vector3.up, uv, mapped, false, nSW, nNW, nNE);
                    Tri(sw, ne, se, Vector3.up, uv, mapped, false, nSW, nNE, nSE);
                }

                Vector2 suv = mapped ? uv : atlas.UV(Shade(c, SideShade));
                // a wall down to the neighbour where it stands lower; p/q are the shared corners
                void Side(int nx, int ny, float px, float pz, float gp, float qx, float qz, float gq, Vector3 n)
                {
                    bool inside = w.InBounds(nx, ny);
                    float on = inside ? offset(nx, ny) : 0f;
                    if (inside && on >= o) return;
                    float bp = inside ? gp + on : Mathf.Min(EdgeBase, gp + o - 1f);
                    float bq = inside ? gq + on : Mathf.Min(EdgeBase, gq + o - 1f);
                    var p0 = new Vector3(px, bp, pz); var p1 = new Vector3(px, gp + o, pz);
                    var q0 = new Vector3(qx, bq, qz); var q1 = new Vector3(qx, gq + o, qz);
                    Tri(p0, p1, q1, n, suv);
                    Tri(p0, q1, q0, n, suv);
                }
                Side(x, y - 1, x0, zN, gNW, x1, zN, gNE, Vector3.forward); // north
                Side(x, y + 1, x0, zS, gSW, x1, zS, gSE, Vector3.back);    // south
                Side(x - 1, y, x0, zS, gSW, x0, zN, gNW, Vector3.left);    // west
                Side(x + 1, y, x1, zS, gSE, x1, zN, gNE, Vector3.right);   // east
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
