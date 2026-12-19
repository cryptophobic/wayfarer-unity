using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.View
{
    /// Life on the lakes, each with a face of its own: the fisherman's lake is a place of work
    /// (boats out on it, stakes with a net, gulping fish), the pond next nearest to the village a
    /// quiet one, grown over (lilies, duckweed, reeds, geese, a heron), the rest in between. On the
    /// banks the world file's willows and on the big lakes its piers. The boats, birds and plants
    /// keep to the water, where no one walks: only for the eye, placed by rule, not by coordinates.
    public sealed partial class WorldView
    {
        [Header("Озёра")]
        [Tooltip("Жизнь на озёрах: лодки, птицы, кувшинки, ряска, круги от рыбы.")]
        [SerializeField] bool lakeLife = true;

        static readonly string[] LakeKinds = { "pier", "willow", "field meal", "bee table", "stool", "spare skeps" };

        /// What the world file puts on the banks (and at the workers' meal, by the hives).
        bool LakeProp(Transform parent, Wayfarer.World.PropJson prop, Vector3 at, Vector3 look, int seed)
        {
            if (System.Array.IndexOf(LakeKinds, prop.kind) < 0) return false;
            if (prop.kind == "willow") { Willow(parent, at, look, seed); return true; }
            var holder = new GameObject(prop.kind).transform;
            holder.SetParent(parent, false);
            holder.position = at;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var turn = Quaternion.LookRotation(look);
            switch (prop.kind)
            {
                case "pier": Pier(m, p, holder, prop, look, rng); break;
                case "field meal": FieldMeal(m, p, prop, R); break;
                case "spare skeps":
                    Skep(m, p, new Vector3(-0.42f, 0f, 0.05f), 1f, R);
                    Skep(m, p, new Vector3(0.18f, 0f, -0.08f), 0.92f, R);
                    // one on its side, its hollow showing
                    m.Log(p, new Vector3(0.62f, 0.17f, 0.12f), new Vector3(0.86f, 0.15f, 0.3f), 0.17f, new Color(0.74f, 0.6f, 0.34f), new Color(0.22f, 0.16f, 0.09f));
                    break;
                case "stool":
                {
                    var wood = new Color(0.46f, 0.34f, 0.22f);
                    m.Log(p, Vector3.up * 0.36f, Vector3.up * 0.41f, 0.19f, wood, wood * 1.25f);
                    for (int k = 0; k < 3; k++)
                    {
                        var o = Quaternion.Euler(0f, k * 120f + 20f, 0f) * Vector3.forward;
                        m.Log(p, o * 0.17f, o * 0.11f + Vector3.up * 0.37f, 0.022f, wood * 0.9f, wood);
                    }
                    break;
                }
                case "bee table":
                {
                    var wood = new Color(0.50f, 0.38f, 0.25f);
                    Vector3 P(float x, float y, float z) => turn * new Vector3(x, y, z);
                    for (int k = -1; k <= 1; k++)
                        m.Box(p, P(0f, 0.7f, k * 0.2f), new Vector3(0.75f, 0.022f, 0.094f), turn, wood * (1f + k * 0.06f));
                    foreach (float x in new[] { -0.62f, 0.62f })
                        foreach (float z in new[] { -0.22f, 0.22f })
                            m.Log(p, P(x * 1.06f, 0f, z * 1.1f), P(x, 0.69f, z), 0.028f, wood * 0.8f, wood);
                    // crocks of honey (one open, a spoon in it), a comb on a board, a knife, a cloth
                    var clay = new Color(0.62f, 0.38f, 0.24f);
                    var honey = new Color(0.90f, 0.58f, 0.12f);
                    foreach (var (x, z, open) in new[] { (-0.5f, 0.08f, true), (-0.28f, -0.1f, false) })
                    {
                        m.Egg(p, P(x, 0.81f, z), new Vector3(0.095f, 0.1f, 0.095f), clay * (open ? 1f : 0.85f));
                        m.Log(p, P(x, 0.88f, z), P(x, 0.925f, z), 0.062f, clay, open ? honey : new Color(0.83f, 0.77f, 0.62f));
                    }
                    m.Log(p, P(-0.5f, 0.9f, 0.08f), P(-0.42f, 1.04f, 0.12f), 0.011f, wood * 1.3f, wood);
                    m.Box(p, P(0.12f, 0.735f, 0.02f), new Vector3(0.17f, 0.012f, 0.12f), turn * Quaternion.Euler(0f, 8f, 0f), wood * 0.75f);
                    foreach (var (x, z) in new[] { (0.05f, 0.03f), (0.17f, -0.01f) })
                        m.Box(p, P(x, 0.765f, z), new Vector3(0.06f, 0.02f, 0.085f), turn * Quaternion.Euler(0f, 14f * x * 10f, 0f), honey * 0.95f);
                    m.Box(p, P(0.36f, 0.727f, 0.1f), new Vector3(0.1f, 0.003f, 0.012f), turn * Quaternion.Euler(0f, 30f, 0f), new Color(0.66f, 0.68f, 0.7f));
                    m.Box(p, P(0.27f, 0.729f, 0.152f), new Vector3(0.045f, 0.009f, 0.013f), turn * Quaternion.Euler(0f, 30f, 0f), wood * 0.6f);
                    m.Box(p, P(0.6f, 0.73f, -0.02f), new Vector3(0.12f, 0.01f, 0.16f), turn * Quaternion.Euler(0f, -6f, 0f), new Color(0.85f, 0.81f, 0.7f));
                    m.Box(p, P(0.765f, 0.63f, -0.02f), new Vector3(0.006f, 0.1f, 0.15f), turn * Quaternion.Euler(0f, -6f, 0f), new Color(0.80f, 0.76f, 0.65f));
                    break;
                }
            }
            EmitModel(m, p, holder, prop.kind);
            return true;
        }

        /// A straw skep standing on the ground or a shelf.
        static void Skep(SwampMeshes m, Pieces p, Vector3 at, float k, System.Func<float> R)
        {
            var straw = new Color(0.78f, 0.63f, 0.36f);
            float y = 0f;
            for (int c = 0; c < 7; c++)
            {
                float f = c / 7f, r = (0.24f * Mathf.Sqrt(1f - f * f * 0.92f) + 0.015f) * k;
                var col = straw * ((c % 2 == 0 ? 1f : 0.88f) * (0.95f + 0.1f * R()));
                m.Log(p, at + Vector3.up * y, at + Vector3.up * (y + 0.062f * k), r, col, col);
                y += 0.057f * k;
            }
            m.Egg(p, at + Vector3.up * y, new Vector3(0.07f, 0.05f, 0.07f) * k, straw * 0.9f);
        }

        /// The field workers' dinner on a cloth in the grass: bread, cheese, onions, jugs of ale,
        /// bowls, the baskets it came in. (A fire was left out: hay all round.)
        static void FieldMeal(SwampMeshes m, Pieces p, Wayfarer.World.PropJson prop, System.Func<float> R)
        {
            float wx = prop.w * 0.5f - 0.35f, wz = prop.h * 0.5f - 0.25f;
            var linen = new Color(0.86f, 0.82f, 0.71f);
            var slant = Quaternion.Euler(0f, 5f, 0f);
            m.Box(p, Vector3.up * 0.03f, new Vector3(wx, 0.012f, wz), slant, linen);
            foreach (float e in new[] { -0.86f, -0.76f, 0.76f, 0.86f })   // woven stripes at its ends
                m.Box(p, Vector3.up * 0.0315f + slant * new Vector3(wx * e, 0f, 0f), new Vector3(0.022f, 0.012f, wz), slant, new Color(0.34f, 0.44f, 0.56f));
            Vector3 P(float x, float y, float z) => slant * new Vector3(x, y + 0.045f, z);
            var crust = new Color(0.66f, 0.41f, 0.19f);
            m.Egg(p, P(-0.25f, 0.06f, 0.12f), new Vector3(0.17f, 0.085f, 0.12f), crust);
            m.Egg(p, P(0.02f, 0.05f, 0.28f), new Vector3(0.13f, 0.07f, 0.12f), crust * 0.9f);
            m.Log(p, P(-0.2f, 0f, -0.22f), P(-0.2f, 0.07f, -0.22f), 0.12f, new Color(0.85f, 0.66f, 0.27f), new Color(0.95f, 0.83f, 0.5f));   // a cheese
            m.Box(p, P(0.0f, 0.03f, -0.24f), new Vector3(0.05f, 0.03f, 0.03f), Quaternion.Euler(0f, 40f, 0f), new Color(0.95f, 0.83f, 0.5f));
            foreach (var (x, z) in new[] { (0.2f, -0.12f), (0.28f, -0.2f), (0.31f, -0.08f) })   // onions
                m.Egg(p, P(x, 0.035f, z), new Vector3(0.038f, 0.036f, 0.038f), new Color(0.78f, 0.52f, 0.28f));
            foreach (var (x, z, s) in new[] { (0.48f, 0.2f, 1f), (0.66f, 0.06f, 0.85f) })   // jugs
            {
                var clay = new Color(0.58f, 0.35f, 0.23f) * (0.9f + 0.2f * R());
                m.Egg(p, P(x, 0.1f * s, z), new Vector3(0.085f, 0.11f, 0.085f) * s, clay);
                m.Log(p, P(x, 0.18f * s, z), P(x, 0.26f * s, z), 0.04f * s, clay, new Color(0.15f, 0.1f, 0.07f));
                m.Log(p, P(x + 0.04f * s, 0.24f * s, z), P(x + 0.1f * s, 0.13f * s, z), 0.012f, clay * 0.9f, clay);
            }
            foreach (var (x, z) in new[] { (-0.62f, 0.2f), (-0.66f, -0.18f), (0.45f, -0.28f) })   // wooden bowls
                m.Log(p, P(x, 0f, z), P(x, 0.05f, z), 0.075f, new Color(0.5f, 0.36f, 0.22f), new Color(0.36f, 0.25f, 0.15f));
            foreach (var (x, z, full) in new[] { (-wx - 0.3f, 0.35f, true), (wx + 0.3f, 0.2f, false) })   // the baskets it came in
            {
                var wicker = new Color(0.60f, 0.44f, 0.24f);
                for (int k = 0; k < 4; k++)
                    m.Log(p, new Vector3(x, k * 0.055f, z), new Vector3(x, k * 0.055f + 0.056f, z), 0.17f + k * 0.012f, wicker * (k % 2 == 0 ? 1f : 0.85f), new Color(0.80f, 0.69f, 0.42f));   // lined with straw
                Vector3? was = null;
                for (int k = 0; k <= 6; k++)   // the handle
                {
                    float a = Mathf.PI * k / 6f;
                    var q = new Vector3(x + Mathf.Cos(a) * 0.19f, 0.21f + Mathf.Sin(a) * 0.2f, z);
                    if (was is { } b) m.Log(p, b, q, 0.013f, wicker * 0.8f, wicker);
                    was = q;
                }
                if (!full)   // more loaves, onions and a cheese in a cloth, still to come
                {
                    m.Egg(p, new Vector3(x - 0.05f, 0.25f, z + 0.04f), new Vector3(0.085f, 0.06f, 0.13f), crust);
                    m.Egg(p, new Vector3(x + 0.08f, 0.25f, z - 0.02f), new Vector3(0.07f, 0.055f, 0.11f), crust * 0.88f);
                    m.Egg(p, new Vector3(x - 0.02f, 0.26f, z - 0.11f), new Vector3(0.05f, 0.048f, 0.05f), new Color(0.78f, 0.52f, 0.28f));
                    m.Box(p, new Vector3(x - 0.1f, 0.235f, z - 0.07f), new Vector3(0.07f, 0.008f, 0.09f), Quaternion.Euler(10f, -25f, 14f), linen);
                    continue;
                }
                foreach (var (ax, az) in new[] { (-0.06f, 0.03f), (0.06f, 0.05f), (0.01f, -0.07f) })
                    m.Egg(p, new Vector3(x + ax, 0.25f, z + az), Vector3.one * 0.055f, new Color(0.74f, 0.2f, 0.12f));
                m.Box(p, new Vector3(x + 0.1f, 0.225f, z - 0.05f), new Vector3(0.1f, 0.01f, 0.12f), Quaternion.Euler(8f, 20f, -12f), linen);
            }
        }

        /// A landing pier on its boards (laid by the world file): tall mooring posts down both
        /// sides with rope slung between them, a lantern at the outer end, the freight waiting.
        void Pier(SwampMeshes m, Pieces p, Transform holder, Wayfarer.World.PropJson prop, Vector3 look, System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            var w = World;
            float wide = Mathf.Max(2, prop.width), length = Mathf.Max(4, prop.length);
            bool along = prop.facing is "n" or "s";   // over the map's y
            float tw = along ? wide : length, th = along ? length : wide;
            holder.position = w.ToWorld(prop.x + tw / 2f, prop.y + th / 2f, Footing(prop.x + tw / 2f, prop.y + th / 2f));
            var side = Vector3.Cross(Vector3.up, look);
            Vector3 P(float s, float y, float f) => side * s + Vector3.up * y + look * f;
            float half = wide / 2f + 0.04f, end = length / 2f;
            var rope = new Color(0.66f, 0.55f, 0.37f);
            // edge beams along both sides: a solid, built thing, not a footpath over the water
            foreach (float s in new[] { -1f, 1f })
                m.Box(p, P(s * (half - 0.05f), 0.05f, 0f), new Vector3(0.07f, 0.045f, end), Quaternion.LookRotation(look), Wood[3]);
            m.Box(p, P(0f, 0.05f, end - 0.05f), new Vector3(half, 0.045f, 0.07f), Quaternion.LookRotation(look), Wood[3]);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3? last = null;
                int n = Mathf.RoundToInt(length / 2.2f);
                for (int k = 0; k <= n; k++)
                {
                    float f = Mathf.Lerp(-end + 0.2f, end - 0.12f, (float)k / n), tall = k == n ? 1.05f : 0.72f + R() * 0.1f;
                    var foot = P(s * half, -1.1f, f);
                    var top = P(s * (half + (R() - 0.5f) * 0.05f), tall, f + (R() - 0.5f) * 0.05f);
                    m.Log(p, foot, top, 0.085f, Wood[4], new Color(0.62f, 0.5f, 0.34f));
                    for (int c = 0; c < 2; c++)   // a turn of rope about its neck
                        m.Log(p, top - Vector3.up * (0.16f + c * 0.04f), top - Vector3.up * (0.125f + c * 0.04f), 0.102f, rope * (c == 0 ? 1f : 0.86f), rope);
                    var tie = top - Vector3.up * 0.15f;
                    if (last is { } a && !(s > 0f && k == n - 1))   // sagging from post to post; a gap where the boats are boarded
                    {
                        var prev = a;
                        for (int q = 1; q <= 6; q++)
                        {
                            float u = q / 6f;
                            var c = Vector3.Lerp(a, tie, u) - Vector3.up * 0.75f * u * (1f - u);
                            m.Log(p, prev, c, 0.017f, rope, rope);
                            prev = c;
                        }
                    }
                    last = tie;
                }
            }
            // the freight on one side near the end: crates, a barrel, a basket of fish, a coil of rope
            var kit = VillageKit.Load();
            void Piece(string name, float s, float f, float size, float yaw)
            {
                var src = kit != null ? kit.Get(name) : null;
                if (src == null) return;
                var t = Instantiate(src, holder, false).transform;
                Battle.HeldItems.Tint(t.gameObject);
                t.position = holder.position + P(s, 0f, f);
                t.rotation = Quaternion.Euler(0f, yaw, 0f) * t.rotation;
                var b = Bounds(t);
                float big = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (big > 1e-3f) t.localScale *= size / big;
                StandOn(t, holder.position.y + 0.035f);
            }
            float far = -(half - 0.5f);
            Piece("Crate_Wooden", far, end - 0.75f, 0.62f, 8f);
            Piece("Barrel", far - 0.05f, end - 1.6f, 0.78f, 30f);
            Piece("Crate_Wooden", far + 0.02f, end - 2.45f, 0.52f, -14f);
            var basket = P(far + 0.1f, 0.035f, end - 3.3f);
            m.Log(p, basket, basket + Vector3.up * 0.2f, 0.24f, new Color(0.56f, 0.41f, 0.23f), new Color(0.28f, 0.2f, 0.12f));
            for (int k = 0; k < 9; k++)
            {
                var d = Quaternion.Euler(0f, R() * 360f, 0f) * Vector3.forward;
                var c = basket + Vector3.up * (0.21f + 0.04f * R()) + d * 0.08f;
                var silver = Color.Lerp(new Color(0.55f, 0.6f, 0.62f), new Color(0.75f, 0.74f, 0.66f), R());
                m.Log(p, c - d * 0.12f, c + d * 0.1f, 0.026f, silver, silver * 0.8f);
                m.Box(p, c + d * 0.13f, new Vector3(0.03f, 0.004f, 0.03f), Quaternion.LookRotation(d) * Quaternion.Euler(0f, 45f, 0f), silver * 0.7f);
            }
            var coil = P(half - 0.45f, 0.04f, -end + 1.1f);
            for (int ring = 0; ring < 3; ring++)
                for (int k = 0; k < 12; k++)
                {
                    float a = Mathf.PI * 2f * k / 12f, b = Mathf.PI * 2f * (k + 1) / 12f, r = 0.2f - ring * 0.02f;
                    m.Log(p, coil + new Vector3(Mathf.Cos(a) * r, ring * 0.035f, Mathf.Sin(a) * r), coil + new Vector3(Mathf.Cos(b) * r, ring * 0.035f, Mathf.Sin(b) * r), 0.022f, rope * (1f - ring * 0.05f), rope);
                }
            // a lantern hung out from a tall post at the end, so boats find it in the dusk
            var post = P(half, 0f, end - 0.12f);
            m.Log(p, post, post + Vector3.up * 2.1f, 0.055f, Wood[4], Wood[2]);
            m.Log(p, post + Vector3.up * 2f, post + Vector3.up * 2.05f - side * 0.5f, 0.03f, Wood[4], Wood[2]);
            m.Log(p, post + Vector3.up * 1.7f, post + Vector3.up * 2.02f - side * 0.28f, 0.022f, Wood[4], Wood[2]);
            var lamp = new GameObject("Pier lantern").transform;
            lamp.SetParent(holder, false);
            lamp.localPosition = post + Vector3.up * 1.62f - side * 0.46f;
            var iron = new SwampMeshes();
            var ip = iron.For(-1);
            var dark = new Color(0.16f, 0.14f, 0.13f);
            iron.Box(ip, Vector3.zero, new Vector3(0.085f, 0.012f, 0.085f), Quaternion.identity, dark);
            iron.Box(ip, Vector3.up * 0.25f, new Vector3(0.095f, 0.015f, 0.095f), Quaternion.identity, dark);
            iron.Log(ip, Vector3.up * 0.26f, Vector3.up * 0.41f, 0.01f, dark, dark);
            foreach (var (x, z) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                iron.Box(ip, new Vector3(x * 0.075f, 0.125f, z * 0.075f), new Vector3(0.008f, 0.12f, 0.008f), Quaternion.identity, dark);
            iron.Egg(ip, Vector3.up * 0.11f, new Vector3(0.045f, 0.08f, 0.045f), new Color(1f, 0.82f, 0.42f));
            EmitModel(iron, ip, lamp, "Lantern");
            var glow = lamp.gameObject.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.74f, 0.4f);
            glow.range = 4.5f;
            glow.intensity = 1.6f;
            glow.shadows = LightShadows.None;
        }

        // ---------- willows ----------

        readonly List<(Mesh mesh, Material mat)> willows = new();

        /// An old willow on the bank, its trunk leaning out to the water (`look`), its long thin
        /// branches hanging down all round. A few shapes, each used many times.
        void Willow(Transform parent, Vector3 at, Vector3 look, int seed)
        {
            const int shapes = 4;
            if (willows.Count > 0 && willows[0].mesh == null) willows.Clear();
            while (willows.Count < shapes) willows.Add(WillowShape(willows.Count * 977 + 5));
            var (mesh, mat) = willows[(seed & 0x7fffffff) % shapes];
            var go = new GameObject("Willow");
            go.transform.SetParent(parent, false);
            go.transform.position = at - Vector3.up * 0.06f;
            float turn = (Hash01(seed & 1023, seed >> 10 & 1023) - 0.5f) * 50f, size = 0.85f + 0.4f * Hash01(seed >> 5 & 1023, seed & 1023);
            go.transform.rotation = Quaternion.LookRotation(look) * Quaternion.Euler(0f, turn, 0f);
            go.transform.localScale = new Vector3(size, size * (0.95f + 0.1f * Hash01(seed & 511, 7)), size);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        (Mesh, Material) WillowShape(int seed)
        {
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var bark = new Color(0.33f, 0.28f, 0.20f);
            // the trunk: thick, crooked, over the water (+z)
            var a = new Vector3(0f, -0.1f, 0f);
            var b = new Vector3((R() - 0.5f) * 0.2f, 0.7f, 0.34f + R() * 0.14f);
            var c = new Vector3((R() - 0.5f) * 0.3f, 1.6f, 1.0f + R() * 0.25f);
            m.Log(p, a, b, 0.23f, bark * 0.92f, bark);
            m.Log(p, b - (b - a).normalized * 0.06f, c, 0.185f, bark, bark);
            for (int k = 0; k < 4; k++)   // roots
            {
                var d = Quaternion.Euler(0f, k * 90f + R() * 50f, 0f) * Vector3.forward;
                m.Log(p, d * 0.1f + Vector3.up * 0.16f, d * 0.48f - Vector3.up * 0.06f, 0.075f, bark * 0.85f, bark);
            }
            var deep = new Color(0.29f, 0.41f, 0.17f);
            var light = new Color(0.55f, 0.63f, 0.28f);
            int limbs = 7;
            for (int k = 0; k < limbs; k++)
            {
                float ang = (k + R() * 0.5f) * 360f / limbs;
                var dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                float out_ = 0.35f + R() * 0.85f;
                var tip = c + dir * out_ + Vector3.up * (1.35f - out_ * 0.75f + R() * 0.3f);
                m.Log(p, c - Vector3.up * 0.06f, Vector3.Lerp(c, tip, 0.55f) + Vector3.up * 0.12f, 0.085f, bark, bark);
                m.Log(p, Vector3.Lerp(c, tip, 0.5f) + Vector3.up * 0.11f, tip, 0.05f, bark * 1.05f, bark);
                int strands = 26;
                for (int q = 0; q < strands; q++)
                {
                    // from along the limb up and out in a small arc, then straight down
                    var from = Vector3.Lerp(c + Vector3.up * 0.35f, tip, 0.25f + 0.75f * R()) + new Vector3(R() - 0.5f, (R() - 0.3f) * 0.5f, R() - 0.5f) * 0.45f;
                    var way = (Quaternion.Euler(0f, (R() - 0.5f) * 150f, 0f) * dir).normalized;
                    float span = 0.25f + R() * 0.6f, rise = 0.12f + R() * 0.25f, foot = Mathf.Lerp(0.1f, 2.1f, R());
                    float wide = 0.045f + R() * 0.045f;
                    var tint = Color.Lerp(deep, light, 0.15f + 0.75f * R());
                    var across = Vector3.Cross(Vector3.up, Quaternion.Euler(0f, (R() - 0.5f) * 120f, 0f) * way).normalized;
                    const int steps = 6;
                    Vector3 At(float t)
                    {
                        float s = Mathf.Min(1f, t * 2.4f);
                        var v = from + way * span * Mathf.Sin(s * Mathf.PI * 0.5f);
                        float fall = Mathf.Max(0f, t - 0.22f) / 0.78f;
                        v.y = from.y + rise * Mathf.Sin(Mathf.Min(1f, t / 0.3f) * Mathf.PI * 0.5f) * (1f - fall) + (foot - from.y) * fall * (0.4f + 0.6f * fall);
                        return v;
                    }
                    var prev = At(0f);
                    for (int i = 1; i <= steps; i++)
                    {
                        var next = At((float)i / steps);
                        // leafy: widest in the middle, saw-edged by turns, to a point at the end
                        float w0 = wide * (i == 1 ? 0.6f : (i % 2 == 0 ? 1.15f : 0.75f)), w1 = i == steps ? 0.008f : wide * (i % 2 == 0 ? 0.75f : 1.15f);
                        var uv = m.UV(tint * Mathf.Lerp(0.82f, 1.12f, (float)i / steps));
                        for (int face = 0; face < 2; face++)
                        {
                            int v0 = p.v.Count;
                            p.v.Add(prev - across * w0); p.v.Add(prev + across * w0); p.v.Add(next + across * w1); p.v.Add(next - across * w1);
                            for (int u = 0; u < 4; u++) p.uv.Add(uv);
                            p.t.AddRange(face == 0 ? new[] { v0, v0 + 1, v0 + 2, v0, v0 + 2, v0 + 3 } : new[] { v0, v0 + 2, v0 + 1, v0, v0 + 3, v0 + 2 });
                        }
                        prev = next;
                    }
                }
            }
            var mesh = Own(new Mesh { name = "Willow", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
            mesh.SetVertices(p.v);
            mesh.SetUVs(0, p.uv);
            mesh.SetTriangles(p.t, 0);
            mesh.RecalculateNormals();
            // the leaves lit as a crown, from the outside in, not each ribbon by itself
            var normals = mesh.normals;
            var heart = new Vector3(0f, 1.5f, 1.05f);
            for (int i = 0; i < normals.Length; i++)
                if (p.v[i].y > 0.1f && (p.v[i] - heart).sqrMagnitude > 0.3f) normals[i] = Vector3.Slerp((p.v[i] - heart).normalized, Vector3.up, 0.35f);
            mesh.normals = normals;
            mesh.RecalculateBounds();
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(m.atlas.ToTexture()));
            return (mesh, mat);
        }

        // ---------- on the water ----------

        void BuildLakeLife(Transform parent)
        {
            if (!lakeLife || coloring != Coloring.Materials) return;
            var w = World;
            var kit = VillageKit.Load();
            var net = w.Props.Find(p => p.role == "fisherman");
            int fished = net != null ? w.RegionAt(Mathf.Min(net.x, w.Width - 1), Mathf.Min(net.y, w.Height - 1)) : -1;
            if (net != null && (fished < 0 || w.Regions[fished].Biome != "lake")) fished = -1;
            int village = w.Regions.FindIndex(r => r.Biome == "village"), quiet = -1;
            float nearest = float.MaxValue;
            if (village >= 0)
                foreach (var r in w.Regions)
                {
                    float d = (r.Center - w.Regions[village].Center).sqrMagnitude;
                    if (r.Biome == "lake" && r.Id != fished && d < nearest) { nearest = d; quiet = r.Id; }
                }
            var water = new Dictionary<int, List<Vector2Int>>();
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int r = w.RegionAt(x, y);
                if (r < 0 || w.Regions[r].Biome != "lake" || !OnWater(x, y)) continue;
                if (!water.TryGetValue(r, out var list)) water[r] = list = new List<Vector2Int>();
                list.Add(new(x, y));
            }
            foreach (var (r, tiles) in water) LakeLife(parent, kit, r, tiles, r == fished, r == quiet);
        }

        void LakeLife(Transform parent, VillageKit kit, int region, List<Vector2Int> tiles, bool fished, bool quiet)
        {
            var w = World;
            var rng = new System.Random(w.Seed * 911 + region * 7907);
            float R() => (float)rng.NextDouble();
            float level = w.ElevationAt(tiles[0].x, tiles[0].y) - 0.07f;
            var holder = new GameObject($"Lake life {region}").transform;
            int home = GroupOf(w.Index(tiles[0].x, tiles[0].y));
            holder.SetParent(views != null && home >= 0 ? views[home].Full.transform : parent, false);

            // how far every water tile is from anything that is not open water
            var depth = new Dictionary<Vector2Int, int>();
            var queue = new Queue<Vector2Int>();
            var dirs = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
            foreach (var t in tiles)
                foreach (var o in dirs)
                    if (!OnWater(t.x + o.x, t.y + o.y)) { depth[t] = 1; queue.Enqueue(t); break; }
            while (queue.Count > 0)
            {
                var t = queue.Dequeue();
                foreach (var o in dirs)
                    if (OnWater(t.x + o.x, t.y + o.y) && !depth.ContainsKey(t + o)) { depth[t + o] = depth[t] + 1; queue.Enqueue(t + o); }
            }
            int D(Vector2Int t) => depth.TryGetValue(t, out var d) ? d : 0;
            List<Vector2Int> Where(System.Func<int, bool> ok) => tiles.FindAll(t => ok(D(t)));
            Vector3 On(Vector2Int t, float up = 0f) => w.ToWorld(t.x - 0.15f + 1.3f * R(), t.y - 0.15f + 1.3f * R(), level + up);

            // plants: reeds along the banks in stretches, lilies in the still bays, duckweed about them
            var m = new SwampMeshes();
            var p = m.For(-1);
            var flat = new SwampMeshes();
            var fp = flat.For(-1);
            float reeds = quiet ? 0.45f : fished ? 0.16f : 0.22f, lilies = quiet ? 0.5f : fished ? 0.14f : 0.24f;
            foreach (var t in tiles)
            {
                int d = D(t);
                float patch = Mathf.PerlinNoise(t.x * 0.13f + region * 7.1f, t.y * 0.13f + 3f), fine = Mathf.PerlinNoise(t.x * 0.5f + 11f, t.y * 0.5f + region);
                bool byBoards = false;   // not through a jetty's planks nor before its boats
                for (int dy = -2; dy <= 2 && !byBoards; dy++)
                    for (int dx = -2; dx <= 2 && !byBoards; dx++)
                        byBoards = w.InBounds(t.x + dx, t.y + dy) && w.MaterialAt(t.x + dx, t.y + dy).Name == "boards";
                if (byBoards) continue;
                if (d == 1 && patch < reeds + 0.1f && R() < 0.7f) ReedMace(p, m, t.x, t.y, level - 0.1f, w.Index(t.x, t.y));
                else if (d is >= 2 and <= 6 && 1f - patch < lilies + 0.12f && fine > 0.35f)
                {
                    int n = 2 + rng.Next(4);
                    for (int k = 0; k < n; k++)
                    {
                        var at = On(t, 0.008f + k * 0.0015f);
                        flat.Disc(fp, at, 0.11f + R() * 0.12f, R() * 6.28f, 0.5f, Color.Lerp(new Color(0.24f, 0.42f, 0.15f), new Color(0.40f, 0.54f, 0.21f), R()));
                        if (R() < 0.2f) Lily(m, p, at, R() < (quiet ? 0.55f : 0.9f) ? new Color(0.95f, 0.94f, 0.88f) : new Color(0.94f, 0.66f, 0.76f));
                    }
                    if (quiet || R() < 0.3f)   // duckweed: a drift of tiny leaves between the pads
                        for (int k = 0; k < (quiet ? 22 : 10); k++)
                            flat.Disc(fp, On(t, 0.004f), 0.018f + R() * 0.03f, 0f, 0f, Color.Lerp(new Color(0.40f, 0.54f, 0.18f), new Color(0.56f, 0.66f, 0.26f), R()), 5);
                }
            }
            EmitModel(m, p, holder, "Lake plants");
            EmitModel(flat, fp, holder, "Lake pads");

            // the birds
            if (kit != null && tiles.Count > 60)
            {
                int flocks = Mathf.Clamp(tiles.Count / 700, 1, 4) + (quiet ? 1 : 0);
                var room = Where(d => d is >= 2 and <= 7);
                for (int f = 0; f < flocks && room.Count > 0; f++)
                {
                    var heart = room[rng.Next(room.Count)];
                    bool geese = quiet && f % 2 == 0;
                    for (int i = 0, n = geese ? 3 : 3 + rng.Next(3); i < n; i++)
                    {
                        var near = room.FindAll(t => (t - heart).sqrMagnitude < 12);
                        var t = near[rng.Next(near.Count)];
                        Bird(holder, kit, geese ? "Goose" : i % 3 == 0 ? "Duck" : "MallardDuck", w.ToWorld(t.x + 0.5f, t.y + 0.5f), true, t.x * 31 + t.y * 17 + i, rng);
                    }
                }
                var shallows = Where(d => d == 1);
                for (int k = 0; k < (quiet ? 2 : tiles.Count > 1200 ? 1 : 0) && shallows.Count > 0; k++)
                    Heron(holder, On(shallows[rng.Next(shallows.Count)], -0.12f), R() * 360f);
            }

            // fish rising: rings on the water, now and then one leaps
            var open = Where(d => d >= 2);
            if (open.Count > 20)
            {
                var spots = new List<Vector3>();
                for (int k = 0; k < 80; k++) spots.Add(On(open[rng.Next(open.Count)], 0.012f));
                holder.gameObject.AddComponent<FishRises>().Begin(spots, Mathf.Clamp(tiles.Count / (fished ? 130 : 320), 2, 24), fished ? 0.22f : 0.08f, Own(Battle.BattleFx.Ring(0.86f, 1f, 28)),
                    Own(Battle.BattleView.MakeTransparent(new Color(0.92f, 0.97f, 1f, 0.5f))), FishModel(holder), region);
            }

            // boats out on the fisherman's lake; an old one lies at the quiet pond, half sunk
            if (fished)
            {
                var far = Where(d => d >= 6);
                far.Sort((a, b) => D(b) != D(a) ? D(b).CompareTo(D(a)) : a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
                var out_ = new List<Vector2Int>();
                foreach (var t in far)
                {
                    if (out_.Count >= 3) break;
                    if (out_.TrueForAll(o => (o - t).sqrMagnitude > 18 * 18)) out_.Add(t);
                }
                for (int i = 0; i < out_.Count; i++) Boat(holder, out_[i], level, i, Mathf.Min(4f, D(out_[i]) - 3f), rng);
                NetStakes(holder, Where(d => d is >= 3 and <= 4), level, rng);
            }
            else if (quiet)
            {
                var edge = Where(d => d == 2);
                if (edge.Count > 0)
                {
                    var t = edge[rng.Next(edge.Count)];
                    var bm = new SwampMeshes();
                    var bp = bm.For(-1);
                    var boat = new GameObject("Old sunken boat").transform;
                    boat.SetParent(holder, false);
                    boat.position = w.ToWorld(t.x + 0.5f, t.y + 0.5f, level);
                    Rowboat(bm, bp, Vector3.up * 0.1f, Quaternion.Euler(9f, R() * 360f, 13f));
                    EmitModel(bm, bp, boat, "Old boat");
                }
            }
        }

        static void Lily(SwampMeshes m, Pieces p, Vector3 at, Color petal)
        {
            for (int ring = 0; ring < 2; ring++)
                for (int q = 0; q < 6; q++)
                {
                    var rot = Quaternion.Euler(ring == 0 ? -22f : -52f, q * 60f + ring * 30f, 0f);
                    m.Box(p, at + Vector3.up * (0.03f + ring * 0.012f) + rot * new Vector3(0f, 0f, 0.04f), new Vector3(0.02f, 0.004f, 0.042f), rot, petal * (ring == 0 ? 0.94f : 1f));
                }
            m.Box(p, at + Vector3.up * 0.05f, new Vector3(0.015f, 0.015f, 0.015f), Quaternion.identity, new Color(0.96f, 0.8f, 0.25f));
        }

        /// A rowboat with a man in it. The first drifts where it is, its man fishing; the others go
        /// slowly round a little circle, poled along.
        void Boat(Transform holder, Vector2Int t, float level, int nth, float room, System.Random rng)
        {
            var w = World;
            var boat = new GameObject($"Boat {nth}").transform;
            boat.SetParent(holder, false);
            var centre = w.ToWorld(t.x + 0.5f, t.y + 0.5f, level);
            boat.position = centre;
            float yaw = (float)rng.NextDouble() * 360f;
            boat.rotation = Quaternion.Euler(0f, yaw, 0f);
            var m = new SwampMeshes();
            var p = m.For(-1);
            Rowboat(m, p, Vector3.up * 0.27f, Quaternion.identity);
            if (nth > 0)   // the catch: a basket in the bow, a heap of net astern
            {
                m.Log(p, new Vector3(0f, 0.06f, 0.72f), new Vector3(0f, 0.26f, 0.72f), 0.15f, new Color(0.56f, 0.41f, 0.23f), new Color(0.6f, 0.63f, 0.62f));
                m.Egg(p, new Vector3(0f, 0.13f, -0.72f), new Vector3(0.22f, 0.12f, 0.2f), new Color(0.34f, 0.30f, 0.22f));
            }
            EmitModel(m, p, boat, "Boat");
            var look = boat.forward;
            var floor = boat.position + look * (nth == 0 ? 0.1f : -0.1f) + Vector3.up * 0.04f;
            var man = Villager(boat, "new villager", $"Boatman {nth}", floor, nth == 0 ? boat.right : look, t.x * 31 + t.y, "boatman");
            if (man == null) return;
            if (nth == 0) FishingRod(man, boat.right, bucket: false);
            else PutToWork(man, "punt", look, t.x * 7 + t.y);
            boat.gameObject.AddComponent<BoatDrift>().Begin(nth == 0 ? 0f : Mathf.Max(1.5f, room), nth % 2 == 0 ? 1f : -1f);
        }

        /// Stakes driven in a row in the shallows, a net hung between them with cork floats.
        void NetStakes(Transform holder, List<Vector2Int> where, float level, System.Random rng)
        {
            var w = World;
            for (int rows = 0, tries = 0; rows < 2 && tries < 60 && where.Count > 0; tries++)
            {
                var t = where[rng.Next(where.Count)];
                bool alongX = rng.Next(2) == 0;
                const int n = 5;
                bool fits = true;
                for (int k = 0; k < n * 2 && fits; k++) fits = OnWater(t.x + (alongX ? k : 0), t.y + (alongX ? 0 : k)) ;
                if (!fits) continue;
                rows++;
                var m = new SwampMeshes();
                var p = m.For(-1);
                var go = new GameObject("Net stakes").transform;
                go.SetParent(holder, false);
                go.position = w.ToWorld(t.x + 0.5f, t.y + 0.5f, level);
                var dir = alongX ? Vector3.right : Vector3.back;
                var cord = new Color(0.36f, 0.32f, 0.25f);
                Vector3? last = null;
                for (int k = 0; k < n; k++)
                {
                    var foot = dir * k * 2f;
                    var top = foot + new Vector3(((float)rng.NextDouble() - 0.5f) * 0.14f, 0.75f + 0.35f * (float)rng.NextDouble(), ((float)rng.NextDouble() - 0.5f) * 0.14f);
                    m.Log(p, foot - Vector3.up * 0.9f, top, 0.04f, Wood[4], Wood[1]);
                    var tie = foot + Vector3.up * 0.5f;
                    if (last is { } a)
                        for (int q = 0; q < 14; q++)
                        {
                            Vector3 S(float u) => Vector3.Lerp(a, tie, u) - Vector3.up * 0.5f * u * (1f - u);
                            float u0 = q / 14f, u1 = (q + 1) / 14f;
                            m.Log(p, S(u0), S(u1), 0.012f, cord, cord);
                            m.Log(p, S(u0), S(u0) + Vector3.down * (S(u0).y + 0.05f), 0.006f, cord, cord);
                            m.Log(p, S(u0) + Vector3.down * 0.14f, S(u1) + Vector3.down * 0.14f, 0.006f, cord, cord);
                            if (q % 4 == 2) m.Egg(p, S(u0), Vector3.one * 0.045f, new Color(0.76f, 0.62f, 0.4f));
                        }
                    last = tie;
                }
                EmitModel(m, p, go, "Net stakes");
            }
        }

        /// A grey heron standing in the shallows, as still as they do.
        void Heron(Transform parent, Vector3 at, float yaw)
        {
            var m = new SwampMeshes();
            var p = m.For(-1);
            var grey = new Color(0.56f, 0.60f, 0.66f);
            var pale = new Color(0.86f, 0.87f, 0.87f);
            var black = new Color(0.13f, 0.14f, 0.17f);
            var leg = new Color(0.47f, 0.42f, 0.28f);
            m.Log(p, new Vector3(0.035f, 0f, 0f), new Vector3(0.03f, 0.48f, -0.02f), 0.011f, leg, leg);
            m.Log(p, new Vector3(-0.035f, 0f, 0.05f), new Vector3(-0.03f, 0.48f, -0.02f), 0.011f, leg, leg);
            m.Egg(p, new Vector3(0f, 0.57f, -0.03f), new Vector3(0.1f, 0.11f, 0.2f), grey);
            m.Box(p, new Vector3(0f, 0.55f, -0.24f), new Vector3(0.05f, 0.018f, 0.09f), Quaternion.Euler(-28f, 0f, 0f), grey * 0.7f);
            foreach (float s in new[] { -1f, 1f }) m.Egg(p, new Vector3(s * 0.085f, 0.57f, -0.07f), new Vector3(0.03f, 0.08f, 0.17f), grey * 0.78f);
            var neck = new[] { new Vector3(0f, 0.62f, 0.12f), new Vector3(0f, 0.74f, 0.2f), new Vector3(0f, 0.84f, 0.13f), new Vector3(0f, 0.97f, 0.15f) };
            for (int k = 0; k + 1 < neck.Length; k++) m.Log(p, neck[k], neck[k + 1], 0.032f - k * 0.005f, pale, pale);
            m.Egg(p, new Vector3(0f, 0.99f, 0.17f), new Vector3(0.033f, 0.033f, 0.055f), pale);
            m.Box(p, new Vector3(0f, 1.012f, 0.12f), new Vector3(0.012f, 0.008f, 0.085f), Quaternion.Euler(-14f, 0f, 0f), black);
            m.Log(p, new Vector3(0f, 0.985f, 0.21f), new Vector3(0f, 0.97f, 0.37f), 0.011f, new Color(0.85f, 0.65f, 0.25f), black);
            var go = new GameObject("Heron").transform;
            go.SetParent(parent, false);
            go.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            EmitModel(m, p, go, "Heron");
        }

        Transform FishModel(Transform parent)
        {
            var m = new SwampMeshes();
            var p = m.For(-1);
            var silver = new Color(0.66f, 0.71f, 0.73f);
            m.Egg(p, Vector3.zero, new Vector3(0.045f, 0.075f, 0.18f), silver);
            m.Box(p, new Vector3(0f, 0f, -0.21f), new Vector3(0.005f, 0.07f, 0.05f), Quaternion.Euler(20f, 0f, 0f), silver * 0.75f);
            m.Box(p, new Vector3(0f, 0.08f, -0.02f), new Vector3(0.005f, 0.035f, 0.05f), Quaternion.Euler(20f, 0f, 0f), new Color(0.7f, 0.3f, 0.2f));
            var go = new GameObject("Leaping fish").transform;
            go.SetParent(parent, false);
            EmitModel(m, p, go, "Fish");
            go.gameObject.SetActive(false);
            return go;
        }

        // ---------- poppies ----------

        /// A meadow called after its poppies has them: red drifts over the grass, and thick among the
        /// trees of its orchard.
        void BuildPoppies()
        {
            var w = World;
            if (coloring != Coloring.Materials || !plantModels) return;
            var m = new SwampMeshes();
            var chunks = new Dictionary<(int, int), Pieces>();
            foreach (var region in w.Regions)
            {
                if (region.Biome != "meadow" || region.NameEn == null || !region.NameEn.StartsWith("Poppy")) continue;
                var orchards = w.Spots.FindAll(s => s.Name == "orchard" && w.RegionAt(s.Tile.x, s.Tile.y) == region.Id);
                for (int y = 0; y < w.Height; y++)
                for (int x = 0; x < w.Width; x++)
                {
                    if (w.RegionAt(x, y) != region.Id) continue;
                    var name = w.MaterialAt(x, y).Name;
                    if (name is not ("grass" or "flowers")) continue;
                    var rng = new System.Random(w.Index(x, y) * 53 + w.Seed);
                    float R() => (float)rng.NextDouble();
                    float drift = Mathf.PerlinNoise(x * 0.11f + 40f, y * 0.11f + region.Id);
                    float many = drift > 0.5f ? (drift - 0.5f) * 16f : R() < 0.12f ? 1f : 0f;
                    foreach (var s in orchards)
                        many = Mathf.Max(many, 5.5f * Mathf.Clamp01((14f - Vector2.Distance(new(x, y), s.Tile)) / 5f));
                    int n = Mathf.Min(6, Mathf.FloorToInt(many + R()));
                    if (n == 0) continue;
                    var key = (GroupOf(w.Index(x, y)), y / CoverChunk * 1000 + x / CoverChunk);
                    if (!chunks.TryGetValue(key, out var p)) chunks[key] = p = new Pieces();
                    for (int k = 0; k < n; k++)
                    {
                        float px = x + R(), py = y + R();
                        Poppy(m, p, w.ToWorld(px, py, Surface(px, py)), R);
                    }
                }
            }
            if (chunks.Count == 0) return;
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(m.atlas.ToTexture()));
            var holder = Holder(root, "Poppies");
            foreach (var ((g, _), p) in chunks)
            {
                var mesh = Own(new Mesh { name = "Poppies", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
                mesh.SetVertices(p.v);
                mesh.SetUVs(0, p.uv);
                mesh.SetTriangles(p.t, 0);
                var up = new Vector3[p.v.Count];   // lit like the ground they grow on
                System.Array.Fill(up, Vector3.up);
                mesh.normals = up;
                mesh.RecalculateBounds();
                var go = new GameObject("Poppies");
                go.transform.SetParent(views != null && g >= 0 ? views[g].Full.transform : holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static void Poppy(SwampMeshes m, Pieces p, Vector3 foot, System.Func<float> R)
        {
            float h = 0.3f + 0.22f * R(), size = 0.075f + 0.035f * R();
            var lean = new Vector3((R() - 0.5f) * 0.14f, h, (R() - 0.5f) * 0.14f);
            var top = foot + lean;
            var stem = m.UV(new Color(0.36f, 0.47f, 0.2f));
            var red = m.UV(Color.Lerp(new Color(0.83f, 0.13f, 0.07f), new Color(0.93f, 0.28f, 0.12f), R()));
            var deep = m.UV(new Color(0.62f, 0.07f, 0.06f));
            var heart = m.UV(new Color(0.11f, 0.08f, 0.09f));
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 uv)
            {
                for (int side = 0; side < 2; side++)
                {
                    int i = p.v.Count;
                    p.v.Add(a); p.v.Add(side == 0 ? b : c); p.v.Add(side == 0 ? c : b);
                    for (int u = 0; u < 3; u++) p.uv.Add(uv);
                    p.t.Add(i); p.t.Add(i + 1); p.t.Add(i + 2);
                }
            }
            var across = Quaternion.Euler(0f, R() * 180f, 0f) * Vector3.right * 0.009f;
            Tri(foot - across, foot + across, top, stem);
            float turn = R() * 360f;
            for (int k = 0; k < 4; k++)   // four broad petals, cupped
            {
                var d = Quaternion.Euler(0f, turn + k * 90f, 0f);
                Vector3 a = top + d * new Vector3(-0.75f, 0.42f, 0.75f) * size, b = top + d * new Vector3(0.75f, 0.5f, 0.75f) * size;
                Tri(top, a, b, k % 2 == 0 ? red : deep);
                Tri(a, top + d * new Vector3(0f, 0.55f, 1.15f) * size, b, red);
            }
            for (int k = 0; k < 3; k++)
            {
                var d = Quaternion.Euler(0f, turn + k * 120f, 0f);
                Tri(top + Vector3.up * size * 0.5f, top + d * new Vector3(-0.2f, 0.3f, 0.25f) * size, top + d * new Vector3(0.2f, 0.3f, 0.25f) * size, heart);
            }
        }
    }

    /// Fish rising on a lake: rings spreading on the water here and there, sometimes a fish leaps.
    public sealed class FishRises : MonoBehaviour
    {
        sealed class Rise { public Transform ring, second; public float t, life; public Vector3 at; public float size; }
        List<Vector3> spots;
        readonly List<Rise> rises = new();
        Transform fish;
        System.Random rng;
        MaterialPropertyBlock block;
        float leaps, leap = -1f, heading;
        Vector3 leapAt;
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        public void Begin(List<Vector3> where, int count, float leapChance, Mesh ring, Material mat, Transform fishModel, int seed)
        {
            spots = where; fish = fishModel; leaps = leapChance;
            rng = new System.Random(seed * 131 + 7);
            block = new MaterialPropertyBlock();
            for (int i = 0; i < count; i++)
            {
                Transform Ring()
                {
                    var go = new GameObject("Ripple");
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = ring;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    return go.transform;
                }
                var rise = new Rise { ring = Ring(), second = Ring() };
                Next(rise);
                rise.t = (float)rng.NextDouble() * rise.life;   // not all at once
                rises.Add(rise);
            }
        }

        void Next(Rise r)
        {
            r.at = spots[rng.Next(spots.Count)];
            r.t = 0f;
            r.life = 2.4f + 3.5f * (float)rng.NextDouble();   // the ring itself, then a pause
            r.size = 0.45f + 0.5f * (float)rng.NextDouble();
            r.ring.position = r.second.position = r.at;
        }

        void Show(Transform ring, float t, float size)
        {
            bool on = t is > 0f and < 1f;
            if (ring.gameObject.activeSelf != on) ring.gameObject.SetActive(on);
            if (!on) return;
            float s = size * Mathf.Sqrt(t);
            ring.localScale = new Vector3(s, 1f, s);
            block.SetColor(ColorId, new Color(0.92f, 0.97f, 1f, 0.55f * (1f - t)));
            ring.GetComponent<Renderer>().SetPropertyBlock(block);
        }

        void Update()
        {
            if (spots == null || rng == null) return;
            foreach (var r in rises)
            {
                r.t += Time.deltaTime;
                Show(r.ring, r.t / 2.1f, r.size);
                Show(r.second, (r.t - 0.35f) / 1.9f, r.size * 0.7f);
                if (r.t < r.life) continue;
                if (leap < 0f && fish != null && rng.NextDouble() < leaps)   // this one came right out
                {
                    leap = 0f;
                    leapAt = r.at;
                    heading = (float)rng.NextDouble() * 360f;
                    fish.gameObject.SetActive(true);
                }
                Next(r);
            }
            if (leap < 0f) return;
            leap += Time.deltaTime / 0.8f;
            if (leap >= 1f) { leap = -1f; fish.gameObject.SetActive(false); return; }
            var way = Quaternion.Euler(0f, heading, 0f);
            fish.position = leapAt + way * Vector3.forward * (leap - 0.5f) * 0.7f + Vector3.up * (Mathf.Sin(leap * Mathf.PI) * 0.6f - 0.15f);
            fish.rotation = way * Quaternion.Euler(Mathf.Lerp(-60f, 65f, leap), 0f, 0f);
        }
    }

    /// A boat on still water: rocking a little; with `radius` it goes slowly round a circle.
    public sealed class BoatDrift : MonoBehaviour
    {
        Vector3 centre;
        Quaternion turn;
        float radius, way, phase;

        public void Begin(float circle, float direction)
        {
            centre = transform.position;
            turn = transform.rotation;
            radius = circle; way = direction;
            phase = centre.x * 1.7f + centre.z;
            Update();
        }

        void Update()
        {
            float t = Time.time;
            var rock = Quaternion.Euler(Mathf.Sin(t * 0.8f + phase) * 1.3f, 0f, Mathf.Sin(t * 1.1f + phase * 2f) * 2f);
            var bob = Vector3.up * Mathf.Sin(t * 0.9f + phase) * 0.015f;
            if (radius <= 0f) { transform.SetPositionAndRotation(centre + bob, turn * rock); return; }
            float a = phase + way * t * 0.32f / radius;   // a third of a metre a second
            var off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var ahead = new Vector3(-off.z, 0f, off.x) * way;
            transform.SetPositionAndRotation(centre + off * radius + bob, Quaternion.LookRotation(ahead, Vector3.up) * rock);
        }
    }
}
