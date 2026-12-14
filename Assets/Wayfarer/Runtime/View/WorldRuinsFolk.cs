using UnityEngine;

namespace Wayfarer.View
{
    /// Who lives in the ruins now (worldgen/ruins.py, `groups` in ruins.json): the Church guard's
    /// tent and fire by the sealed spring, the scholar's table under an old wall, the treasure
    /// hunters' pits; and cobwebs in the corners of the old walls. Only for the eye: where each
    /// stands, and that it blocks the way, comes from the world file.
    public sealed partial class WorldView
    {
        static readonly string[] RuinFolkKinds = { "guard tent", "campfire", "scholar table", "dig pit" };

        bool RuinFolkProp(Transform parent, Wayfarer.World.PropJson prop, Vector3 at, Vector3 look, int seed)
        {
            if (System.Array.IndexOf(RuinFolkKinds, prop.kind) < 0) return false;
            var holder = new GameObject(prop.kind).transform;
            holder.SetParent(parent, false);
            holder.position = at;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var turn = Quaternion.LookRotation(look);
            var kit = VillageKit.Load();

            void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)   // both sides
            {
                var uv = m.UV(col);
                int i = p.v.Count;
                p.v.Add(turn * a); p.v.Add(turn * b); p.v.Add(turn * c);
                p.v.Add(turn * a); p.v.Add(turn * b); p.v.Add(turn * c);
                for (int k = 0; k < 6; k++) p.uv.Add(uv);
                p.t.AddRange(new[] { i, i + 1, i + 2, i + 3, i + 5, i + 4 });
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col) { Tri(a, b, c, col); Tri(a, c, d, col); }
            void Box(Vector3 c, Vector3 half, Vector3 euler, Color col) => m.Box(p, turn * c, half, turn * Quaternion.Euler(euler), col);
            Transform Piece(string model, Vector3 local, Vector3 euler, float size)
            {
                var src = kit != null ? kit.Get(model) : null;
                if (src == null) return null;
                var t = Instantiate(src, holder, false).transform;
                Battle.HeldItems.Tint(t.gameObject);
                t.localRotation = turn * Quaternion.Euler(euler) * src.transform.localRotation;   // the kit's own turn (its files lie Z-up) kept
                var b = MeshBounds(t);
                t.localScale *= size / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.y, b.size.z));   // the kit's pieces come scaled (x100): keep that
                t.position = holder.position + turn * local;
                b = MeshBounds(t);
                t.position += Vector3.up * (holder.position.y + local.y - b.min.y);
                return t;
            }
            void Glow(Vector3 local, Color col, float range, float intensity)
            {
                var go = new GameObject("Light");
                go.transform.SetParent(holder, false);
                go.transform.localPosition = turn * local;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = col;
                l.range = range;
                l.shadows = LightShadows.None;
                go.AddComponent<Flicker>().intensity = intensity;
            }
            var wood = new Color(0.36f, 0.26f, 0.17f);
            var earth = new Color(0.5f, 0.4f, 0.28f);

            switch (prop.kind)
            {
                case "guard tent":
                {
                    // a canvas ridge tent, its door to the front (the way it faces), one flap tied back;
                    // a bedroll inside, a chest beside, the Church's pennant on a pole at the corner
                    var canvas = new Color(0.52f, 0.47f, 0.37f);   // weathered, smoke-stained
                    float L = 1.35f, D = 0.95f, H = 1.05f;
                    var shade = canvas * 0.82f;
                    shade.a = 1f;
                    Quad(new(-L, 0f, D), new(L, 0f, D), new(L, H, 0f), new(-L, H, 0f), canvas);        // front slope
                    Quad(new(-L, 0f, -D), new(-L, H, 0f), new(L, H, 0f), new(L, 0f, -D), shade);       // back slope
                    Tri(new(-L, 0f, -D), new(-L, 0f, D), new(-L, H, 0f), shade);                        // the closed end
                    var seam = canvas * 0.7f;
                    seam.a = 1f;
                    for (int k = -1; k <= 1; k += 2)   // the seams where the cloths are sewn, a patch, the hem
                    {
                        float x0 = k * L / 3f;
                        Quad(new(x0 - 0.02f, 0.005f, D + 0.005f), new(x0 + 0.02f, 0.005f, D + 0.005f), new(x0 + 0.02f, H + 0.005f, 0.005f), new(x0 - 0.02f, H + 0.005f, 0.005f), seam);
                    }
                    Quad(new(-L, 0.005f, D + 0.01f), new(L, 0.005f, D + 0.01f), new(L, 0.12f, D * 0.88f + 0.01f), new(-L, 0.12f, D * 0.88f + 0.01f), seam);
                    Quad(new(-0.75f, 0.42f, D * 0.6f + 0.012f), new(-0.4f, 0.42f, D * 0.6f + 0.012f), new(-0.4f, 0.72f, D * 0.31f + 0.012f), new(-0.75f, 0.72f, D * 0.31f + 0.012f), new Color(0.44f, 0.36f, 0.26f));
                    // the open end: the door is the dark gap, the flaps drawn back
                    Tri(new(L, 0f, -D), new(L, H, 0f), new(L, 0f, -D * 0.15f), canvas * 0.9f);
                    Tri(new(L, 0f, D), new(L + 0.35f, 0.05f, D + 0.2f), new(L, H * 0.75f, D * 0.2f), canvas * 0.95f);
                    Quad(new(-L + 0.02f, 0.01f, -D + 0.05f), new(-L + 0.02f, 0.01f, D - 0.05f), new(L - 0.02f, 0.01f, D - 0.05f), new(L - 0.02f, 0.01f, -D + 0.05f), new Color(0.16f, 0.13f, 0.1f));   // the floor in its shadow
                    m.Log(p, turn * new Vector3(-L - 0.12f, 0f, 0f), turn * new Vector3(-L - 0.05f, H + 0.15f, 0f), 0.03f, wood, wood);   // the poles
                    m.Log(p, turn * new Vector3(L + 0.05f, 0f, 0f), turn * new Vector3(L + 0.05f, H + 0.15f, 0f), 0.03f, wood, wood);
                    m.Log(p, turn * new Vector3(-L - 0.1f, H + 0.05f, 0f), turn * new Vector3(L + 0.1f, H + 0.05f, 0f), 0.025f, wood, wood);   // the ridge
                    // guy ropes as a ridge tent has them: from each pole's top out along the ridge to
                    // a peg, splayed in two; the canvas's bottom edge pegged straight to the ground
                    var rope = new Color(0.55f, 0.5f, 0.4f);
                    void Rope(Vector3 a, Vector3 b)
                    {
                        var dir = b - a;
                        Box((a + b) * 0.5f, new Vector3(0.008f, 0.008f, dir.magnitude * 0.5f), Quaternion.LookRotation(dir).eulerAngles, rope);
                        Box(b + Vector3.up * 0.03f, new Vector3(0.02f, 0.045f, 0.02f), new Vector3(0f, 0f, 12f), wood);
                    }
                    for (int e = -1; e <= 1; e += 2)
                    {
                        var poleTop = new Vector3(e * (L + 0.08f), H + 0.1f, 0f);
                        Rope(poleTop, new Vector3(e * (L + 0.55f), 0f, 0.3f));   // short: the pegs stay on the ground cleared round the tent
                        Rope(poleTop, new Vector3(e * (L + 0.55f), 0f, -0.3f));
                    }
                    for (int s = -1; s <= 1; s += 2)
                        for (int k = 0; k < 4; k++)   // pegs along the hem
                        {
                            float x = -L + 0.2f + k * (2f * L - 0.4f) / 3f;
                            Box(new Vector3(x, 0.03f, s * (D + 0.04f)), new Vector3(0.018f, 0.04f, 0.018f), Vector3.zero, wood);
                        }
                    m.Log(p, turn * new Vector3(-0.9f, 0.09f, -0.2f), turn * new Vector3(0.4f, 0.09f, -0.2f), 0.09f, new Color(0.38f, 0.3f, 0.24f), new Color(0.5f, 0.42f, 0.32f));   // the bedroll
                    Piece("Crate_Wooden", new Vector3(-0.5f, 0f, -D - 0.35f), new Vector3(0f, 12f, 0f), 0.5f);   // behind it, clear of the ropes
                    // the pennant: deep blue with a silver ring and star, as on the seal
                    var pole = new Vector3(L + 0.4f, 0f, -D - 0.1f);
                    m.Log(p, turn * pole, turn * (pole + Vector3.up * 2.3f), 0.025f, wood, wood);
                    var blue = new Color(0.2f, 0.26f, 0.42f);
                    var silver = new Color(0.78f, 0.8f, 0.84f);
                    var f0 = pole + Vector3.up * 2.25f;
                    Tri(f0, f0 + new Vector3(0f, -0.55f, 0f), f0 + new Vector3(-0.75f, -0.32f, 0.08f), blue);
                    Tri(f0 + new Vector3(-0.12f, -0.17f, 0.012f), f0 + new Vector3(-0.12f, -0.33f, 0.012f), f0 + new Vector3(-0.3f, -0.25f, 0.03f), silver);
                    break;
                }
                case "campfire":
                {
                    // a ring of stones, crossed logs, low flames, a log to sit on; the fire lights the night
                    for (int k = 0; k < 7; k++)
                    {
                        var c = Quaternion.Euler(0f, k * 51f + R() * 15f, 0f) * new Vector3(0f, 0.04f, 0.32f);
                        Box(c, new Vector3(0.08f, 0.05f, 0.07f), new Vector3(R() * 20f, R() * 90f, R() * 20f), new Color(0.34f, 0.33f, 0.31f) * (0.85f + R() * 0.2f));
                    }
                    Box(new Vector3(0f, 0.01f, 0f), new Vector3(0.24f, 0.01f, 0.24f), new Vector3(0f, 45f, 0f), new Color(0.12f, 0.1f, 0.09f));   // ash
                    for (int k = 0; k < 4; k++)
                    {
                        var dir = Quaternion.Euler(0f, k * 45f + R() * 10f, 0f) * Vector3.forward * 0.22f;
                        m.Log(p, turn * (-dir + Vector3.up * 0.04f), turn * (dir + Vector3.up * 0.07f), 0.035f, wood, new Color(0.2f, 0.12f, 0.08f));
                    }
                    for (int k = 0; k < 6; k++)
                        Box(new Vector3((R() - 0.5f) * 0.14f, 0.12f + R() * 0.06f, (R() - 0.5f) * 0.14f), new Vector3(0.03f, 0.07f + R() * 0.05f, 0.03f),
                            new Vector3(0f, R() * 90f, 0f), Color.Lerp(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.85f, 0.3f), R()));
                    // a log to sit on: thick, crooked, the stump of a bough, bark with the cut ends pale
                    {
                        var bark = new Color(0.3f, 0.23f, 0.16f);
                        var cut = new Color(0.62f, 0.5f, 0.34f);
                        var a = new Vector3(-0.7f, 0.17f, -0.62f);
                        var b = new Vector3(0.75f, 0.15f, -0.8f);
                        var bend = (a + b) * 0.5f;
                        m.Log(p, turn * a, turn * b, 0.16f, bark, cut);
                        m.Log(p, turn * (bend + new Vector3(0.22f, -0.03f, -0.08f)), turn * (bend + new Vector3(0.36f, -0.06f, -0.38f)), 0.05f, bark, cut);   // a bough's stump, out at the back (away from the fire), so one can sit
                        for (int k = 0; k < 6; k++)   // ridges of bark
                        {
                            var ridge = Vector3.Lerp(a, b, 0.1f + 0.8f * R()) + Vector3.up * 0.15f;
                            Box(ridge, new Vector3(0.12f, 0.02f, 0.03f), new Vector3(0f, Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg + 90f, R() * 20f), bark * 0.8f);
                        }
                    }
                    Piece("Bag", new Vector3(0.5f, 0f, 0.35f), new Vector3(0f, R() * 360f, 0f), 0.4f);   // his bag of food
                    Glow(new Vector3(0f, 0.5f, 0f), new Color(1f, 0.6f, 0.28f), 5f, 1.3f);
                    break;
                }
                case "scholar table":
                {
                    // his table under the wall: scrolls open and rolled, a stack of books, a book on its
                    // stand, a candle; a stool; a torch stuck in the ground to read by at night
                    var table = Piece("Table_Large", Vector3.zero, Vector3.zero, 1.7f);
                    float top = table != null ? MeshBounds(table).max.y - holder.position.y : 0.75f;
                    Piece("Scroll_2", new Vector3(-0.25f, top, 0.05f), new Vector3(0f, 80f, 0f), 0.5f);
                    Piece("Scroll_1", new Vector3(0.15f, top, -0.15f), new Vector3(0f, 20f, 0f), 0.4f);
                    Piece("Book_Stack_1", new Vector3(0.6f, top, 0.1f), new Vector3(0f, -15f, 0f), 0.35f);
                    Piece("BookStand", new Vector3(-0.6f, top, -0.05f), new Vector3(0f, 180f + (R() - 0.5f) * 20f, 0f), 0.35f);
                    Piece("CandleStick", new Vector3(0.35f, top, 0.25f), Vector3.zero, 0.22f);
                    Piece("Stool", new Vector3(0.1f, 0f, 0.6f), new Vector3(0f, R() * 40f, 0f), 0.45f);
                    Piece("Scroll_1", new Vector3(-0.85f, 0.02f, -0.45f), new Vector3(0f, 60f, 0f), 0.4f);   // one dropped, lying on the ground
                    // the torch: a pole stuck in the ground, its head wrapped in tarred rags, burning
                    {
                        var foot = new Vector3(1.15f, -0.1f, 0.3f);
                        var head = foot + new Vector3(0.08f, 1.45f, 0.04f);
                        m.Log(p, turn * foot, turn * head, 0.025f, wood, wood);
                        m.Log(p, turn * (head - new Vector3(0.016f, 0.22f, 0.008f)), turn * (head + new Vector3(0.004f, 0.02f, 0.002f)), 0.05f, new Color(0.2f, 0.16f, 0.12f), new Color(0.12f, 0.1f, 0.08f));
                        for (int k = 0; k < 5; k++)
                            Box(head + new Vector3((R() - 0.5f) * 0.06f, 0.08f + R() * 0.06f, (R() - 0.5f) * 0.06f), new Vector3(0.022f, 0.06f + R() * 0.04f, 0.022f),
                                new Vector3(0f, R() * 90f, 0f), Color.Lerp(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.85f, 0.3f), R()));
                    }
                    Glow(new Vector3(1.15f, 1.35f, 0.3f), new Color(1f, 0.66f, 0.32f), 4.5f, 1.1f);
                    Glow(new Vector3(0.35f, top + 0.35f, 0.25f), new Color(1f, 0.75f, 0.45f), 1.8f, 0.5f);
                    break;
                }
                case "dig pit":
                {
                    // a hole dug through the old floor: dark in the middle, its earth walls sloping, the
                    // spoil heaped beside it; a pick stuck in the heap, broken pots dug up
                    // the footprint is 3 x 2 tiles, its long side across the way it faces (local x)
                    // each its own: the hole's size, how long, its ragged edge; earth shading down into
                    // it in soft steps (no rings like a target); one heap or two, of its own shape
                    var hole = new Vector3(-0.35f + (R() - 0.5f) * 0.2f, 0f, (R() - 0.5f) * 0.2f);
                    float hx = 0.5f + R() * 0.25f, hz = 0.4f + R() * 0.2f, tilt = R() * 360f;
                    const int n = 14;
                    var edge = new float[n];
                    for (int k = 0; k < n; k++) edge[k] = 0.82f + 0.36f * R();
                    Vector3 Rim(int k, float s, float y)
                    {
                        float a = k * Mathf.PI * 2f / n + tilt * Mathf.Deg2Rad;
                        float e = Mathf.Lerp(1f, edge[k % n], Mathf.Clamp01(s));   // ragged at the top, rounder below
                        return hole + new Vector3(Mathf.Cos(a) * hx * s * e, y, Mathf.Sin(a) * hz * s * e);
                    }
                    float[] steps = { 1.3f, 1.05f, 0.85f, 0.65f, 0.45f, 0.25f };
                    float[] ys = { 0.035f, 0.06f, 0.045f, 0.035f, 0.03f, 0.025f };
                    float[] shades = { 1.0f, 0.92f, 0.78f, 0.64f, 0.52f, 0.44f };
                    for (int k = 0; k < n; k++)
                    {
                        for (int r = 0; r + 1 < steps.Length; r++)
                            Quad(Rim(k, steps[r], ys[r]), Rim(k + 1, steps[r], ys[r]), Rim(k + 1, steps[r + 1], ys[r + 1]), Rim(k, steps[r + 1], ys[r + 1]),
                                 earth * Mathf.Lerp(shades[r], shades[r + 1], 0.5f) * (0.96f + 0.08f * edge[k]));
                        Tri(Rim(k, steps[^1], ys[^1]), Rim(k + 1, steps[^1], ys[^1]), hole + Vector3.up * 0.02f, earth * 0.4f);
                    }
                    var heap = new Vector3(0.75f + (R() - 0.5f) * 0.2f, 0f, (R() - 0.5f) * 0.3f);
                    m.Mound(p, turn * heap, 0.38f + R() * 0.18f, 0.25f + R() * 0.2f, earth * (0.95f + 0.1f * R()), rng);
                    if (R() < 0.6f) m.Mound(p, turn * (heap + new Vector3(-0.1f, 0f, R() < 0.5f ? 0.35f : -0.35f)), 0.22f + R() * 0.12f, 0.12f + R() * 0.1f, earth * 0.92f, rng);
                    int lumps = 2 + rng.Next(5);
                    for (int k = 0; k < lumps; k++)   // lumps of old floor dug out
                        Box(heap + new Vector3((R() - 0.5f) * 0.7f, 0.06f + R() * 0.12f, (R() - 0.5f) * 0.7f), new Vector3(0.08f, 0.04f, 0.06f),
                            new Vector3(R() * 40f, R() * 180f, R() * 40f), Palette().Wall * (0.85f + 0.2f * R()));
                    // left lying on the ground by it: the pick, or a bucket, or a bag
                    float pick = R();
                    var by = new Vector3(0.25f + R() * 0.3f, 0f, R() < 0.5f ? 0.72f : -0.72f);
                    if (pick < 0.5f) Piece("Pickaxe_Bronze", by + Vector3.down * 0.1f, new Vector3(0f, R() * 360f, 145f), 0.7f);   // its head driven into the ground, the handle up askew
                    else if (pick < 0.75f) Piece("Bucket_Wooden_1", by, new Vector3(0f, R() * 360f, 0f), 0.35f);
                    else Piece("Bag", by, new Vector3(0f, R() * 360f, 0f), 0.4f);
                    if (R() < 0.6f) Piece("Vase_Rubble_Medium", new Vector3(-0.2f, 0f, 0.75f), new Vector3(0f, R() * 360f, 0f), 0.35f);
                    else Piece("Chain_Coil", new Vector3(-0.3f, 0f, 0.7f), new Vector3(0f, R() * 360f, 0f), 0.3f);
                    break;
                }
            }
            Finish(m, p, holder, prop.kind);
            return true;
        }

        /// A piece's bounds in the world from its meshes (renderers under a hidden parent report none).
        static Bounds MeshBounds(Transform t)
        {
            Bounds? all = null;
            foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                var mb = f.sharedMesh.bounds;
                var m = f.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var c = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (all == null) all = new Bounds(c, Vector3.zero);
                    else { var a = all.Value; a.Encapsulate(c); all = a; }
                }
            }
            return all ?? new Bounds(t.position, Vector3.zero);
        }

        /// Cobwebs in the corners of the ruins' old walls: in a corner a walkable tile makes with
        /// walls on its north and on its east or west side (the camera looks from the south, so
        /// they hang against the wall behind), one corner in a few.
        readonly System.Collections.Generic.List<Vector2Int> webCorners = new();

        /// Spiders in the ruins: by some of the webbed corners, a few to a ruin, keeping apart;
        /// they sit still most of the time and now and then creep about a little.
        void RuinSpiders(Transform parent)
        {
            var w = World;
            if (people == null || people.For("spider") == null) return;
            var taken = new System.Collections.Generic.List<Vector2Int>();
            foreach (var region in w.Regions)
            {
                if (region.Biome != "ruins") continue;
                var rng = new System.Random(w.Seed * 31 + region.Id * 7);
                int placed = 0;
                foreach (var c in webCorners)
                {
                    if (placed >= 3 || w.RegionAt(c.x, c.y) != region.Id) continue;
                    if (taken.Exists(t => (t - c).sqrMagnitude < 25)) continue;
                    taken.Add(c);
                    PlaceAnimal(parent, "spider", c.x, c.y, rng, roam: 1.5f, roamSpeed: 0.35f);
                    placed++;
                }
            }
        }

        void RuinWebs(Transform parent)
        {
            webCorners.Clear();
            var w = World;
            int wall = w.MaterialId("stone wall");
            if (wall < 0) return;
            var silk = new Color(0.72f, 0.72f, 0.7f);
            Transform webs = null;
            bool Wall(int x, int y) => w.InBounds(x, y) && w.Tiles[w.Index(x, y)] == wall;
            for (int y = 1; y < w.Height - 1; y++)
            for (int x = 1; x < w.Width - 1; x++)
            {
                if (!w.IsWalkable(x, y) || !Wall(x, y - 1)) continue;
                int side = Wall(x - 1, y) ? -1 : Wall(x + 1, y) ? 1 : 0;
                float chance = Hash01(x * 3 + 7, y * 5 + 1);
                if (side == 0)   // along a plain wall: now and then a web from its top down to the ground before it
                {
                    if (chance > 0.35f) continue;
                    side = Hash01(x + 11, y) < 0.5f ? -1 : 1;
                }
                else if (chance > 0.8f) continue;
                webCorners.Add(new Vector2Int(x, y));
                if (webs == null)
                {
                    webs = new GameObject("Cobwebs").transform;
                    webs.SetParent(parent, false);
                }
                var rng = new System.Random(x * 7919 + y * 31);
                float R() => (float)rng.NextDouble();
                float cx = side < 0 ? x : x + 1f, cy = y;
                var corner = w.ToWorld(cx, cy, 0f);
                if (PropMesher.Fallen.Exists(f => new Vector2(f.x - corner.x, f.z - corner.z).sqrMagnitude < 0.9f * 0.9f)) continue;   // a fallen block lies there
                float foot = Footing(x + 0.5f, y + 0.5f);
                var holder = new GameObject("Cobweb").transform;
                holder.SetParent(webs, false);
                holder.position = w.ToWorld(cx, cy, foot);
                var m = new SwampMeshes();
                var p = m.For(-1);
                // a web low in the corner where the two walls meet: from up the corner down to the
                // foot of each wall, a fan of threads with rings round its middle; a little inside
                // the corner, so it hangs on the stones rather than in the air
                var inward = new Vector3(-side * 0.04f, 0f, -0.04f);
                var along = new Vector3(-side, 0f, 0f) * (0.5f + R() * 0.25f);
                var down = new Vector3(0f, 0f, -1f) * (0.45f + R() * 0.25f);
                var top = inward + Vector3.up * (0.45f + R() * 0.2f);
                var a1 = inward + along + Vector3.up * (0.03f + R() * 0.3f);   // caught higher or lower on the stones
                var a2 = inward + down + Vector3.up * (0.03f + R() * 0.12f);
                // spun by eye, not by rule: the hub off the middle, the frame threads at their own
                // places, the spokes of their own number, the spiral loose and broken here and there
                var outline = new System.Collections.Generic.List<Vector3>();
                Vector3 Jit(float r) => new((R() - 0.5f) * r, (R() - 0.5f) * r, (R() - 0.5f) * r);
                int n1 = 2 + rng.Next(3), n2 = 2 + rng.Next(3), n3 = 1 + rng.Next(3);
                for (int k = 0; k <= n1; k++) outline.Add(Vector3.Lerp(top, a1, k / (float)n1) + (k > 0 && k < n1 ? Jit(0.08f) : Vector3.zero));
                for (int k = 1; k <= n2; k++) outline.Add(Vector3.Lerp(a1, a2, k / (float)n2) + Vector3.up * (0.03f + 0.06f * R()) * Mathf.Sin(k / (float)n2 * Mathf.PI) + Jit(0.06f));
                for (int k = 1; k <= n3; k++) outline.Add(Vector3.Lerp(a2, top, k / (n3 + 1f)) + Jit(0.08f));
                float hx = 0.28f + 0.2f * R(), hy = 0.28f + 0.2f * R();
                var hub = top + (a1 - top) * hx + (a2 - top) * hy + Vector3.down * (0.01f + 0.03f * R());
                void Thread(Vector3 a, Vector3 b)
                {
                    var d = b - a;
                    if (d.sqrMagnitude < 1e-4f) return;
                    m.Box(p, (a + b) * 0.5f, new Vector3(0.0025f, 0.0025f, d.magnitude * 0.5f), Quaternion.LookRotation(d), silk);
                }
                for (int k = 0; k < outline.Count; k++)
                {
                    Thread(outline[k], outline[(k + 1) % outline.Count]);
                    if (R() < 0.9f) Thread(hub, outline[k]);   // now and then a spoke missing
                }
                // the spiral: each turn a little further out, its points off true, a gap or two
                int turns = 5 + rng.Next(4);
                var prev = Vector3.Lerp(hub, outline[0], 0.15f);
                for (int t = 0; t < turns * outline.Count; t++)
                {
                    int k = (t + 1) % outline.Count;
                    float f = 0.12f + 0.82f * (t + 1) / (turns * (float)outline.Count) + (R() - 0.5f) * 0.05f;
                    var next = Vector3.Lerp(hub, outline[k], Mathf.Clamp(f, 0.1f, 0.95f)) + Vector3.down * 0.01f * R();
                    if (R() > 0.08f) Thread(prev, next);
                    prev = next;
                }
                Finish(m, p, holder, "Cobweb");
            }
        }

        /// The ruins' old paving: where the floor is bare, flagstones a tile or half a tile across,
        /// each its own shade and a little tilted, the joints between them showing the earth; in
        /// patches the paving is gone (the earth with pebbles in it), and here and there a slab is
        /// missing or cracked.
        void RuinFloor(Transform parent)
        {
            var w = World;
            int floor = w.MaterialId("floor");
            if (floor < 0) return;
            var stone = Palette().Wall;
            foreach (var region in w.Regions)
            {
                if (region.Biome != "ruins") continue;
                var holder = new GameObject("Paving").transform;
                holder.SetParent(parent, false);
                holder.position = w.ToWorld(region.Center.x + 0.5f, region.Center.y + 0.5f, 0f);
                var m = new SwampMeshes();
                var p = m.For(-1);
                var origin = holder.position;
                // the camp's ground is trodden earth: no paving round the tent and the fire
                var camps = new System.Collections.Generic.List<RectInt>();
                foreach (var c in w.Props)
                    if (c.kind is "guard tent" or "campfire") camps.Add(new RectInt(c.x - 2, c.y - 2, c.w + 4, c.h + 4));
                bool InCamp(int x, int y) { foreach (var r in camps) if (r.Contains(new Vector2Int(x, y))) return true; return false; }
                // an old flagstone: an irregular slab, worn round, a little sunk and tilted, its edge
                // showing (a skirt down into the ground) so it reads as a stone, not paint
                void Flag(float cx, float cy, float radius, Color col, System.Random rng, bool skirt = true)
                {
                    float R() => (float)rng.NextDouble();
                    int n = 6 + rng.Next(3);
                    float turnA = R() * Mathf.PI * 2f, stretch = 0.75f + R() * 0.45f;
                    float baseY = Footing(cx, cy) + (skirt ? 0.035f + R() * 0.02f : 0.012f + R() * 0.006f);
                    float tx = skirt ? (R() - 0.5f) * 0.05f : 0f, ty = skirt ? (R() - 0.5f) * 0.05f : 0f;
                    Vector3 V(float x, float y, float dy) => w.ToWorld(x, y, baseY + (x - cx) * tx + (y - cy) * ty + dy) - origin;
                    var top = m.UV(col);
                    var side = m.UV(col * 0.62f);
                    var rim = new Vector2[n];
                    for (int k = 0; k < n; k++)
                    {
                        float a = turnA + (k + (R() - 0.5f) * 0.5f) / n * Mathf.PI * 2f;
                        float r = radius * (0.72f + 0.28f * R());
                        rim[k] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r * stretch);
                    }
                    int c0 = p.v.Count;
                    p.v.Add(V(cx, cy, 0f)); p.uv.Add(top);
                    for (int k = 0; k < n; k++) { p.v.Add(V(rim[k].x, rim[k].y, 0f)); p.uv.Add(top); }
                    for (int k = 0; k < n; k++) p.t.AddRange(new[] { c0, c0 + 1 + k, c0 + 1 + (k + 1) % n });
                    for (int k = 0; k < n && skirt; k++)   // the skirt
                    {
                        var e0 = rim[k]; var e1 = rim[(k + 1) % n];
                        int i = p.v.Count;
                        p.v.Add(V(e0.x, e0.y, 0f)); p.v.Add(V(e1.x, e1.y, 0f));
                        p.v.Add(V(e1.x, e1.y, -0.08f)); p.v.Add(V(e0.x, e0.y, -0.08f));
                        for (int q = 0; q < 4; q++) p.uv.Add(side);
                        p.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                    }
                }
                for (int y = region.Center.y - 90; y <= region.Center.y + 90; y++)
                for (int x = region.Center.x - 90; x <= region.Center.x + 90; x++)
                {
                    if (!w.InBounds(x, y) || w.RegionAt(x, y) != region.Id || w.Tiles[w.Index(x, y)] != floor) continue;
                    var rng = new System.Random(x * 7919 + y * 104729 + w.Seed);
                    float R() => (float)rng.NextDouble();
                    // pebbles everywhere on the bare ground
                    int n = rng.Next(3);
                    for (int k = 0; k < n; k++)
                    {
                        float px = x + R(), py = y + R(), s = 0.015f + R() * 0.025f;
                        m.Box(p, w.ToWorld(px, py, Footing(px, py) + s * 0.2f) - origin, new Vector3(s, s * 0.5f, s * 0.8f),
                              Quaternion.Euler(R() * 30f, R() * 180f, R() * 30f), stone * (0.75f + 0.25f * R()));
                    }
                    if (InCamp(x, y)) continue;   // the camp on the bare ground, no flagstones under the pegs
                    // what is left of the old paving: big worn flagstones in patches, fewer at the
                    // patches' edges, the earth between them
                    float paved = Mathf.PerlinNoise(x * 0.11f + 17.3f, y * 0.11f + 5.9f);
                    float keep = Mathf.InverseLerp(0.42f, 0.68f, paved);
                    if (R() > keep * 0.9f) continue;
                    var col = Color.Lerp(stone, new Color(0.6f, 0.56f, 0.5f), 0.3f + 0.3f * R()) * (0.86f + 0.12f * R());   // darker than the dust round them
                    col.a = 1f;
                    Flag(x + 0.5f + (R() - 0.5f) * 0.3f, y + 0.5f + (R() - 0.5f) * 0.3f, 0.42f + R() * 0.16f, col, rng);
                    if (R() < 0.3f)   // a small broken piece beside
                        Flag(x + R(), y + R(), 0.14f + R() * 0.08f, col * 0.95f, rng);
                }
                Finish(m, p, holder, "Paving");
            }
        }
    }
}
