using UnityEngine;

namespace Wayfarer.View
{
    /// Haymaking on the meadow outside the village gate (worldgen/meadow.py): the mown ground
    /// ('hayfield') with the cut grass lying in windrows along it, mowers with scythes along the
    /// standing grass, women with rakes by the stacks; the beekeeper's straw hives on their stands
    /// at the meadow's edge, bees about them. Only for the eye: where each is comes from the world file.
    public sealed partial class WorldView
    {
        static readonly string[] MeadowKinds = { "beehive" };

        bool MeadowProp(Transform parent, Wayfarer.World.PropJson prop, Vector3 at, Vector3 look, int seed)
        {
            if (System.Array.IndexOf(MeadowKinds, prop.kind) < 0) return false;
            var holder = new GameObject(prop.kind).transform;
            holder.SetParent(parent, false);
            holder.position = at;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var turn = Quaternion.LookRotation(look);
            // a straw skep on a board on a post: coils of straw stepping in to a rounded top, the
            // way in a dark slot at its foot toward the front
            var wood = new Color(0.42f, 0.32f, 0.21f);
            m.Log(p, Vector3.zero, Vector3.up * 0.34f, 0.06f, wood * 0.9f, wood);
            m.Box(p, Vector3.up * 0.36f, new Vector3(0.27f, 0.02f, 0.27f), turn * Quaternion.Euler(0f, (R() - 0.5f) * 10f, 0f), wood * 1.1f);
            var straw = new Color(0.78f, 0.63f, 0.36f);
            const int coils = 7;
            const float course = 0.062f, wide = 0.24f;
            float y = 0.38f;
            for (int k = 0; k < coils; k++)
            {
                float f = (float)k / coils;
                float r = wide * Mathf.Sqrt(1f - f * f * 0.92f) + 0.015f;
                var c = straw * ((k % 2 == 0 ? 1f : 0.88f) * (0.95f + 0.1f * R()));
                m.Log(p, Vector3.up * y, Vector3.up * (y + course), r, c, c);
                y += course * 0.92f;
            }
            m.Egg(p, Vector3.up * y, new Vector3(0.07f, 0.05f, 0.07f), straw * 0.9f);
            m.Box(p, Vector3.up * 0.41f + look * (wide + 0.005f), new Vector3(0.05f, 0.022f, 0.012f), turn, new Color(0.12f, 0.09f, 0.06f));
            EmitModel(m, p, holder, "Beehive");
            // the bees: a few dark specks about the hive, more by its way in
            Air(holder, "Bees", at + Vector3.up * 0.55f + look * 0.25f, new Vector3(0.7f, 0.5f, 0.7f), Own(SoftDot()), false,
                max: 12, size: (0.03f, 0.045f), life: (1.2f, 2.6f), color: new Color(0.22f, 0.17f, 0.06f, 1f), speed: 0.35f, noise: 1.4f);
            return true;
        }

        /// A mower's scythe or a haymaker's rake in the right hand, its shaft down to the ground before
        /// them: the scythe's blade lying flat out to the left, the rake's head across, teeth down.
        void HandTool(Transform person, string kind)
        {
            bool scythe = kind == "scythe";
            float below = scythe ? 1.15f : 1.2f, above = scythe ? 0.5f : 0.45f;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var wood = scythe ? new Color(0.55f, 0.42f, 0.27f) : new Color(0.66f, 0.55f, 0.37f);
            m.Log(p, Vector3.down * above, Vector3.up * below, 0.024f, wood, wood);
            if (scythe) m.Log(p, Vector3.zero, new Vector3(0.13f, 0.02f, 0f), 0.018f, wood, wood);   // the nib the hand holds
            var shaft = new GameObject(kind);
            shaft.SetActive(false);
            EmitModel(m, p, shaft.transform, kind);
            var head = new GameObject("Tool head").transform;
            head.SetParent(shaft.transform, false);
            head.localPosition = Vector3.up * below;
            var hm = new SwampMeshes();
            var hp = hm.For(-1);
            if (scythe)
            {
                // the blade along local z, flat (y up), its edge toward local x, curving in at the tip
                var steel = new Color(0.62f, 0.64f, 0.66f);
                const int n = 6;
                for (int k = 0; k < n; k++)
                {
                    float a = (float)k / n, b = (float)(k + 1) / n;
                    var pa = new Vector3(0.16f * a * a, 0f, 0.8f * a);
                    var pb = new Vector3(0.16f * b * b, 0f, 0.8f * b);
                    var mid = (pa + pb) / 2f;
                    float width = 0.085f * (1f - a * 0.65f);
                    hm.Box(hp, mid + Vector3.right * width * 0.5f, new Vector3(width * 0.5f, 0.006f, (pb - pa).magnitude * 0.55f),
                           Quaternion.LookRotation(pb - pa), steel * (k % 2 == 0 ? 1f : 0.94f));
                }
            }
            else
            {
                // the head across (local x), its teeth down
                hm.Log(hp, new Vector3(-0.28f, 0.02f, 0f), new Vector3(0.28f, 0.02f, 0f), 0.02f, wood * 0.9f, wood);
                for (int k = 0; k < 9; k++)
                {
                    float x = -0.25f + k * 0.0625f;
                    hm.Log(hp, new Vector3(x, 0.02f, 0f), new Vector3(x, -0.07f, 0.01f), 0.007f, wood * 1.05f, wood);
                }
            }
            EmitModel(hm, hp, head, "Tool head");
            Battle.HeldItems.Hold(person, new Battle.Held(shaft, Battle.HeldHand.Right, Battle.HeldWay.Grip, 1f, Vector3.zero, Vector3.up, Vector3.right));
            Destroy(shaft);
            Transform held = null;
            foreach (var t in person.GetComponentsInChildren<Transform>(true))
                if (t.name == "Tool head") held = t;
            if (held == null) return;
            held.parent.gameObject.SetActive(true);
            person.gameObject.AddComponent<ToolPose>().Set(person, held.parent, held, below, scythe);
        }

        /// The tiles a windrow runs over: every other row of tiles along each mown stretch's longer
        /// side, with which way it runs.
        System.Collections.Generic.Dictionary<int, bool> HayRows()
        {
            var w = World;
            var rows = new System.Collections.Generic.Dictionary<int, bool>();
            int hay = w.MaterialId("hayfield");
            if (hay < 0) return rows;
            var seen = new bool[w.Tiles.Length];
            for (int y0 = 0; y0 < w.Height; y0++)
            for (int x0 = 0; x0 < w.Width; x0++)
            {
                if (seen[w.Index(x0, y0)] || w.Tiles[w.Index(x0, y0)] != hay) continue;
                var tiles = new System.Collections.Generic.List<Vector2Int>();
                var q = new System.Collections.Generic.Queue<Vector2Int>();
                q.Enqueue(new(x0, y0));
                seen[w.Index(x0, y0)] = true;
                int minX = x0, maxX = x0, minY = y0, maxY = y0;
                while (q.Count > 0)
                {
                    var t = q.Dequeue();
                    tiles.Add(t);
                    minX = Mathf.Min(minX, t.x); maxX = Mathf.Max(maxX, t.x); minY = Mathf.Min(minY, t.y); maxY = Mathf.Max(maxY, t.y);
                    foreach (var o in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                    {
                        var n = t + o;
                        if (!w.InBounds(n.x, n.y) || seen[w.Index(n.x, n.y)] || w.Tiles[w.Index(n.x, n.y)] != hay) continue;
                        seen[w.Index(n.x, n.y)] = true;
                        q.Enqueue(n);
                    }
                }
                bool alongX = maxX - minX >= maxY - minY;
                foreach (var t in tiles)
                    if ((alongX ? t.y - minY : t.x - minX) % 2 == 1) rows[w.Index(t.x, t.y)] = alongX;
            }
            return rows;
        }

        /// How far a windrow strays from its row's middle, and how full it is, at `along` (tiles).
        static float HayWander(float along, int row) => (Mathf.PerlinNoise(along * 0.3f + 3f, row * 1.7f) - 0.5f) * 0.4f;
        static float HayThick(float along, int row) => 0.65f + 0.7f * Mathf.PerlinNoise(along * 0.45f + 17f, row * 2.3f + 5f);

        /// The cut grass lying in windrows: a low ragged ridge along each row, fuller here, thinner
        /// there, wandering a little; tufts of hay poke out of it (BuildGroundCover).
        void BuildHayfield()
        {
            var w = World;
            var rows = HayRows();
            if (rows.Count == 0) return;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(w.Seed * 7 + 3);
            float R() => (float)rng.NextDouble();
            var fresh = new Color(0.50f, 0.55f, 0.29f);
            var dry = new Color(0.70f, 0.64f, 0.38f);
            int group = -1;
            foreach (var (t, alongX) in rows)
            {
                int tx = t % w.Width, ty = t / w.Width;
                int row = alongX ? ty : tx;
                float a0 = alongX ? tx : ty;
                // its own stretch of the ridge, a slice every 0.25 of a tile; the end over its last
                // tile (no windrow tile after it) tapers off
                bool Has(int dx, int dy) => rows.ContainsKey(w.Index(tx + dx, ty + dy));
                bool openStart = !(alongX ? Has(-1, 0) : Has(0, -1)), openEnd = !(alongX ? Has(1, 0) : Has(0, 1));
                const int slices = 4;
                Vector3[] prev = null;
                for (int k = 0; k <= slices; k++)
                {
                    float along = a0 + (float)k / slices;
                    float end = Mathf.Min(openStart ? (float)k / slices : 1f, openEnd ? 1f - (float)k / slices : 1f);
                    float taper = Mathf.Clamp01(end * 2.5f + (openStart || openEnd ? 0f : 1f));
                    if (!openStart && !openEnd) taper = 1f;
                    float mid = row + 0.5f + HayWander(along, row);
                    float thick = HayThick(along, row) * Mathf.Lerp(0.25f, 1f, taper);
                    float half = 0.36f * thick, high = 0.2f * thick;
                    var cut = new Vector3[5];
                    for (int j = 0; j < 5; j++)
                    {
                        float off = (j - 2) / 2f;   // -1 .. 1 across
                        float bump = (Mathf.PerlinNoise(along * 3.1f + j * 0.7f, row * 1.3f) - 0.5f) * 0.08f;
                        float h = j == 0 || j == 4 ? -0.01f : high * (j == 2 ? 1f : 0.75f) + bump;
                        float across = mid + off * half;
                        float px = alongX ? along : across, py = alongX ? across : along;
                        cut[j] = w.ToWorld(px, py, Surface(px, py)) + Vector3.up * h;
                    }
                    // its colour drifts slowly along the row (fresher here, drier there), not tile by tile
                    float drift = Mathf.PerlinNoise(along * 0.6f + 31f, row * 0.9f);
                    if (prev != null)
                        for (int j = 0; j < 4; j++)
                        {
                            var c = Color.Lerp(fresh, dry, drift) * (j == 1 || j == 2 ? 1.04f : 0.94f) * (0.98f + 0.04f * R());
                            var uv = m.UV(c);
                            int i = p.v.Count;
                            p.v.Add(prev[j]); p.v.Add(cut[j]); p.v.Add(cut[j + 1]); p.v.Add(prev[j + 1]);
                            for (int u = 0; u < 4; u++) p.uv.Add(uv);
                            // facing up and out, whichever way the row runs on the map
                            var up = Vector3.Cross(cut[j] - prev[j], cut[j + 1] - prev[j]);
                            if (up.y >= 0f) p.t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                            else p.t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                        }
                    prev = cut;
                }
                if (group < 0) group = GroupOf(t);
            }
            var holder = new GameObject("Windrows").transform;
            holder.SetParent(views != null && group >= 0 ? views[group].Full.transform : root, false);
            EmitModel(m, p, holder, "Windrows");
        }
    }

    /// Keeps a long tool's shaft from the hand down to the ground before its holder however the hand
    /// moves as they breathe, and its head (a scythe's blade, a rake's) the right way to them.
    public sealed class ToolPose : MonoBehaviour
    {
        Transform person, shaft, head;
        float length;
        bool scythe;

        public void Set(Transform who, Transform tool, Transform toolHead, float below, bool isScythe)
        {
            person = who; shaft = tool; head = toolHead; length = below; scythe = isScythe;
        }

        void LateUpdate()
        {
            if (shaft == null || person == null) return;
            var hand = shaft.position;
            float drop = Mathf.Max(0.1f, hand.y - person.position.y - 0.04f);
            float reach = Mathf.Sqrt(Mathf.Max(0.01f, length * length - drop * drop));
            var fwd = person.forward;
            var right = person.right;
            var ground = new Vector3(hand.x, person.position.y + 0.04f, hand.z) + fwd * reach * 0.92f + right * (scythe ? -0.12f : 0f) * 1f;
            var dir = (ground - hand).normalized;
            shaft.rotation = Quaternion.FromToRotation(Vector3.up, dir);
            // the blade out to the left of the mower, flat, its edge forward; the rake's head across
            head.rotation = scythe ? Quaternion.LookRotation(-right, Vector3.up) * Quaternion.Euler(0f, -15f, 0f)
                                   : Quaternion.LookRotation(fwd, Vector3.up);
        }
    }
}
