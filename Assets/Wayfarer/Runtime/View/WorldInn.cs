using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.View
{
    /// The inn (its sign, what stands on its tables), and small things of the village built in code:
    /// water in a pail, sheaves on a wagon, stray straw at a field's edge. Only looks.
    public sealed partial class WorldView
    {
        /// The inn's sign: a board on an iron bracket by its door, out past the eaves, a foaming
        /// tankard on it and the place's name (as the find-spot is called, in the language on now).
        void InnSign(Transform parent)
        {
            var w = World;
            var inn = w.Buildings.Find(b => b.use == "inn");
            var spot = w.Spots.Find(s => s.Name == "inn");
            if (inn == null || spot == null) return;
            var look = Compass(inn.facing);
            var side = Vector3.Cross(Vector3.up, look);
            bool ns = inn.facing is "n" or "s";
            float deep = (ns ? inn.h : inn.w) / 2f, wide = (ns ? inn.w : inn.h) / 2f;
            var mid = w.ToWorld(inn.x + inn.w / 2f, inn.y + inn.h / 2f);
            var foot = mid + look * (deep + 1.05f) - side * (wide + 0.35f);   // a post by the corner, off the way to the door
            foot.y = GroundAt(foot);
            var holder = new GameObject("Inn sign").transform;
            holder.SetParent(parent, false);
            holder.SetPositionAndRotation(foot, Quaternion.LookRotation(look));
            var m = new SwampMeshes();
            var p = m.For(-1);
            var oak = new Color(0.40f, 0.27f, 0.16f);
            var iron = new Color(0.17f, 0.16f, 0.16f);
            m.Log(p, Vector3.down * 0.2f, Vector3.up * 2.75f, 0.075f, oak, oak * 1.3f);
            m.Log(p, new Vector3(-0.1f, 2.5f, 0f), new Vector3(1.35f, 2.5f, 0f), 0.05f, oak, oak * 1.3f);
            m.Log(p, new Vector3(0f, 2.0f, 0f), new Vector3(0.5f, 2.48f, 0f), 0.04f, oak, oak);
            foreach (float x in new[] { 0.36f, 1.08f }) m.Log(p, new Vector3(x, 2.5f, 0f), new Vector3(x, 2.3f, 0f), 0.012f, iron, iron);
            // the board, framed, a little arched; the tankard painted on both its faces
            var c = new Vector3(0.72f, 1.83f, 0f);
            m.Box(p, c, new Vector3(0.52f, 0.46f, 0.025f), Quaternion.identity, new Color(0.24f, 0.36f, 0.27f));
            foreach (float s in new[] { -1f, 1f })
            {
                m.Box(p, c + new Vector3(0f, s * 0.46f, 0f), new Vector3(0.56f, 0.03f, 0.04f), Quaternion.identity, oak * 1.15f);
                m.Box(p, c + new Vector3(s * 0.53f, 0f, 0f), new Vector3(0.03f, 0.48f, 0.04f), Quaternion.identity, oak * 1.15f);
                var at = c + new Vector3(-0.03f * s, 0.13f, s * 0.03f);
                var gold = new Color(0.88f, 0.64f, 0.22f);
                m.Box(p, at, new Vector3(0.13f, 0.16f, 0.012f), Quaternion.identity, gold);
                foreach (float y in new[] { -0.1f, 0.06f }) m.Box(p, at + new Vector3(0f, y, 0f), new Vector3(0.137f, 0.014f, 0.016f), Quaternion.identity, oak);
                foreach (var (x, y, r) in new[] { (-0.1f, 0.17f, 0.055f), (-0.02f, 0.2f, 0.065f), (0.07f, 0.185f, 0.06f), (0.125f, 0.15f, 0.04f) })
                    m.Egg(p, at + new Vector3(x, y, 0f), new Vector3(r, r * 0.85f, 0.016f), new Color(0.97f, 0.94f, 0.85f));
                foreach (var (x, y, hx, hy) in new[] { (0.18f, 0.08f, 0.05f, 0.016f), (0.18f, -0.08f, 0.05f, 0.016f), (0.222f, 0f, 0.016f, 0.096f) })
                    m.Box(p, at + new Vector3(x * s, y, 0f), new Vector3(hx, hy, 0.012f), Quaternion.identity, gold);
            }
            EmitModel(m, p, holder, "Sign");
            foreach (float s in new[] { -1f, 1f })
            {
                var t = new GameObject("Name", typeof(RectTransform));
                t.transform.SetParent(holder, false);
                t.transform.localPosition = c + new Vector3(0f, -0.24f, s * 0.032f);
                t.transform.localRotation = Quaternion.Euler(0f, s > 0f ? 180f : 0f, 0f);   // (text reads from its -z)
                var tmp = t.AddComponent<TMPro.TextMeshPro>();
                tmp.text = Capital(SpotName(spot));
                tmp.richText = false;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 0.5f;
                tmp.fontSizeMax = 2.4f;
                tmp.fontStyle = TMPro.FontStyles.Bold;
                tmp.alignment = TMPro.TextAlignmentOptions.Center;
                tmp.rectTransform.sizeDelta = new Vector2(0.94f, 0.3f);
                tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                tmp.color = new Color(0.97f, 0.88f, 0.62f);
            }
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        /// An inn's table laid: mugs at the places, a jug of ale and a bottle, a loaf cut on its
        /// board, cheese, a ring of sausage; each table its own way.
        void InnTable(VillageKit kit, Transform table, Transform parent, Vector3 look, int seed)
        {
            var b = Bounds(table);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var holder = new GameObject("On the inn's table").transform;
            holder.SetParent(parent, false);
            holder.SetPositionAndRotation(new Vector3(b.center.x, b.max.y, b.center.z), Quaternion.LookRotation(look));
            bool longX = Mathf.Abs(look.z) > 0.5f;
            float hx = (longX ? b.extents.x : b.extents.z) * 0.86f, hz = (longX ? b.extents.z : b.extents.x) * 0.8f;
            void Piece(string name, float x, float z, float size, float yaw)
            {
                var src = kit.Get(name);
                if (src == null) return;
                var t = Instantiate(src, holder, false).transform;
                Battle.HeldItems.Tint(t.gameObject);
                t.position = holder.TransformPoint(new Vector3(x, 0f, z));
                t.rotation = Quaternion.Euler(0f, yaw, 0f) * t.rotation;
                var tb = Bounds(t);
                float big = Mathf.Max(tb.size.x, tb.size.y, tb.size.z);
                if (big > 1e-3f) t.localScale *= size / big;
                StandOn(t, b.max.y);
            }
            // a mug at each place along both benches, one or two drunk up and gone
            foreach (float z in new[] { -0.72f, 0.72f })
                foreach (float x in new[] { -0.74f, -0.2f, 0.42f })
                    if (R() < 0.85f) Piece("Mug", (x + (R() - 0.5f) * 0.14f) * hx, z * hz, 0.15f, R() * 360f);
            Piece(R() < 0.5f ? "Bottle1" : "Bottle2", 0.8f * hx, -0.15f * hz, 0.3f, R() * 360f);
            var m = new SwampMeshes();
            var p = m.For(-1);
            var wood = new Color(0.63f, 0.47f, 0.29f);
            var crust = new Color(0.66f, 0.41f, 0.19f);
            float side = rng.Next(2) == 0 ? 1f : -1f;
            // the loaf on its board, two slices off it, the knife by
            var bread = new Vector3(-0.42f * side * hx, 0f, 0.02f);
            m.Box(p, bread + Vector3.up * 0.012f, new Vector3(0.2f, 0.012f, 0.115f), Quaternion.identity, wood);
            m.Egg(p, bread + new Vector3(-0.05f, 0.075f, 0f), new Vector3(0.12f, 0.06f, 0.08f), crust);
            foreach (float x in new[] { 0.1f, 0.14f })
                m.Box(p, bread + new Vector3(x, 0.036f + (x - 0.1f) * 0.3f, 0.005f), new Vector3(0.05f, 0.011f, 0.055f), Quaternion.Euler(0f, 12f, x > 0.12f ? 14f : 0f), new Color(0.90f, 0.78f, 0.56f));
            m.Box(p, bread + new Vector3(0.02f, 0.028f, 0.095f), new Vector3(0.075f, 0.003f, 0.011f), Quaternion.Euler(0f, 8f, 0f), new Color(0.7f, 0.72f, 0.74f));
            // the jug, its handle, ale in it
            var jug = new Vector3(0.18f * side * hx, 0f, -0.04f);
            var clay = new Color(0.57f, 0.34f, 0.22f);
            m.Egg(p, jug + Vector3.up * 0.11f, new Vector3(0.1f, 0.115f, 0.1f), clay);
            m.Log(p, jug + Vector3.up * 0.19f, jug + Vector3.up * 0.29f, 0.052f, clay * 0.95f, new Color(0.72f, 0.46f, 0.14f));
            m.Log(p, jug + new Vector3(0.045f, 0.27f, 0f), jug + new Vector3(0.12f, 0.23f, 0f), 0.013f, clay * 0.85f, clay);
            m.Log(p, jug + new Vector3(0.12f, 0.23f, 0f), jug + new Vector3(0.095f, 0.12f, 0f), 0.013f, clay * 0.85f, clay);
            // cheese with a wedge out of it, or a ring of sausage
            var plate = new Vector3(0.52f * side * hx, 0f, 0.05f);
            m.Log(p, plate, plate + Vector3.up * 0.016f, 0.12f, wood * 0.85f, wood * 0.95f);
            if (rng.Next(2) == 0)
            {
                m.Log(p, plate + Vector3.up * 0.016f, plate + Vector3.up * 0.075f, 0.085f, new Color(0.85f, 0.62f, 0.24f), new Color(0.96f, 0.84f, 0.5f));
                m.Box(p, plate + new Vector3(0.1f, 0.04f, 0.04f), new Vector3(0.03f, 0.024f, 0.02f), Quaternion.Euler(0f, 35f, 0f), new Color(0.96f, 0.84f, 0.5f));
            }
            else
                for (int k = 0; k < 11; k++)
                {
                    float a = k * 0.5f, c = (k + 1) * 0.5f;
                    m.Log(p, plate + new Vector3(Mathf.Cos(a) * 0.07f, 0.036f, Mathf.Sin(a) * 0.07f), plate + new Vector3(Mathf.Cos(c) * 0.07f, 0.036f, Mathf.Sin(c) * 0.07f), 0.02f, new Color(0.48f, 0.2f, 0.13f), new Color(0.48f, 0.2f, 0.13f));
                }
            EmitModel(m, p, holder, "Food");
        }

        /// Water in a wooden pail, a hand below its rim and inside its staves (measured off the kit's
        /// bucket: the rim's inside is 0.14 of a pail 0.3 high; its bounds are the handle's, wider).
        void PailWater(Transform pail)
        {
            float k = 0f;
            Transform body = null;
            foreach (var f in pail.GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh != null && f.name.StartsWith("Bucket")) { body = f.transform; k = f.transform.lossyScale.y / 100f; }
            if (body == null) return;
            var m = new SwampMeshes();
            var p = m.For(-1);
            m.Disc(p, Vector3.zero, 0.145f * k, 0f, 0f, new Color(0.24f, 0.40f, 0.48f), 14);
            var water = new GameObject("Water in the bucket").transform;
            water.SetParent(pail.parent, false);
            water.position = new Vector3(body.position.x, Bounds(pail).min.y + 0.215f * k, body.position.z);
            EmitModel(m, p, water, "Water");
        }

        readonly List<(Mesh mesh, Material mat)> sheaves = new();

        /// Wheat as it comes off the field: sheaves, each bound about its waist, lying in rows with
        /// the ears to the middle, the next row across the top of the one below.
        void Sheaves(Transform holder, float width, float length, System.Random rng, System.Func<Vector3, float?> floor)
        {
            float R() => (float)rng.NextDouble();
            while (sheaves.Count < 3) sheaves.Add(Sheaf(sheaves.Count * 131 + 9));
            const float thick = 0.2f;      // a lying sheaf's height, pressed by its neighbours
            for (int layer = 0; layer < 3; layer++)
            {
                float wide = width * (1f - layer * 0.2f), deep = length * (1f - layer * 0.12f);
                int across = Mathf.Max(1, Mathf.FloorToInt(wide / 0.27f)), along = Mathf.Max(1, Mathf.RoundToInt(deep / 0.62f));
                for (int i = 0; i < along; i++)
                    for (int j = 0; j < across; j++)
                    {
                        var spot = new Vector3(((j + 0.5f) / across - 0.5f) * wide + (R() - 0.5f) * 0.05f, 0f, ((i + 0.5f) / along - 0.5f) * deep + (R() - 0.5f) * 0.08f);
                        // on the boards where it lies (a wagon rests on its shafts: its floor slopes)
                        var world = holder.TransformPoint(spot);
                        if (floor(world) is not { } under) continue;
                        var (mesh, mat) = sheaves[rng.Next(sheaves.Count)];
                        var go = new GameObject("Sheaf");
                        go.transform.SetParent(holder, false);
                        go.transform.position = new Vector3(world.x, under + 0.12f + layer * thick + R() * 0.03f, world.z);
                        bool turned = i < along / 2f;
                        go.transform.localRotation = Quaternion.Euler((R() - 0.5f) * 10f, (turned ? 0f : 180f) + (R() - 0.5f) * 22f, R() * 360f);
                        go.transform.localScale = Vector3.one * (0.92f + 0.16f * R());
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    }
            }
        }

        /// One sheaf along +z, its ears at +z: straws drawn in at the band, spread at both ends.
        (Mesh, Material) Sheaf(int seed)
        {
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var straw = new Color(0.80f, 0.56f, 0.21f);   // the field's own gold, a little drier
            m.Log(p, new Vector3(0f, 0f, -0.34f), new Vector3(0f, 0f, 0.24f), 0.07f, straw * 0.72f, straw * 0.6f);
            for (int k = 0; k < 84; k++)
            {
                float a = R() * Mathf.PI * 2f, r = 0.45f + 0.55f * Mathf.Sqrt(R());
                var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var tint = straw * (0.74f + 0.1f * rng.Next(5));
                Vector3 butt = o * r * 0.125f + Vector3.back * (0.33f + R() * 0.1f), waist = o * r * 0.078f + Vector3.back * 0.04f,
                        neck_ = o * r * (0.12f + 0.05f * R()) + Vector3.forward * (0.18f + R() * 0.16f);
                m.Log(p, butt, waist, 0.0048f, tint, tint * 1.1f);
                m.Log(p, waist, neck_, 0.0042f, tint, tint);
                // the ear: fat in the middle, bowed outward, its beard beyond it
                var way = ((neck_ - waist).normalized + o * (0.15f + 0.45f * R())).normalized;
                var gold = new Color(0.90f, 0.62f, 0.22f) * (0.8f + 0.1f * rng.Next(4));
                Vector3 mid = neck_ + way * 0.05f, tip = neck_ + (way + o * 0.15f).normalized * 0.115f;
                m.Log(p, neck_, mid, 0.0125f, gold, gold);
                m.Log(p, mid, tip, 0.010f, gold * 1.08f, gold);
                if (k % 2 == 0) m.Log(p, tip, tip + way * 0.06f + o * 0.015f, 0.0025f, gold * 1.15f, gold);
            }
            for (int k = 0; k < 10; k++)   // the band, twisted of the same straw
            {
                float a = k * Mathf.PI * 0.2f, b = (k + 1) * Mathf.PI * 0.2f;
                m.Log(p, new Vector3(Mathf.Cos(a) * 0.083f, Mathf.Sin(a) * 0.083f, -0.04f), new Vector3(Mathf.Cos(b) * 0.083f, Mathf.Sin(b) * 0.083f, -0.04f), 0.013f, new Color(0.62f, 0.45f, 0.2f), straw);
            }
            var mesh = Own(new Mesh { name = "Sheaf", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
            mesh.SetVertices(p.v);
            mesh.SetUVs(0, p.uv);
            mesh.SetTriangles(p.t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(m.atlas.ToTexture()));
            return (mesh, mat);
        }

        /// Straw left lying at a field's edge, being raked together.
        void StrayStraw(Transform parent, Vector3 at, int seed)
        {
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var straw = new Color(0.84f, 0.68f, 0.35f);
            var go = new GameObject("Stray straw").transform;
            go.SetParent(parent, false);
            go.position = new Vector3(at.x, GroundAt(at), at.z);
            m.Mound(p, Vector3.zero, 0.42f, 0.13f, straw * 0.85f, rng);
            for (int k = 0; k < 90; k++)
            {
                float a = R() * Mathf.PI * 2f, r = Mathf.Sqrt(R()) * 0.75f, turn = R() * Mathf.PI * 2f;
                var c = new Vector3(Mathf.Cos(a) * r, 0.02f + 0.14f * Mathf.Max(0f, 1f - r / 0.42f), Mathf.Sin(a) * r);
                var d = new Vector3(Mathf.Cos(turn), 0.12f * (R() - 0.3f), Mathf.Sin(turn)) * (0.07f + 0.09f * R());
                m.Log(p, c - d, c + d, 0.0065f, straw * (0.82f + 0.1f * rng.Next(4)), straw);
            }
            EmitModel(m, p, go, "Straw");
        }
    }
}
