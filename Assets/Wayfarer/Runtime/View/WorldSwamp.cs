using System.Collections.Generic;
using UnityEngine;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// The swamp's look and the water's round edge: only for the eye (the tiles and the rules stay
    /// as the world file says). The water is one surface over the water tiles and the shore; a
    /// painted mask gives it its colour per place (a clear lake, a murky bog with duckweed) and
    /// fades it out along a rounded line instead of the tiles' steps.
    public sealed partial class WorldView
    {
        bool[] swampTiles;   // by tile index: in a swamp region

        bool Swampy(int x, int y)
        {
            var w = World;
            if (swampTiles == null || swampTiles.Length != w.Width * w.Height)
            {
                swampTiles = new bool[w.Width * w.Height];
                var swamp = new HashSet<int>();
                foreach (var r in w.Regions) if (r.Biome == "swamp") swamp.Add(r.Id);
                for (int ty = 0; ty < w.Height; ty++)
                for (int tx = 0; tx < w.Width; tx++)
                    swampTiles[w.Index(tx, ty)] = swamp.Contains(w.RegionAt(tx, ty));
            }
            return w.InBounds(x, y) && swampTiles[w.Index(x, y)];
        }

        [Header("Болото: земля")]
        [Tooltip("Мох пятнами на болотной грязи: 0 — голая грязь, 1 — почти вся во мху.")]
        [Range(0f, 1f)] [SerializeField] float bogMossAmount = 0.5f;
        [Tooltip("Цвет мха на земле.")]
        [SerializeField] Color bogMossColor = new(0.29f, 0.33f, 0.17f);
        [Tooltip("Мокрая тёмная грязь (лужицы) пятнами.")]
        [SerializeField] Color bogWetMud = new(0.22f, 0.19f, 0.13f);
        [Tooltip("Осока и трава на болотной грязи (густота).")]
        [Range(0f, 1.5f)] [SerializeField] float bogSedge = 0.9f;

        /// How mossy a bog tile is, 0..1 (slow noise: patches several tiles across).
        float BogMoss(int x, int y)
        {
            float n = Mathf.PerlinNoise(x * 0.12f + 71.3f, y * 0.12f + 19.7f) * 0.75f + Mathf.PerlinNoise(x * 0.4f + 3f, y * 0.4f + 8f) * 0.25f;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - bogMossAmount - 0.15f, 1f - bogMossAmount + 0.15f, n));
        }

        /// The bog's mud painted: moss in soft patches, darker wet mud in others.
        Color BogGround(Color mud, int x, int y)
        {
            float wet = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 0.75f, Mathf.PerlinNoise(x * 0.17f + 7.1f, y * 0.17f + 41.3f)));
            var c = Color.Lerp(mud, bogWetMud, wet * 0.8f);
            return Color.Lerp(c, bogMossColor, BogMoss(x, y) * 0.85f);
        }

        /// In the bog or within two tiles of it (the walls round it): its banks are mud, not sand.
        bool NearBog(int x, int y)
        {
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                if (Swampy(x + dx, y + dy)) return true;
            return false;
        }

        /// A tile's own height above the ground, but in the bog reeds stand level with the mud: no
        /// raised green slab, the reed-mace grows on it instead (BuildBogWater).
        float BogLevel(int m, int x, int y, float h)
        {
            var w = World;
            string name = w.Materials[m].Name;
            // in the bog the mud and the reeds lie level with the grass: no straight little step
            // along every border of the tiles
            return (name == "reeds" || name == "mud") && Swampy(x, y) ? 0f : h;
        }

        /// Under a tree or a rock at the bog's edge: the ground of a walkable bog tile next to it, so
        /// no square of another colour shows round the model. -1: none near.
        int BogGroundNear(int x, int y, PropKind[] model)
        {
            var w = World;
            for (int r = 1; r <= 2; r++)
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if (!w.InBounds(nx, ny) || !Swampy(nx, ny)) continue;
                int n = w.Tiles[w.Index(nx, ny)];
                if (model[n] == PropKind.None && w.Materials[n].Walkable) return n;
            }
            return -1;
        }

        const int MaskPerTile = 4;   // the mask's pixels along a tile

        /// The water surface's colour and see-through, a few pixels a tile, sampled smooth: the water
        /// tiles blurred into round shapes (alpha), the lake's colour or the swamp's (blended across
        /// a border), duckweed in blotches on the swamp's water.
        Texture2D WaterMask(int water)
        {
            var w = World;
            int W = w.Width, H = w.Height;
            // per tile: water or not, swamp or not; then blurred
            var wet = new float[W * H];
            var bog = new float[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int t = w.Index(x, y);
                wet[t] = w.Tiles[t] == water ? 1f : 0f;
                bog[t] = Swampy(x, y) ? 1f : 0f;
            }
            // the swamp blends over a couple of tiles; the water's edge: the tiles read between their
            // centres (a line through the tiles' edges, corners cut), then blurred a little in pixels
            // to round it, and faded out on the water's side of that line: where the bed is still under
            // the surface, so the edge one sees is this line, not where the bank's slope meets the water
            bog = Blur(Blur(bog, W, H), W, H);
            int tw = W * MaskPerTile, th = H * MaskPerTile;
            var field = new float[tw * th];
            for (int j = 0; j < th; j++)
            for (int i = 0; i < tw; i++)
                field[j * tw + i] = Sample(wet, W, H, (i + 0.5f) / MaskPerTile, H - (j + 0.5f) / MaskPerTile);
            int radius = Mathf.RoundToInt(waterRounding * MaskPerTile);
            if (radius > 0) field = BoxBlur(BoxBlur(field, tw, th, radius), tw, th, radius);
            var px = new Color32[tw * th];
            for (int j = 0; j < th; j++)
            for (int i = 0; i < tw; i++)
            {
                float fx = (i + 0.5f) / MaskPerTile, fy = H - (j + 0.5f) / MaskPerTile;
                // a slow wobble of the line: no long straight shore, no clean corner
                float wobble = (Mathf.PerlinNoise(fx * 0.3f + 53.1f, fy * 0.3f + 11.9f) - 0.5f) * 0.22f * waterRounding;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.72f, field[j * tw + i] + wobble));
                float s = Sample(bog, W, H, fx, fy);
                var c = Color.Lerp(waterColor, swampWater, s);
                if (s > 0.01f && duckweedCover > 0f)
                {
                    // blotches: two scales of noise
                    float n = Mathf.PerlinNoise(fx * 0.23f + w.Seed * 0.37f, fy * 0.23f) * 0.7f
                            + Mathf.PerlinNoise(fx * 0.9f + 17.3f, fy * 0.9f + w.Seed * 0.11f) * 0.3f;
                    float cover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - duckweedCover - 0.06f, 1f - duckweedCover + 0.06f, n)) * s;
                    c = Color.Lerp(c, duckweedColor, cover);
                }
                c.a *= a;
                px[j * tw + i] = c;
            }
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false)
            {
                name = "Water mask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// A box blur of `r` pixels, along rows then columns (running sums).
        static float[] BoxBlur(float[] g, int W, int H, int r)
        {
            var tmp = new float[g.Length];
            var o = new float[g.Length];
            for (int y = 0; y < H; y++)
            {
                float sum = 0f;
                for (int x = -r; x <= r; x++) sum += g[y * W + Mathf.Clamp(x, 0, W - 1)];
                for (int x = 0; x < W; x++)
                {
                    tmp[y * W + x] = sum / (2 * r + 1);
                    sum += g[y * W + Mathf.Min(x + r + 1, W - 1)] - g[y * W + Mathf.Max(x - r, 0)];
                }
            }
            for (int x = 0; x < W; x++)
            {
                float sum = 0f;
                for (int y = -r; y <= r; y++) sum += tmp[Mathf.Clamp(y, 0, H - 1) * W + x];
                for (int y = 0; y < H; y++)
                {
                    o[y * W + x] = sum / (2 * r + 1);
                    sum += tmp[Mathf.Min(y + r + 1, H - 1) * W + x] - tmp[Mathf.Max(y - r, 0) * W + x];
                }
            }
            return o;
        }

        /// A 3×3 tent blur over a grid of tiles.
        static float[] Blur(float[] g, int W, int H)
        {
            var o = new float[g.Length];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float sum = 0f, wsum = 0f;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = Mathf.Clamp(x + dx, 0, W - 1), ny = Mathf.Clamp(y + dy, 0, H - 1);
                    float k = (dx == 0 ? 2f : 1f) * (dy == 0 ? 2f : 1f);
                    sum += g[ny * W + nx] * k;
                    wsum += k;
                }
                o[y * W + x] = sum / wsum;
            }
            return o;
        }

        /// A grid of tile values read between the tiles' centres (bilinear), at a point in tiles.
        static float Sample(float[] g, int W, int H, float fx, float fy)
        {
            float x = fx - 0.5f, y = fy - 0.5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(x), 0, W - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(y), 0, H - 1);
            int x1 = Mathf.Min(x0 + 1, W - 1), y1 = Mathf.Min(y0 + 1, H - 1);
            float ax = Mathf.Clamp01(x - x0), ay = Mathf.Clamp01(y - y0);
            float top = Mathf.Lerp(g[y0 * W + x0], g[y0 * W + x1], ax);
            float bottom = Mathf.Lerp(g[y1 * W + x0], g[y1 * W + x1], ax);
            return Mathf.Lerp(top, bottom, ay);
        }

        // ---------- the swamp's things (only for the eye: all on water tiles or on the walkway) ----------

        /// Pieces of mesh in one colour atlas, one mesh per piece of the map (fog of war).
        sealed class Pieces
        {
            public readonly List<Vector3> v = new();
            public readonly List<Vector2> uv = new();
            public readonly List<int> t = new();
        }

        sealed class SwampMeshes
        {
            public readonly ColorAtlas atlas = new();
            public readonly Dictionary<int, Pieces> byGroup = new();
            public Pieces For(int g) => byGroup.TryGetValue(g, out var p) ? p : byGroup[g] = new Pieces();

            /// A colour rounded to a step (the atlas holds a few thousand).
            public Vector2 UV(Color c)
            {
                c = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);   // a shade brighter than white would wrap round to another colour
                Color32 q = new((byte)(Mathf.Round(c.r * 40f) / 40f * 255f), (byte)(Mathf.Round(c.g * 40f) / 40f * 255f),
                                (byte)(Mathf.Round(c.b * 40f) / 40f * 255f), 255);
                return atlas.UV(q);
            }

            /// A box: centre, half sizes along its own axes, turned by `rot`.
            public void Box(Pieces p, Vector3 c, Vector3 half, Quaternion rot, Color col)
            {
                var uv = UV(col);
                Vector3 X = rot * new Vector3(half.x, 0, 0), Y = rot * new Vector3(0, half.y, 0), Z = rot * new Vector3(0, 0, half.z);
                Vector3 P(int sx, int sy, int sz) => c + X * sx + Y * sy + Z * sz;
                void Face(Vector3 a, Vector3 b, Vector3 cc, Vector3 d)
                {
                    int i = p.v.Count;
                    p.v.Add(a); p.v.Add(b); p.v.Add(cc); p.v.Add(d);
                    for (int k = 0; k < 4; k++) p.uv.Add(uv);
                    p.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                }
                Face(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));     // top
                Face(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1)); // bottom
                Face(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));     // +z
                Face(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1)); // -z
                Face(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1));     // +x
                Face(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1)); // -x
            }

            /// An egg (or any rounded lump): an ellipsoid of `radii`, a little narrower at the top.
            public void Egg(Pieces p, Vector3 c, Vector3 radii, Color col, int sides = 8, int rings = 6)
            {
                var uv = UV(col);
                int start = p.v.Count;
                for (int i = 0; i <= rings; i++)
                {
                    float lat = Mathf.PI * i / rings, y = Mathf.Cos(lat), ring = Mathf.Sin(lat) * (1f - 0.12f * y);
                    for (int k = 0; k < sides; k++)
                    {
                        float a = Mathf.PI * 2f * k / sides;
                        p.v.Add(c + new Vector3(Mathf.Cos(a) * ring * radii.x, y * radii.y, Mathf.Sin(a) * ring * radii.z)); p.uv.Add(uv);
                    }
                }
                void Tri(int i0, int i1, int i2)
                {
                    Vector3 A = p.v[i0], B = p.v[i1], C = p.v[i2];
                    if (Vector3.Dot(Vector3.Cross(B - A, C - A), (A + B + C) / 3f - c) < 0f) p.t.AddRange(new[] { i0, i2, i1 });
                    else p.t.AddRange(new[] { i0, i1, i2 });
                }
                for (int i = 0; i < rings; i++)
                    for (int k = 0; k < sides; k++)
                    {
                        int a0 = start + i * sides + k, a1 = start + i * sides + (k + 1) % sides;
                        int b0 = a0 + sides, b1 = a1 + sides;
                        if (i > 0) Tri(a0, a1, b0);
                        if (i < rings - 1) Tri(a1, b1, b0);
                    }
            }

            /// A flat disc lying on the water, `cut` radians missing (a lily pad's notch).
            public void Disc(Pieces p, Vector3 c, float r, float turn, float cut, Color col, int sides = 9)
            {
                var uv = UV(col);
                int centre = p.v.Count;
                p.v.Add(c); p.uv.Add(uv);
                for (int k = 0; k <= sides; k++)
                {
                    float a = turn + cut * 0.5f + (Mathf.PI * 2f - cut) * k / sides;
                    p.v.Add(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                    p.uv.Add(uv);
                }
                for (int k = 0; k < sides; k++) p.t.AddRange(new[] { centre, centre + 2 + k, centre + 1 + k });
            }

            /// A low mound: a ring of points round a raised middle.
            public void Mound(Pieces p, Vector3 c, float r, float h, Color col, System.Random rng)
            {
                var uv = UV(col);
                int centre = p.v.Count, sides = 7;
                p.v.Add(c + Vector3.up * h); p.uv.Add(uv);
                for (int k = 0; k < sides; k++)
                {
                    float a = Mathf.PI * 2f * k / sides, rr = r * (0.8f + 0.4f * (float)rng.NextDouble());
                    p.v.Add(c + new Vector3(Mathf.Cos(a) * rr, h * 0.45f, Mathf.Sin(a) * rr)); p.uv.Add(uv);
                }
                for (int k = 0; k < sides; k++)
                {
                    float a = Mathf.PI * 2f * k / sides;
                    p.v.Add(c + new Vector3(Mathf.Cos(a) * r * 1.35f, -0.08f, Mathf.Sin(a) * r * 1.35f)); p.uv.Add(uv);
                }
                for (int k = 0; k < sides; k++)
                {
                    int a = centre + 1 + k, b = centre + 1 + (k + 1) % sides;
                    int a2 = centre + 1 + sides + k, b2 = centre + 1 + sides + (k + 1) % sides;
                    p.t.AddRange(new[] { centre, b, a, a, b, b2, a, b2, a2 });
                }
            }

            /// A log: an eight-sided prism from `a` to `b`.
            public void Log(Pieces p, Vector3 a, Vector3 b, float r, Color bark, Color end)
            {
                var uvB = UV(bark); var uvE = UV(end);
                var axis = (b - a).normalized;
                var side = Vector3.Cross(axis, Vector3.up).normalized;
                if (side == Vector3.zero) side = Vector3.right;
                var up = Vector3.Cross(side, axis);
                const int n = 8;
                int start = p.v.Count;
                for (int k = 0; k < n; k++)
                {
                    float ang = Mathf.PI * 2f * k / n;
                    var o = (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * r;
                    p.v.Add(a + o); p.uv.Add(uvB);
                    p.v.Add(b + o); p.uv.Add(uvB);
                }
                for (int k = 0; k < n; k++)
                {
                    int i0 = start + k * 2, i1 = start + ((k + 1) % n) * 2;
                    p.t.AddRange(new[] { i0, i1 + 1, i1, i0, i0 + 1, i1 + 1 });
                }
                foreach (var (centre, flip) in new[] { (a, true), (b, false) })   // the cut ends
                {
                    int c0 = p.v.Count;
                    p.v.Add(centre); p.uv.Add(uvE);
                    for (int k = 0; k < n; k++)
                    {
                        float ang = Mathf.PI * 2f * k / n;
                        p.v.Add(centre + (side * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * r); p.uv.Add(uvE);
                    }
                    for (int k = 0; k < n; k++)
                    {
                        int x0 = c0 + 1 + k, x1 = c0 + 1 + (k + 1) % n;
                        if (flip) p.t.AddRange(new[] { c0, x0, x1 }); else p.t.AddRange(new[] { c0, x1, x0 });
                    }
                }
            }

            /// A small flat-bottomed boat's hull, pointed at both ends: `half` = half its length,
            /// `beam` = half its width, `depth` below the rim at the middle. Its own space: z along,
            /// the rim's middle at y 0; turned by `rot` and set at `c`. The outside, the inside a
            /// shade darker, a lighter rim on top.
            public void Hull(Pieces p, Vector3 c, Quaternion rot, float half, float beam, float depth, Color outside, Color inside, Color rim)
            {
                const int n = 10;   // sections along
                float[] across = { -1f, -0.82f, 0f, 0.82f, 1f };
                float[] down = { 0f, -0.7f, -1f, -0.7f, 0f };
                Vector3 Point(int i, int j, bool inner)
                {
                    float s = -1f + 2f * i / n;
                    float hw = beam * Mathf.Pow(Mathf.Max(0f, 1f - s * s), 0.5f) * (inner ? 0.86f : 1f);
                    float rimY = 0.12f * s * s;                                   // the ends rise
                    float d = depth * (1f - 0.45f * s * s) * (inner ? 0.8f : 1f);  // and the bottom with them
                    return new Vector3(across[j] * hw, rimY + down[j] * d, s * half);
                }
                void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col, System.Func<Vector3, Vector3, bool> outward)
                {
                    var uv = UV(col);
                    foreach (var (A, B, C) in new[] { (a, b, cc), (a, cc, d) })
                    {
                        if ((B - A).sqrMagnitude < 1e-8f || (C - A).sqrMagnitude < 1e-8f || (C - B).sqrMagnitude < 1e-8f) continue;
                        var nrm = Vector3.Cross(B - A, C - A);
                        int i0 = p.v.Count;
                        p.v.Add(c + rot * A); p.v.Add(c + rot * B); p.v.Add(c + rot * C);
                        p.uv.Add(uv); p.uv.Add(uv); p.uv.Add(uv);
                        if (outward(nrm, (A + B + C) / 3f)) p.t.AddRange(new[] { i0, i0 + 1, i0 + 2 });
                        else p.t.AddRange(new[] { i0, i0 + 2, i0 + 1 });
                    }
                }
                // away from the hull's middle line for the outside, towards it for the inside
                bool Out(Vector3 nrm, Vector3 at) => Vector3.Dot(nrm, at - new Vector3(0f, -depth * 0.3f, at.z * 0.5f)) > 0f;
                bool In(Vector3 nrm, Vector3 at) => !Out(nrm, at);
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < across.Length - 1; j++)
                    {
                        Quad(Point(i, j, false), Point(i + 1, j, false), Point(i + 1, j + 1, false), Point(i, j + 1, false), outside, Out);
                        Quad(Point(i, j, true), Point(i + 1, j, true), Point(i + 1, j + 1, true), Point(i, j + 1, true), inside, In);
                    }
                    foreach (int j in new[] { 0, across.Length - 1 })   // the rim: outer edge to inner edge, facing up
                        Quad(Point(i, j, false), Point(i + 1, j, false), Point(i + 1, j, true), Point(i, j, true), rim, (nrm, _) => nrm.y > 0f);
                }
            }
        }

        static readonly Color[] Wood =
        {
            new(0.42f, 0.31f, 0.19f), new(0.37f, 0.28f, 0.18f), new(0.45f, 0.35f, 0.22f), new(0.40f, 0.38f, 0.32f), new(0.33f, 0.26f, 0.17f),
        };

        int GroupOf(int t) => views != null ? tileGroup[t] : -1;

        /// The swamp: a walkway of planks over the boards, and in its water reed-mace, lily pads,
        /// tussocks, sunken logs and twisted trees; low mist and fireflies over it. The boards'
        /// planks go everywhere (a jetty in the village too).
        void BuildSwamp(int water)
        {
            var w = World;
            var meshes = new SwampMeshes();
            var shadowless = new SwampMeshes();   // the pads: flat on the water, no shadow
            BuildBoardwalk(meshes);
            if (water >= 0) BuildBogWater(water, meshes, shadowless);
            var holder = Holder(root, "Swamp");
            void Emit(SwampMeshes m, bool shadows)
            {
                if (m.byGroup.Count == 0) return;
                var mat = Own(MakeMaterial(Color.white));
                mat.SetTexture(BaseMapId, Own(m.atlas.ToTexture()));
                foreach (var (g, p) in m.byGroup)
                {
                    if (p.v.Count == 0) continue;
                    var mesh = Own(new Mesh { name = $"Swamp {g}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
                    mesh.SetVertices(p.v);
                    mesh.SetUVs(0, p.uv);
                    mesh.SetTriangles(p.t, 0);
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    var go = new GameObject(mesh.name);
                    go.transform.SetParent(views != null && g >= 0 ? views[g].Full.transform : holder, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = mat;
                    if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            Emit(meshes, true);
            Emit(shadowless, false);
            BuildSwampAir(water, holder);
        }

        /// Planks across the way on every boards tile, two runners under them, posts at the edges.
        void BuildBoardwalk(SwampMeshes m)
        {
            var w = World;
            int boards = w.MaterialId("boards");
            if (boards < 0) return;
            bool B(int x, int y) => w.InBounds(x, y) && w.Tiles[w.Index(x, y)] == boards;
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                if (!B(x, y)) continue;
                int t = w.Index(x, y);
                var p = m.For(GroupOf(t));
                var rng = new System.Random(t * 7 + w.Seed);
                float R() => (float)rng.NextDouble();
                // the way runs along x when there are boards east or west and none north and south,
                // or when both: then by which way the walkway is longer
                int along = (B(x - 1, y) ? 1 : 0) + (B(x + 1, y) ? 1 : 0), across = (B(x, y - 1) ? 1 : 0) + (B(x, y + 1) ? 1 : 0);
                bool runX = along > across || along == across && Run(B, x, y, 1, 0) >= Run(B, x, y, 0, 1);
                // in world space: x east, z north (tile y grows south)
                var dir = runX ? Vector3.right : Vector3.forward;
                var side = runX ? Vector3.forward : Vector3.right;
                float baseY = Footing(x + 0.5f, y + 0.5f);
                var centre = w.ToWorld(x + 0.5f, y + 0.5f, baseY);
                const int planks = 5;
                for (int k = 0; k < planks; k++)
                {
                    float off = -0.5f + (k + 0.5f) / planks;
                    var c = centre + dir * off + side * (R() - 0.5f) * 0.06f + Vector3.up * (0.015f + R() * 0.012f);
                    var rot = Quaternion.LookRotation(side) * Quaternion.Euler((R() - 0.5f) * 3f, (R() - 0.5f) * 5f, (R() - 0.5f) * 3f);
                    if (R() < 0.04f) continue;   // one missing here and there
                    m.Box(p, c, new Vector3(0.085f, 0.018f, 0.5f + R() * 0.03f), rot, Wood[rng.Next(Wood.Length)] * (0.9f + R() * 0.15f));
                }
                // runners under the planks, along the way
                foreach (float s in new[] { -0.36f, 0.36f })
                    m.Box(p, centre + side * s - Vector3.up * 0.02f, new Vector3(0.05f, 0.03f, 0.5f), Quaternion.LookRotation(dir), Wood[4] * 0.8f);
                // posts where the walkway has an edge: every other tile, on that side
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    int nx = x + (runX ? 0 : sgn), ny = y + (runX ? -sgn : 0);   // z north = tile y - 1
                    if (B(nx, ny)) continue;
                    if (((runX ? x : y) & 1) == 1) continue;
                    var post = centre + side * sgn * 0.47f + dir * (R() - 0.5f) * 0.3f;
                    float top = 0.1f + R() * 0.12f;
                    m.Box(p, post + Vector3.up * (top - 0.35f) * 0.5f, new Vector3(0.05f, (top + 0.35f) * 0.5f, 0.05f),
                          Quaternion.Euler((R() - 0.5f) * 8f, R() * 90f, (R() - 0.5f) * 8f), Wood[3] * 0.85f);
                }
            }
        }

        static int Run(System.Func<int, int, bool> b, int x, int y, int dx, int dy)
        {
            int n = 0;
            for (int k = 1; k < 6 && b(x + dx * k, y + dy * k); k++) n++;
            for (int k = 1; k < 6 && b(x - dx * k, y - dy * k); k++) n++;
            return n;
        }

        [Header("Болото: растения")]
        [Tooltip("Рогоз и камыш в болотной воде (доля клеток воды с зарослью).")]
        [Range(0f, 1f)] [SerializeField] float bogBankReeds = 0.35f;
        [Tooltip("Кувшинки (доля клеток воды).")]
        [Range(0f, 1f)] [SerializeField] float bogLilies = 0.3f;
        [Tooltip("Кочки с травой (доля клеток воды).")]
        [Range(0f, 0.5f)] [SerializeField] float bogTussocks = 0.12f;
        [Tooltip("Корявые деревья прямо в воде (доля клеток воды).")]
        [Range(0f, 0.3f)] [SerializeField] float bogTrees = 0.04f;
        [Tooltip("Коряги и бревна, наполовину в воде (доля клеток воды).")]
        [Range(0f, 0.3f)] [SerializeField] float bogLogs = 0.03f;

        void BuildBogWater(int water, SwampMeshes m, SwampMeshes flat)
        {
            var w = World;
            int boards = w.MaterialId("boards"), reeds = w.MaterialId("reeds");
            var kit = Kit;
            var trees = Holder(Holder(root, "Swamp"), "Trees");
            bool Wet(int x, int y) => w.InBounds(x, y) && w.Tiles[w.Index(x, y)] == water;
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int t = w.Index(x, y);
                if (w.Tiles[t] == reeds && Swampy(x, y)) { ReedMace(m.For(GroupOf(t)), m, x, y, Footing(x + 0.5f, y + 0.5f), t); continue; }
                if (w.Tiles[t] != water || !Swampy(x, y)) continue;
                var rng = new System.Random(t * 31 + w.Seed * 7 + 5);
                float R() => (float)rng.NextDouble();
                var p = m.For(GroupOf(t));
                float level = w.ElevationAt(x, y) - 0.07f;   // the surface (BuildWater)
                int dryNear = 0;
                bool nearWalk = false;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (!Wet(x + dx, y + dy)) dryNear++;
                    if (w.InBounds(x + dx, y + dy) && (w.Tiles[w.Index(x + dx, y + dy)] == boards || w.IsWalkable(x + dx, y + dy))) nearWalk = true;
                }
                Vector3 At(float fx, float fy, float h = 0f) => w.ToWorld(x + fx, y + fy, level + h);

                // reed-mace and reeds, thick by the banks
                // only right at the bank: reeds out in the open would look like ground one can walk on
                if (dryNear > 0 && R() < bogBankReeds) ReedMace(p, m, x, y, level - 0.1f, t);
                // lily pads in the open water, sometimes a flower
                if (dryNear == 0 && R() < bogLilies)
                {
                    var fp = flat.For(GroupOf(t));
                    int n = 2 + rng.Next(4);
                    for (int k = 0; k < n; k++)
                    {
                        var at = At(0.15f + R() * 0.7f, 0.15f + R() * 0.7f, 0.006f + k * 0.0015f);
                        var green = Color.Lerp(new Color(0.27f, 0.42f, 0.15f), new Color(0.38f, 0.50f, 0.20f), R());
                        flat.Disc(fp, at, 0.09f + R() * 0.1f, R() * 6.28f, 0.5f, green);
                        if (R() < 0.15f)
                        {
                            var petal = R() < 0.5f ? new Color(0.95f, 0.93f, 0.86f) : new Color(0.93f, 0.68f, 0.76f);
                            for (int q = 0; q < 6; q++)
                            {
                                var rot = Quaternion.Euler(-35f, q * 60f, 0f);
                                m.Box(p, at + Vector3.up * 0.03f + rot * new Vector3(0, 0, 0.03f), new Vector3(0.018f, 0.004f, 0.035f), rot, petal);
                            }
                            m.Box(p, at + Vector3.up * 0.035f, new Vector3(0.012f, 0.012f, 0.012f), Quaternion.identity, new Color(0.95f, 0.8f, 0.25f));
                        }
                    }
                }
                // a tussock: a mound of old grass rising out of the water
                if (R() < bogTussocks)
                {
                    var at = At(0.25f + R() * 0.5f, 0.25f + R() * 0.5f);
                    m.Mound(p, at, 0.2f + R() * 0.14f, 0.1f + R() * 0.06f, Color.Lerp(new Color(0.27f, 0.29f, 0.14f), new Color(0.38f, 0.36f, 0.18f), R()), rng);
                    if (kit != null) { var par = ParentOf(t, trees); kit.Place(PropKind.Grass, par.InverseTransformPoint(at + Vector3.up * 0.08f), t * 13 + 1, par, natureScale * 1.3f); }
                }
                // a log lying half in the water
                if (R() < bogLogs)
                {
                    float a = R() * Mathf.PI, len = 0.5f + R() * 0.5f;
                    var c = At(0.5f, 0.5f, 0.0f);
                    var d = new Vector3(Mathf.Cos(a), (R() - 0.5f) * 0.2f, Mathf.Sin(a)) * len;
                    m.Log(p, c - d, c + d, 0.08f + R() * 0.05f, new Color(0.30f, 0.25f, 0.18f) * (0.85f + R() * 0.2f), new Color(0.55f, 0.45f, 0.30f));
                }
                // a twisted tree standing in the water, not over the walkway
                if (!nearWalk && kit != null && kit.Has(PropKind.SwampTree) && R() < bogTrees)
                {
                    var par = ParentOf(t, trees);
                    kit.Place(PropKind.SwampTree, par.InverseTransformPoint(At(0.5f, 0.5f, -0.05f)), t * 17 + 3, par, natureScale);
                }
            }
        }

        /// A clump of reed-mace and reeds on a tile, its feet at `foot`: thin blades, some with the
        /// brown head.
        void ReedMace(Pieces p, SwampMeshes m, int x, int y, float foot, int t)
        {
            var w = World;
            var rng = new System.Random(t * 97 + w.Seed + 3);
            float R() => (float)rng.NextDouble();
            var c = new Vector2(0.2f + R() * 0.6f, 0.2f + R() * 0.6f);
            int n = 6 + rng.Next(8);
            for (int k = 0; k < n; k++)
            {
                var at = w.ToWorld(x + c.x + (R() - 0.5f) * 0.5f, y + c.y + (R() - 0.5f) * 0.5f, foot);
                float h = 0.55f + R() * 0.55f;
                var lean = Quaternion.Euler((R() - 0.5f) * 16f, R() * 180f, (R() - 0.5f) * 16f);
                var green = Color.Lerp(new Color(0.30f, 0.40f, 0.16f), new Color(0.45f, 0.48f, 0.22f), R());
                bool leaf = R() < 0.45f;
                m.Box(p, at + lean * Vector3.up * h * 0.5f, new Vector3(leaf ? 0.03f : 0.012f, h * 0.5f, leaf ? 0.006f : 0.012f), lean, green);
                if (!leaf && R() < 0.6f)   // the brown head of the reed-mace
                    m.Box(p, at + lean * Vector3.up * (h - 0.12f), new Vector3(0.028f, 0.075f, 0.028f), lean, new Color(0.34f, 0.21f, 0.11f));
            }
        }

        Transform ParentOf(int t, Transform fallback) => views != null && tileGroup[t] >= 0 ? views[tileGroup[t]].Full.transform : fallback;

        [Header("Болото: воздух")]
        [Tooltip("Туман, что стелется над болотом (0 — нет).")]
        [Range(0f, 1f)] [SerializeField] float bogMist = 0.6f;
        [Tooltip("Светлячки над болотом (0 — нет).")]
        [Range(0f, 1f)] [SerializeField] float bogFireflies = 0.6f;

        /// Over every swamp region: soft low puffs of mist drifting slowly, fireflies wandering.
        void BuildSwampAir(int water, Transform holder)
        {
            var w = World;
            if (bogMist <= 0f && bogFireflies <= 0f) return;
            var soft = Own(SoftDot());
            foreach (var r in w.Regions)
            {
                if (r.Biome != "swamp") continue;
                // the region's tiles: a box round them and its height
                int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue, n = 0;
                float hSum = 0f;
                for (int y = 0; y < w.Height; y++)
                for (int x = 0; x < w.Width; x++)
                {
                    if (w.RegionAt(x, y) != r.Id) continue;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                    hSum += Surface(x + 0.5f, y + 0.5f); n++;
                }
                if (n == 0) continue;
                var centre = w.ToWorld((x0 + x1 + 1) * 0.5f, (y0 + y1 + 1) * 0.5f, hSum / n);
                var size = new Vector3(x1 - x0 + 1, 0.1f, y1 - y0 + 1);
                int g = GroupOf(w.Index(r.Center.x, r.Center.y));
                var parent = views != null && g >= 0 ? views[g].Full.transform : holder;
                if (bogMist > 0f)
                    Air(parent, $"Mist {r.Id}", centre + Vector3.up * 0.3f, size * 0.85f, soft, false,
                        max: Mathf.RoundToInt(n / 10f * bogMist), size: (2.5f, 5.5f), life: (14f, 24f),
                        color: new Color(0.78f, 0.82f, 0.70f, 0.13f), speed: 0.12f, noise: 0.05f);
                if (bogFireflies > 0f)
                    Air(parent, $"Fireflies {r.Id}", centre + Vector3.up * 0.9f, size * 0.8f + Vector3.up * 1.4f, soft, true,
                        max: Mathf.RoundToInt(n / 40f * bogFireflies), size: (0.06f, 0.11f), life: (4f, 9f),
                        color: new Color(0.85f, 1f, 0.45f, 1f), speed: 0.05f, noise: 0.6f);
            }
        }

        void Air(Transform parent, string name, Vector3 at, Vector3 box, Texture2D tex, bool glow, int max,
                 (float, float) size, (float, float) life, Color color, float speed, float noise)
        {
            if (max <= 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.Item1, life.Item2);
            main.startSize = new ParticleSystem.MinMaxCurve(size.Item1, size.Item2);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, speed);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            main.loop = true;
            var em = ps.emission;
            em.rateOverTime = max / ((life.Item1 + life.Item2) * 0.5f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            if (glow)   // blinking: on, off, on
                grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.1f, 0.4f),
                                     new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            else
                grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            if (noise > 0f)
            {
                var nz = ps.noise;
                nz.enabled = true;
                nz.strength = noise;
                nz.frequency = 0.3f;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = Own(new Material(shader) { name = name });
            mat.SetTexture(BaseMapId, tex);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", glow ? 2f : 0f);   // additive glow, or plain see-through mist
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", glow ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        /// A soft round spot, white, fading out to the edge.
        static Texture2D SoftDot()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Soft dot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f);
                float a = Mathf.Clamp01(1f - d);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // ---------- the find-spots of the wild (a model instead of the crate) ----------

        /// A spot's own look for the wild ones: a rotten log, a stump, a sunken cart, a ring of
        /// mushrooms, a reed bed; the walkway and the pier are the planks already (only the name).
        /// False: not one of these. `holder` stands on the spot's 2×2 middle; `top` gets the height
        /// for the name over it.
        bool WildSpot(string name, Vector2Int tile, Transform holder, ref float top)
        {
            if (name is not ("rotten_log" or "stump" or "tussock" or "sunken_cart" or "mushroom_ring" or "reed_bed" or "walkway" or "pier" or "witch_hut" or "boat" or "orchard" or "net_racks")) return false;
            var w = World;
            holder.rotation = Quaternion.identity;
            if (name == "pier") { top = 1.3f; return true; }   // the pier itself is of the world file (WorldLakes.cs)
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(tile.x * 131 + tile.y * 7 + w.Seed);
            float R() => (float)rng.NextDouble();
            var kit = Kit;
            // which way a long thing lies: along a walkway when on one, else any way
            int boards = w.MaterialId("boards");
            bool B(int x, int y) => w.InBounds(x, y) && w.Tiles[w.Index(x, y)] == boards;
            float yaw = R() * 180f;
            if (B(tile.x, tile.y))
            {
                yaw = (B(tile.x - 1, tile.y) || B(tile.x + 2, tile.y) ? 90f : 0f) + (R() - 0.5f) * 14f;
                holder.position += Vector3.up * 0.04f;   // on the planks, not in them
            }
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var bark = new Color(0.31f, 0.25f, 0.17f);
            var moss = new Color(0.30f, 0.42f, 0.16f);
            switch (name)
            {
                case "orchard":   // a basket of apples at the pickers' feet (the trees: the world file's), some rolled out
                {
                    var wicker = new Color(0.60f, 0.44f, 0.24f);
                    for (int k = 0; k < 5; k++)
                        m.Log(p, Vector3.up * k * 0.07f, Vector3.up * (k * 0.07f + 0.071f), 0.25f + k * 0.017f, wicker * (k % 2 == 0 ? 1f : 0.85f), new Color(0.3f, 0.21f, 0.12f));
                    for (int k = 0; k < 20; k++)
                    {
                        bool inside = k < 15;
                        float a = k * 2.4f, r = inside ? 0.26f * Mathf.Sqrt(k / 15f) : 0.5f + R() * 0.3f;
                        m.Egg(p, new Vector3(Mathf.Cos(a) * r, inside ? 0.39f + 0.07f * (1f - k / 15f) : 0.05f, Mathf.Sin(a) * r), Vector3.one * 0.058f,
                              Color.Lerp(new Color(0.78f, 0.16f, 0.10f), new Color(0.80f, 0.62f, 0.20f), R() * R()));
                    }
                    top = 0.75f;
                    break;
                }
                case "net_racks":   // between the racks (the world file's): a net in a heap, its corks, a fish basket
                {
                    var cord = new Color(0.35f, 0.31f, 0.24f);
                    m.Mound(p, new Vector3(-0.25f, 0f, 0.1f), 0.42f, 0.2f, cord, rng);
                    m.Mound(p, new Vector3(0.05f, 0f, 0.28f), 0.28f, 0.13f, cord * 1.15f, rng);
                    for (int k = 0; k < 9; k++)
                    {
                        float a = R() * Mathf.PI * 2f, r = 0.15f + R() * 0.28f;
                        m.Egg(p, new Vector3(-0.22f + Mathf.Cos(a) * r, 0.2f - r * 0.3f, 0.12f + Mathf.Sin(a) * r), Vector3.one * 0.045f, new Color(0.78f, 0.64f, 0.42f));
                    }
                    for (int k = 0; k < 4; k++)
                        m.Log(p, new Vector3(0.5f, k * 0.06f, -0.2f), new Vector3(0.5f, k * 0.06f + 0.061f, -0.2f), 0.19f + k * 0.01f, new Color(0.56f, 0.41f, 0.23f) * (k % 2 == 0 ? 1f : 0.86f), new Color(0.28f, 0.2f, 0.12f));
                    top = 1.75f;   // over the racks, not among them
                    break;
                }
                case "rotten_log":
                {
                    float len = 0.65f + R() * 0.15f, r = 0.15f;
                    var a = turn * new Vector3(0f, r * 0.8f, -len);
                    var b = turn * new Vector3(0f, r * 0.75f, len);
                    m.Log(p, a, b, r, bark, new Color(0.56f, 0.43f, 0.28f));
                    for (int k = 0; k < 5; k++)   // moss on its back
                    {
                        var at = Vector3.Lerp(a, b, 0.1f + R() * 0.8f) + Vector3.up * r * 0.85f;
                        m.Box(p, at, new Vector3(0.07f + R() * 0.05f, 0.025f, 0.1f + R() * 0.08f), turn * Quaternion.Euler(0f, (R() - 0.5f) * 40f, 0f), moss * (0.85f + R() * 0.3f));
                    }
                    m.Log(p, b + turn * new Vector3(0.1f, -0.05f, 0.25f), b + turn * new Vector3(0.18f, -0.08f, 0.5f), r * 0.6f, bark * 0.9f, new Color(0.5f, 0.38f, 0.25f));   // a broken-off piece
                    if (kit != null)
                        for (int k = 0; k < 4; k++)
                            kit.Place(PropKind.Mushrooms, Vector3.Lerp(a, b, 0.15f + R() * 0.7f) + turn * new Vector3((R() < 0.5f ? -1 : 1) * r * 1.1f, -r * 0.7f, 0f), tile.x * 31 + k, holder, 1.1f);
                    top = r * 2.2f;
                    break;
                }
                case "tussock":
                {
                    // a big hummock of the bog: a mound of peat grown over with old and new sedge,
                    // a smaller one leaning on it, dry blades lying over the top
                    var peat = new Color(0.25f, 0.22f, 0.14f);
                    var sedge = new Color(0.36f, 0.37f, 0.17f);
                    m.Mound(p, Vector3.zero, 0.62f, 0.42f, Color.Lerp(peat, sedge, 0.55f), rng);
                    var side = Quaternion.Euler(0f, R() * 360f, 0f) * new Vector3(0.55f, 0f, 0f);
                    m.Mound(p, side, 0.34f, 0.22f, Color.Lerp(peat, sedge, 0.3f), rng);
                    for (int k = 0; k < 40; k++)   // dry blades drooping from the top over its sides
                    {
                        float a = R() * Mathf.PI * 2f, from = R() * 0.25f;
                        var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        var root = dir * from + Vector3.up * 0.38f;
                        var tip = dir * (from + 0.3f + R() * 0.2f) + Vector3.up * (0.2f + R() * 0.25f);
                        var dry = Color.Lerp(new Color(0.68f, 0.6f, 0.34f), new Color(0.5f, 0.5f, 0.24f), R());
                        m.Log(p, root, tip, 0.016f, dry, dry);
                    }
                    if (kit != null)
                        for (int k = 0; k < 5; k++)
                        {
                            var at = Quaternion.Euler(0f, k * 72f + R() * 40f, 0f) * new Vector3(0.18f, 0.34f, 0f);
                            kit.Place(PropKind.Grass, at, tile.y * 31 + tile.x + k, holder, 1.3f);
                        }
                    top = 0.9f;
                    break;
                }
                case "stump":
                {
                    float r = 0.24f, h = 0.32f;
                    m.Log(p, new Vector3(0f, -0.05f, 0f), new Vector3(0f, h, 0f), r, bark, new Color(0.62f, 0.5f, 0.33f));
                    for (int k = 0; k < 5; k++)   // roots
                    {
                        var dir = Quaternion.Euler(0f, k * 72f + R() * 30f, 0f);
                        m.Log(p, dir * new Vector3(0f, 0.08f, r * 0.6f), dir * new Vector3(0f, -0.04f, r * 1.8f), 0.05f, bark * 0.9f, bark);
                    }
                    if (kit != null) kit.Place(PropKind.Mushrooms, new Vector3(r * 0.9f, 0.02f, 0.05f), tile.y * 31, holder, 1.1f);
                    top = h + 0.1f;
                    break;
                }
                case "sunken_cart":
                {
                    var wood = new Color(0.42f, 0.38f, 0.31f);
                    var tilt = turn * Quaternion.Euler(14f, 0f, -9f);   // nose down in the mire, leaning
                    m.Box(p, tilt * new Vector3(0f, 0.08f, 0f), new Vector3(0.42f, 0.03f, 0.62f), tilt, wood);           // the bed
                    foreach (float sx in new[] { -0.42f, 0.42f })                                                         // its sides
                        m.Box(p, tilt * new Vector3(sx, 0.2f, 0f), new Vector3(0.025f, 0.11f, 0.62f), tilt, wood * 0.9f);
                    m.Box(p, tilt * new Vector3(0f, 0.2f, -0.62f), new Vector3(0.42f, 0.11f, 0.025f), tilt, wood * 0.85f);
                    m.Box(p, tilt * new Vector3(0f, 0.12f, 0.95f), new Vector3(0.02f, 0.02f, 0.35f), tilt, wood * 0.8f);  // the shaft
                    // one wheel up at the back, the other sunk to the hub
                    foreach (var (sx, sink) in new[] { (-0.48f, 0.05f), (0.48f, -0.16f) })
                    {
                        var hub = tilt * new Vector3(sx, 0.12f + sink, -0.3f);
                        var axis = tilt * Vector3.right;
                        m.Log(p, hub - axis * 0.035f, hub + axis * 0.035f, 0.3f, wood * 0.8f, wood * 0.75f);
                        for (int k = 0; k < 4; k++)
                            m.Box(p, hub + axis * 0.04f, new Vector3(0.015f, 0.28f, 0.02f), tilt * Quaternion.Euler(k * 45f, 0f, 0f), wood * 0.6f);
                    }
                    top = 0.5f;
                    break;
                }
                case "mushroom_ring":
                {
                    if (kit != null)
                        for (int k = 0; k < 11; k++)
                        {
                            float a = k / 11f * Mathf.PI * 2f + R() * 0.3f, rr = 0.55f + R() * 0.12f;
                            kit.Place(PropKind.Mushrooms, new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr), tile.x * 7 + k, holder, 1.3f);
                        }
                    top = 0.3f;
                    break;
                }
                case "boat":
                {
                    // moored in the water beside the spot: on the side with the most water just past
                    // it, lying along that side; with no water by it, pulled up on the bank
                    int water = w.MaterialId("water");
                    bool Wt(int x, int y) => w.InBounds(x, y) && w.Tiles[w.Index(x, y)] == water;
                    int best = 0;
                    Vector2Int way = Vector2Int.zero;
                    foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                    {
                        int n = 0;
                        for (int i = 0; i < 2; i++)
                        for (int k = 0; k < 2; k++)
                        {
                            int x = tile.x + (d.x > 0 ? 2 + k : d.x < 0 ? -1 - k : i);
                            int y = tile.y + (d.y > 0 ? 2 + k : d.y < 0 ? -1 - k : i);
                            if (Wt(x, y)) n++;
                        }
                        if (n > best) { best = n; way = d; }
                    }
                    float cx = tile.x + 1f, cy = tile.y + 1f, lift = 0f;
                    float boatYaw = yaw;
                    if (best >= 3)
                    {
                        cx += way.x * 2f; cy += way.y * 2f;
                        boatYaw = (way.x != 0 ? 0f : 90f) + (R() - 0.5f) * 16f;   // along the side it lies by
                    }
                    else lift = 0.03f;   // on dry ground: the keel on it
                    int bx = Mathf.Clamp((int)cx, 0, w.Width - 1), by = Mathf.Clamp((int)cy, 0, w.Height - 1);
                    float level = Wt(bx, by) ? w.ElevationAt(bx, by) - 0.07f : Footing(cx, cy);
                    var at = holder.InverseTransformPoint(w.ToWorld(cx, cy, level));
                    var rot = Quaternion.Euler(lift > 0f ? 4f : 0f, boatYaw, lift > 0f ? 6f : 0f);   // ashore it lists a little
                    const float half = 1.15f, beam = 0.42f;
                    var hullAt = at + Vector3.up * (0.27f + lift);   // the rim this high: the bottom inside clear of the water (a sound boat)
                    Rowboat(m, p, hullAt, rot);
                    if (best >= 3)
                    {
                        // tied by the bow to a post stuck in the water by the spot
                        var bow = hullAt + rot * new Vector3(0f, 0.1f, half - 0.05f);
                        var post = at + rot * new Vector3(beam * -1.6f * (way.x + way.y >= 0 ? 1f : -1f), 0f, half - 0.25f);
                        m.Box(p, post + Vector3.up * 0.05f, new Vector3(0.05f, 0.35f, 0.05f), Quaternion.Euler(4f, R() * 90f, -3f), Wood[4]);
                        m.Log(p, bow, post + Vector3.up * 0.3f, 0.012f, new Color(0.55f, 0.48f, 0.34f), new Color(0.55f, 0.48f, 0.34f));
                    }
                    top = at.y + 0.6f + lift;
                    break;
                }
                case "walkway":
                {
                    // a footway of planks over the mud out to the nearest water, ending on posts in it,
                    // the last planks over the water; with no water near, a short one over the mud
                    int water = w.MaterialId("water");
                    bool Wt(int x, int y) => w.InBounds(x, y) && w.Tiles[w.Index(x, y)] == water;
                    Vector2 from = new(tile.x + 1f, tile.y + 1f), to = from;
                    float bestD = float.MaxValue;
                    for (int y = tile.y - 6; y <= tile.y + 7; y++)
                    for (int x = tile.x - 6; x <= tile.x + 7; x++)
                    {
                        if (!Wt(x, y)) continue;
                        float dd = (new Vector2(x + 0.5f, y + 0.5f) - from).sqrMagnitude;
                        if (dd < bestD) { bestD = dd; to = new Vector2(x + 0.5f, y + 0.5f); }
                    }
                    if (bestD < float.MaxValue)
                    {
                        var dir = (to - from).normalized;
                        float reach = (to - from).magnitude + 0.7f;   // past the bank into the water
                        var look = Quaternion.LookRotation(new Vector3(dir.x, 0f, -dir.y));
                        float lastY = 0f;
                        Vector3 last = Vector3.zero;
                        int count = Mathf.CeilToInt((reach + 0.6f) / 0.27f);
                        bool wet = false;
                        for (int k = 0; k < count; k++)
                        {
                            float s = -0.6f + k * 0.27f;
                            var q = from + dir * s;
                            int qx = (int)q.x, qy = (int)q.y;
                            bool overWater = Wt(qx, qy);
                            float y = overWater ? lastY : Footing(q.x, q.y) + 0.04f;
                            if (overWater && !wet) { wet = true; y = lastY = Mathf.Max(lastY, w.ElevationAt(qx, qy) - 0.07f + 0.12f); }
                            if (!overWater) lastY = y;
                            var c = holder.InverseTransformPoint(w.ToWorld(q.x, q.y, y));
                            c += look * new Vector3((R() - 0.5f) * 0.05f, k % 4 == 2 && !wet ? -0.015f : 0f, 0f);
                            var tone = Color.Lerp(new Color(0.36f, 0.29f, 0.2f), new Color(0.48f, 0.4f, 0.28f), R());
                            m.Box(p, c, new Vector3(0.36f + R() * 0.1f, 0.022f, 0.11f), look * Quaternion.Euler(0f, (R() - 0.5f) * 8f, (R() - 0.5f) * 4f), tone);
                            if (k > 0)   // the runners under them
                                foreach (float side in new[] { -0.2f, 0.2f })
                                {
                                    var a = last + look * new Vector3(side, -0.04f, 0f);
                                    var b = c + look * new Vector3(side, -0.04f, 0f);
                                    m.Box(p, (a + b) * 0.5f, new Vector3(0.03f, 0.02f, (b - a).magnitude * 0.5f + 0.02f), Quaternion.LookRotation(b - a), bark);
                                }
                            last = c;
                        }
                        foreach (float side in new[] { -0.3f, 0.3f })   // posts at the far end, deep in the water
                        {
                            var post = last + look * new Vector3(side, 0f, -0.05f);
                            m.Box(p, post + Vector3.up * -0.2f, new Vector3(0.05f, 0.33f, 0.05f), Quaternion.Euler((R() - 0.5f) * 8f, R() * 90f, (R() - 0.5f) * 8f), Wood[4]);
                        }
                        top = 0.3f;
                        break;
                    }
                    // a short footway of planks laid over the mud, a little askew, two of them sunk
                    float foot = 0.02f;
                    for (int k = 0; k < 7; k++)
                    {
                        var at = turn * new Vector3((R() - 0.5f) * 0.06f, foot + (k % 3 == 2 ? -0.015f : 0f), -0.78f + k * 0.26f);
                        var tone = Color.Lerp(new Color(0.36f, 0.29f, 0.2f), new Color(0.48f, 0.4f, 0.28f), R());
                        m.Box(p, at, new Vector3(0.42f + R() * 0.12f, 0.025f, 0.11f), turn * Quaternion.Euler(0f, (R() - 0.5f) * 10f, (R() - 0.5f) * 4f), tone);
                    }
                    foreach (float side in new[] { -0.17f, 0.17f })   // the two runners under them
                        m.Box(p, turn * new Vector3(side, 0f, 0f), new Vector3(0.035f, 0.02f, 0.9f), turn, bark);
                    top = 0.25f;
                    break;
                }
                case "witch_hut":
                    HerbCamp(m, p, holder, R, bark, withPot: false);   // nobody home: the fire alone
                    top = 1.0f;
                    break;
                case "reed_bed":
                {
                    float foot = Footing(tile.x + 1, tile.y + 1);
                    for (int k = 0; k < 4; k++)
                        ReedMace(p, m, tile.x + (k & 1), tile.y + (k >> 1), foot, tile.x * 11 + tile.y * 5 + k);
                    // ReedMace works in the world: back into the holder's space
                    for (int k = 0; k < p.v.Count; k++) p.v[k] = holder.InverseTransformPoint(p.v[k]);
                    top = 1.1f;
                    break;
                }
            }
            if (p.v.Count > 0)
            {
                var mesh = Own(new Mesh { name = $"Spot {name}" });
                mesh.SetVertices(p.v);
                mesh.SetUVs(0, p.uv);
                mesh.SetTriangles(p.t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var mat = Own(MakeMaterial(Color.white));
                mat.SetTexture(BaseMapId, Own(m.atlas.ToTexture()));
                var go = new GameObject("Model");
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return true;
        }

        /// The herb witch's camp: a cauldron on a fire (its light flickering), a rack of herbs
        /// drying behind it. In the holder's space, the fire to the south (the camera's side).
        void HerbCamp(SwampMeshes m, Pieces p, Transform holder, System.Func<float> R, Color bark, bool withPot)
        {
            var village = VillageKit.Load();
            // the camera looks from the south: the fire in front, the rack behind it, both seen
            var turn = Quaternion.Euler(0f, (R() - 0.5f) * 30f, 0f);
            var fire = turn * new Vector3(-0.15f, 0f, -0.4f);
            for (int k = 0; k < 6; k++)   // a ring of stones
            {
                var at = fire + Quaternion.Euler(0f, k * 60f + R() * 20f, 0f) * new Vector3(0f, 0.03f, 0.3f);
                m.Box(p, at, new Vector3(0.07f, 0.045f, 0.06f), Quaternion.Euler(R() * 20f, R() * 90f, R() * 20f), new Color(0.32f, 0.31f, 0.29f) * (0.85f + R() * 0.2f));
            }
            for (int k = 0; k < 4; k++)   // the logs, crossed
            {
                var dir = Quaternion.Euler(0f, k * 45f + R() * 10f, 0f) * Vector3.forward * 0.2f;
                m.Log(p, fire - dir + Vector3.up * 0.04f, fire + dir + Vector3.up * 0.06f, 0.035f, bark, new Color(0.2f, 0.12f, 0.08f));
            }
            for (int k = 0; k < 5; k++)   // flames
            {
                var at = fire + new Vector3((R() - 0.5f) * 0.12f, 0.1f + R() * 0.06f, (R() - 0.5f) * 0.12f);
                m.Box(p, at, new Vector3(0.03f, 0.06f + R() * 0.05f, 0.03f), Quaternion.Euler(0f, R() * 90f, 0f),
                      Color.Lerp(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.85f, 0.3f), R()));
            }
            var lightGo = new GameObject("Fire light");
            lightGo.transform.SetParent(holder, false);
            lightGo.transform.localPosition = fire + Vector3.up * 0.45f + turn * new Vector3(0f, 0f, -0.45f);   // beside the pot, above the stones
            var glow = lightGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.62f, 0.3f);
            glow.range = 3.5f;
            glow.shadows = LightShadows.None;
            lightGo.AddComponent<Flicker>().intensity = 1.1f;
            // the cauldron hung from three tall poles, wide apart so none goes through it
            if (withPot && village != null && village.Get("Cauldron") is GameObject pot)
            {
                var apex = fire + Vector3.up * 1.15f;
                for (int k = 0; k < 3; k++)
                {
                    var foot = fire + Quaternion.Euler(0f, k * 120f + 30f, 0f) * new Vector3(0f, 0f, 0.52f);
                    m.Log(p, foot, apex + (apex - foot).normalized * 0.08f, 0.018f, bark * 0.9f, bark);
                }
                var c = Instantiate(pot, holder, false).transform;
                Battle.HeldItems.Tint(c.gameObject);
                c.localScale *= 0.45f;
                var b = Bounds(c);
                c.localPosition = fire + Vector3.up * (0.14f - (b.min.y - holder.position.y));
                b = Bounds(c);
                float rim = b.max.y - holder.position.y;
                m.Box(p, apex + Vector3.down * (apex.y - rim) * 0.5f, new Vector3(0.006f, (apex.y - rim) * 0.5f, 0.006f), Quaternion.identity, new Color(0.22f, 0.2f, 0.18f));   // the chain
                m.Disc(p, fire + Vector3.up * (rim - 0.03f), b.extents.x * 0.78f, 0f, 0f, new Color(0.2f, 0.27f, 0.12f), 12);   // the brew
            }
            // the drying rack: two posts, a pole, bunches of herbs hanging head down
            var rackAt = turn * new Vector3(0.1f, 0f, 0.55f);
            var along = turn * Vector3.right;
            var wood = new Color(0.40f, 0.32f, 0.22f);
            foreach (float e in new[] { -0.4f, 0.4f })
                m.Box(p, rackAt + along * e + Vector3.up * 0.4f, new Vector3(0.025f, 0.42f, 0.025f), turn * Quaternion.Euler(0f, 0f, (R() - 0.5f) * 6f), wood);
            m.Box(p, rackAt + Vector3.up * 0.78f, new Vector3(0.47f, 0.02f, 0.02f), turn, wood * 0.9f);
            for (int k = 0; k < 9; k++)
            {
                var hang = rackAt + along * (-0.34f + k * 0.085f) + Vector3.up * 0.78f;
                var herb = Color.Lerp(new Color(0.42f, 0.5f, 0.22f), new Color(0.55f, 0.48f, 0.25f), R());
                if (R() < 0.25f) herb = Color.Lerp(herb, new Color(0.55f, 0.35f, 0.5f), 0.6f);   // a bunch of heather
                m.Box(p, hang - Vector3.up * 0.05f, new Vector3(0.006f, 0.05f, 0.006f), Quaternion.identity, new Color(0.6f, 0.52f, 0.36f));   // the string
                for (int q = 0; q < 3; q++)   // a bunch: a few stalks fanning down
                {
                    var fan = Quaternion.Euler((R() - 0.5f) * 30f, R() * 180f, (R() - 0.5f) * 30f);
                    m.Box(p, hang - Vector3.up * 0.1f + fan * Vector3.down * 0.06f, new Vector3(0.012f, 0.07f + R() * 0.02f, 0.012f), fan, herb * (0.9f + R() * 0.2f));
                }
            }
        }

        /// A rowboat: the hull, two seats across, two oars lying in the bottom. `rim` = the middle of
        /// its rim (0.27 over the water keeps the bottom inside dry), `rot` turns its length (z).
        void Rowboat(SwampMeshes m, Pieces p, Vector3 rim, Quaternion rot)
        {
            const float half = 1.15f, beam = 0.42f, depth = 0.3f;
            m.Hull(p, rim, rot, half, beam, depth, new Color(0.30f, 0.24f, 0.17f), new Color(0.38f, 0.30f, 0.20f), new Color(0.47f, 0.38f, 0.26f));
            foreach (float z in new[] { -0.42f, 0.38f })
            {
                float s = z / half, hw = beam * Mathf.Sqrt(1f - s * s) * 0.86f;
                m.Box(p, rim + rot * new Vector3(0f, -0.06f + 0.12f * s * s, z), new Vector3(hw, 0.018f, 0.09f), rot, Wood[2]);
            }
            foreach (float side in new[] { -0.14f, 0.16f })
            {
                var a = rim + rot * new Vector3(side, -0.03f, -0.85f);
                var b = rim + rot * new Vector3(side * 0.6f, -0.02f, 0.55f);
                m.Log(p, a, b, 0.022f, Wood[3], Wood[3]);
                m.Box(p, b + rot * new Vector3(0f, 0f, 0.22f), new Vector3(0.07f, 0.012f, 0.22f), rot * Quaternion.Euler(0f, 0f, side * 60f), Wood[0]);   // the blade
            }
        }

        /// The herb witch's camp where the world file has it (a "herb camp" prop, 2 x 2 tiles,
        /// blocking the way like any prop): her fire with the cauldron and the rack of herbs.
        void HerbWitchCamp(Vector3 at, Transform parent, int seed)
        {
            var holder = new GameObject("Herb witch's camp").transform;
            holder.SetParent(parent, false);
            holder.position = at;
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var m = new SwampMeshes();
            var p = m.For(-1);
            HerbCamp(m, p, holder, R, new Color(0.31f, 0.25f, 0.17f), withPot: true);
            var mesh = Own(new Mesh { name = "Herb camp" });
            mesh.SetVertices(p.v);
            mesh.SetUVs(0, p.uv);
            mesh.SetTriangles(p.t, 0);
            mesh.RecalculateNormals();
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(m.atlas.ToTexture()));
            var go = new GameObject("Model");
            go.transform.SetParent(holder, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// Each swamp its own beasts, so they are not all alike: a fox about the first (running to
        /// and fro), ducks on the water of the second, a deer at the edge of the third, and round.
        void SwampBeasts(Transform parent, Region region, System.Func<int, int, int, bool> free)
        {
            var w = World;
            int order = 0;
            foreach (var r in w.Regions) if (r.Biome == "swamp" && r.Id < region.Id) order++;
            var rng = new System.Random(w.Seed * 7349 + region.Id * 104729);
            Vector2Int? Spot()
            {
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    int x = region.Center.x + rng.Next(-14, 15), y = region.Center.y + rng.Next(-14, 15);
                    if (free(x, y, region.Id)) return new Vector2Int(x, y);
                }
                return null;
            }
            switch (order % 3)
            {
                case 0:
                    if (Spot() is { } f) PlaceAnimal(parent, "fox", f.x, f.y, rng, roam: 3.5f, roamSpeed: 1.2f);
                    break;
                case 1:
                {
                    var kit = VillageKit.Load();
                    if (kit == null) break;
                    var water = new List<Vector2Int>();
                    for (int y = region.Center.y - 20; y <= region.Center.y + 20; y++)
                    for (int x = region.Center.x - 20; x <= region.Center.x + 20; x++)
                        if (w.InBounds(x, y) && w.RegionAt(x, y) == region.Id && OnWater(x, y) &&
                            OnWater(x - 1, y) && OnWater(x + 1, y) && OnWater(x, y - 1) && OnWater(x, y + 1)) water.Add(new(x, y));
                    if (water.Count == 0) break;
                    var flock = water[rng.Next(water.Count)];
                    for (int i = 0; i < 4; i++)   // a little flock, close together
                    {
                        var t = water[rng.Next(water.Count)];
                        if ((t - flock).sqrMagnitude > 36) t = flock;
                        var at = w.ToWorld(t.x + 0.2f + 0.6f * (float)rng.NextDouble(), t.y + 0.2f + 0.6f * (float)rng.NextDouble());
                        Bird(parent, kit, i == 0 ? "Duck" : "MallardDuck", at, true, t.x * 31 + t.y * 17 + i, rng);
                    }
                    break;
                }
                default:
                    if (Spot() is { } d) PlaceAnimal(parent, "deer", d.x, d.y, rng, roam: 1.5f, roamSpeed: 0.5f);
                    break;
            }
        }

        /// The herb witch's ways about her bog (HerbGatherer): places to pick at, where there is
        /// water or reeds beside the ground, within a dozen tiles of her place in her own region;
        /// the ways there and back around anything that blocks (her camp included).
        void HerbWays(Transform person, Animator animator, Npc n, Vector3 at, Quaternion offset)
        {
            var w = World;
            const int Reach = 11;
            var home = n.Tile;
            bool Ok(int x, int y) => w.InBounds(x, y) && Mathf.Abs(x - home.x) <= Reach && Mathf.Abs(y - home.y) <= Reach &&
                                     w.RegionAt(x, y) == n.Region && w.IsWalkable(x, y) &&
                                     w.MaterialAt(x, y).Name is not ("water" or "door");
            bool Wet(int x, int y) => w.InBounds(x, y) && w.MaterialAt(x, y).Name is "water" or "reeds";

            Vector2Int? start = null;
            for (int k = 0; k < 4 && start == null; k++)
                if (Ok(home.x + (k & 1), home.y + (k >> 1))) start = new Vector2Int(home.x + (k & 1), home.y + (k >> 1));
            if (start == null) return;

            // the ground she can get to, steps from her place
            Dictionary<Vector2Int, Vector2Int> Flood(Vector2Int from)
            {
                var prev = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
                var q = new Queue<Vector2Int>();
                q.Enqueue(from);
                while (q.Count > 0)
                {
                    var c = q.Dequeue();
                    foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                    {
                        var m = c + d;
                        if (prev.ContainsKey(m) || !Ok(m.x, m.y)) continue;
                        prev[m] = c;
                        q.Enqueue(m);
                    }
                }
                return prev;
            }
            var reach = Flood(start.Value);

            // places to pick at: by water or reeds, away from her fire, a few tiles apart
            var rng = new System.Random(home.x * 7 + home.y * 13 + w.Seed);
            var candidates = new List<Vector2Int>();
            foreach (var t in reach.Keys)
            {
                if (w.MaterialAt(t.x, t.y).Name == "boards" || (t - start.Value).sqrMagnitude < 16) continue;
                bool wet = false;
                for (int dy = -1; dy <= 1 && !wet; dy++)
                for (int dx = -1; dx <= 1 && !wet; dx++)
                    if ((dx != 0 || dy != 0) && Wet(t.x + dx, t.y + dy) || dx == 0 && dy == 0 && Wet(t.x, t.y)) wet = true;
                if (wet) candidates.Add(t);
            }
            for (int i = candidates.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (candidates[i], candidates[j]) = (candidates[j], candidates[i]); }
            var picks = new List<Vector2Int>();
            foreach (var c in candidates)
            {
                if (picks.Count >= 10) break;
                if (picks.TrueForAll(p => (p - c).sqrMagnitude >= 9)) picks.Add(c);
            }
            if (picks.Count == 0) return;

            Vector3 Point(Vector2 t) => w.ToWorld(t.x, t.y, Footing(t.x, t.y));
            bool Clear(Vector2 a, Vector2 b)
            {
                int steps = Mathf.CeilToInt(Vector2.Distance(a, b) * 4f);
                for (int i = 1; i < steps; i++)
                {
                    var p = Vector2.Lerp(a, b, i / (float)steps);
                    if (!Ok(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y))) return false;
                }
                return true;
            }
            // the tile way from where she is to a tile, straightened where nothing is in between
            List<Vector3> WayTo(Vector2Int goal, Vector3? end)
            {
                var now = w.ToTile(person.position);
                if (!Ok(now.x, now.y)) now = start.Value;
                var prev = Flood(now);
                if (!prev.ContainsKey(goal)) return null;
                var tiles = new List<Vector2>();
                for (var c = goal; ; c = prev[c])
                {
                    tiles.Add(new Vector2(c.x + 0.5f, c.y + 0.5f));
                    if (c == now) break;
                }
                tiles.Reverse();
                var points = new List<Vector3>();
                int a = 0;
                while (a < tiles.Count - 1)
                {
                    int b = tiles.Count - 1;
                    while (b > a + 1 && !Clear(tiles[a], tiles[b])) b--;
                    // a few points along a long straight, so she keeps to the ground's height
                    int bits = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(tiles[a], tiles[b])));
                    for (int i = 1; i <= bits; i++) points.Add(Point(Vector2.Lerp(tiles[a], tiles[b], i / (float)bits)));
                    a = b;
                }
                if (end.HasValue) points.Add(end.Value);
                return points;
            }
            Vector3 WetBeside(int k)
            {
                var t = picks[k];
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx != 0 || dy != 0) && Wet(t.x + dx, t.y + dy)) return Point(new Vector2(t.x + dx + 0.5f, t.y + dy + 0.5f));
                return Point(new Vector2(t.x + 0.5f, t.y + 1.5f));
            }

            Vector3? camp = null;
            foreach (var p in w.Props)
                if (p.kind == "herb camp" && Mathf.Abs(p.x - home.x) <= 6 && Mathf.Abs(p.y - home.y) <= 6)
                    camp = w.ToWorld(p.x + p.w / 2f, p.y + p.h / 2f);
            person.gameObject.AddComponent<HerbGatherer>().Begin(animator, at, camp, picks.Count,
                k => k < 0 ? WayTo(start.Value, at) : WayTo(picks[k], null), WetBeside, home.x * 31 + home.y, offset);
        }
    }
}
