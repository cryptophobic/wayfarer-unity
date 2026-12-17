using UnityEngine;

namespace Wayfarer.View
{
    /// The working wood behind the oak wood (worldgen/woodland.py): the woodcutters' clearing with
    /// its stumps, a felled tree, the woodcutter's pile of logs and his chopping block with the axe
    /// in it, and the charcoal burner's earth-covered pit, smoking. Only for the eye: where each
    /// stands, and that it blocks the way, comes from the world file.
    public sealed partial class WorldView
    {
        static readonly string[] WoodlandKinds = { "stump", "felled log", "woodpile", "chopping block", "charcoal pit" };

        bool WoodlandProp(Transform parent, Wayfarer.World.PropJson prop, Vector3 at, Vector3 look, int seed)
        {
            if (System.Array.IndexOf(WoodlandKinds, prop.kind) < 0) return false;
            var holder = new GameObject(prop.kind).transform;
            holder.SetParent(parent, false);
            holder.position = at;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var turn = Quaternion.LookRotation(look);
            var kit = VillageKit.Load();
            var bark = new Color(0.33f, 0.24f, 0.16f);
            var cut = new Color(0.72f, 0.58f, 0.38f);
            var earth = new Color(0.42f, 0.35f, 0.27f);

            void Box(Vector3 c, Vector3 half, Vector3 euler, Color col) => m.Box(p, turn * c, half, turn * Quaternion.Euler(euler), col);
            void Log(Vector3 a, Vector3 b, float r) => m.Log(p, turn * a, turn * b, r, bark * (0.85f + R() * 0.3f), cut * (0.9f + R() * 0.2f));
            Transform Piece(string model, Vector3 local, Vector3 euler, float size)
            {
                var src = kit != null ? kit.Get(model) : null;
                if (src == null) return null;
                var t = Instantiate(src, holder, false).transform;
                Battle.HeldItems.Tint(t.gameObject);
                t.localRotation = turn * Quaternion.Euler(euler) * src.transform.localRotation;
                var b = MeshBounds(t);
                t.localScale *= size / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.y, b.size.z));
                t.position = holder.position + turn * local;
                b = MeshBounds(t);
                t.position += Vector3.up * (holder.position.y + local.y - b.min.y);
                return t;
            }
            void Chips(Vector3 around, float spread, int count)   // pale chips of wood on the ground
            {
                for (int k = 0; k < count; k++)
                    Box(around + new Vector3((R() - 0.5f) * spread, 0.01f, (R() - 0.5f) * spread), new Vector3(0.03f + R() * 0.02f, 0.006f, 0.015f),
                        new Vector3(0f, R() * 180f, 0f), cut * (0.85f + R() * 0.25f));
            }

            switch (prop.kind)
            {
                case "stump":
                {
                    var stump = Piece(R() < 0.4f ? "TreeStump_Moss" : "TreeStump", Vector3.zero, new Vector3(0f, R() * 360f, 0f), 0.55f + R() * 0.25f);
                    FreshCut(stump);
                    if (stump == null) Log(Vector3.zero, Vector3.up * 0.35f, 0.22f);   // no model: a plain cut stump
                    Chips(Vector3.zero, 1.1f, 5);
                    break;
                }
                case "felled log":
                {
                    // a tree down along the footprint (local x), limbed: a cut end, a few bough stumps
                    float len = prop.w * 0.95f;
                    var log = Piece(R() < 0.3f ? "WoodLog_Moss" : "WoodLog", Vector3.zero, Vector3.zero, len);
                    if (log != null)
                    {
                        var b = MeshBounds(log);
                        var across = turn * Vector3.right;
                        if (Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(across.x), 0f, Mathf.Abs(across.z)))) < Mathf.Max(b.size.x, b.size.z) * 0.8f)
                        {
                            log.RotateAround(holder.position, Vector3.up, 90f);   // lie along the footprint
                            b = MeshBounds(log);
                            log.position += holder.position - new Vector3(b.center.x, holder.position.y, b.center.z);
                        }
                    }
                    else Log(new Vector3(-len / 2f, 0.25f, 0f), new Vector3(len / 2f, 0.22f, 0f), 0.25f);
                    Chips(new Vector3(len / 2f, 0f, 0f), 1.2f, 10);   // where it was sawn through
                    break;
                }
                case "woodpile":
                {
                    // split logs stacked between two pairs of stakes, their cut ends to the front
                    float width = Mathf.Max(prop.w, prop.h) * 0.9f;
                    const float r = 0.065f, depth = 0.24f;
                    int rows = 5, per = Mathf.FloorToInt(width / (r * 2.1f));
                    for (int row = 0; row < rows; row++)
                    {
                        int n = per - (row == rows - 1 ? 2 + rng.Next(3) : 0);
                        for (int k = 0; k < n; k++)
                        {
                            float x = -width / 2f + r + k * r * 2.1f + (row % 2) * r * 0.5f;
                            float y = r + row * r * 1.8f;
                            float jut = (R() - 0.5f) * 0.06f;
                            Log(new Vector3(x, y, -depth + jut), new Vector3(x + (R() - 0.5f) * 0.02f, y, depth + jut), r * (0.85f + R() * 0.3f));
                        }
                    }
                    var stake = new Color(0.4f, 0.3f, 0.2f);
                    foreach (var sx in new[] { -width / 2f - 0.04f, width / 2f + 0.04f })
                    foreach (var sz in new[] { -depth * 0.6f, depth * 0.6f })
                        Box(new Vector3(sx, 0.3f, sz), new Vector3(0.025f, 0.3f, 0.025f), new Vector3(0f, 0f, (R() - 0.5f) * 6f), stake);
                    Box(new Vector3(0f, 0.6f, 0f), new Vector3(width / 2f + 0.06f, 0.02f, depth + 0.04f), new Vector3((R() - 0.5f) * 4f, 0f, 0f), new Color(0.42f, 0.36f, 0.27f));   // a bark lid against the rain
                    break;
                }
                case "chopping block":
                {
                    // a big round of a trunk with the axe driven into it, split logs about, chips everywhere
                    // (the axe is in the woodcutter's hands): a half-split round waits on top
                    var block = Piece("TreeStump", Vector3.zero, new Vector3(0f, R() * 360f, 0f), 0.55f);
                    FreshCut(block);
                    float top = block != null ? MeshBounds(block).max.y - holder.position.y : 0.45f;
                    if (block == null) Log(Vector3.zero, Vector3.up * 0.45f, 0.24f);
                    if (block != null && CutTop(block) is float cutY) top = cutY - holder.position.y;   // on the cut face itself
                    Log(new Vector3(0f, top - 0.02f, 0f), new Vector3(0f, top + 0.16f, 0f), 0.085f);
                    for (int k = 0; k < 4; k++)   // split halves lying by it
                    {
                        var a = new Vector3(0.45f + R() * 0.3f, 0.05f, (R() - 0.5f) * 0.8f);
                        var d = Quaternion.Euler(0f, R() * 180f, 0f) * new Vector3(0.22f, 0f, 0f);
                        Log(a - d, a + d, 0.05f);
                    }
                    Chips(Vector3.zero, 1.6f, 22);
                    break;
                }
                case "charcoal pit":
                {
                    // the stack of wood under earth and turf: a low dome, patches of turf, smoke from
                    // the vents at its foot and top, a glow in one vent; a rake leant against it
                    float rad = Mathf.Min(prop.w, prop.h) * 0.48f;
                    // a smooth heap of earth: a wide skirt where the earth was shovelled up, the dome, and a
                    // sooty crown a little off its middle; a few dark vents
                    float high = rad * 0.78f;
                    m.Egg(p, Vector3.zero, new Vector3(rad, high, rad * 0.94f), new Color(0.44f, 0.34f, 0.26f), 24, 10);   // warm brown: the forest's green light greens grey earth
                    // the chimney at its top: a dark mouth with a rim of earth, the smoke goes up from it
                    m.Egg(p, Vector3.up * (high - 0.04f), new Vector3(0.22f, 0.07f, 0.22f), earth * 0.8f, 12, 4);
                    m.Egg(p, Vector3.up * (high + 0.005f), new Vector3(0.13f, 0.03f, 0.13f), new Color(0.07f, 0.06f, 0.05f), 10, 3);
                    for (int k = 0; k < 3; k++)   // poles leant on it: to climb up and tend the chimney
                    {
                        float a = 2.2f + k * 0.35f + R() * 0.15f;
                        var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        // its top rests on the heap's skin, not through it
                        float up = 0.68f + R() * 0.08f;
                        var rest = dir * (rad * Mathf.Sqrt(1f - up * up) + 0.04f) + Vector3.up * (high * up);
                        Log(dir * (rad + 0.6f), rest, 0.035f);
                    }
                    // charcoal raked out on the side he works from, in a heap and strewn about it, not in a ring
                    float side = R() * Mathf.PI * 2f;
                    var heap = new Vector3(Mathf.Cos(side), 0f, Mathf.Sin(side)) * (rad + 0.45f);
                    for (int k = 0; k < 16; k++)
                    {
                        bool near = k < 9;
                        float a = side + (R() - 0.5f) * (near ? 0.5f : 2.2f);
                        float d = near ? 0f : rad + 0.15f + R() * 0.7f;
                        var bit = near ? heap + new Vector3((R() - 0.5f) * 0.3f, 0f, (R() - 0.5f) * 0.3f)
                                      : new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                        bit.y = 0.02f + (near ? R() * 0.05f : 0f);
                        float sz = 0.6f + R() * 0.6f;
                        Box(bit, new Vector3(0.05f, 0.03f, 0.035f) * sz, new Vector3(R() * 30f, R() * 180f, R() * 30f), new Color(0.1f, 0.09f, 0.08f));
                    }
                    var vent = new Vector3(rad * 0.86f, 0.1f, -rad * 0.4f);
                    Box(vent, new Vector3(0.07f, 0.05f, 0.07f), Vector3.zero, new Color(1f, 0.45f, 0.12f));   // embers in a vent
                    var light = new GameObject("Light");
                    light.transform.SetParent(holder, false);
                    light.transform.localPosition = turn * (vent + Vector3.up * 0.2f);
                    var l = light.AddComponent<Light>();
                    l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.25f); l.range = 2.5f; l.shadows = LightShadows.None;
                    light.AddComponent<Flicker>().intensity = 0.8f;
                    var soft = Own(SoftDot());
                    Smoke(holder, holder.position + Vector3.up * (rad * 0.78f + 0.05f), soft, 1.2f);
                    Smoke(holder, holder.position + turn * vent, soft, 0.6f);
                    {   // a wooden rake for the charcoal, lying by the heap: handle, head, teeth
                        float a = R() * Mathf.PI * 2f;
                        var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        var across = new Vector3(-dir.z, 0f, dir.x);
                        var start = dir * (rad + 0.35f) + across * 0.6f;
                        var head = start + across * 1.5f;
                        Log(start + Vector3.up * 0.03f, head + Vector3.up * 0.03f, 0.022f);
                        Log(head - dir * 0.22f + Vector3.up * 0.04f, head + dir * 0.22f + Vector3.up * 0.04f, 0.03f);
                        for (int k = 0; k < 6; k++)
                        {
                            var t = head + dir * (-0.18f + k * 0.072f) + Vector3.up * 0.04f;
                            Log(t, t + across * 0.09f - Vector3.up * 0.02f, 0.01f);
                        }
                    }
                    break;
                }
            }
            Finish(m, p, holder, prop.kind);
            return true;
        }

        /// The height of a stump model's cut face (its "Green" part), or null.
        static float? CutTop(Transform stump)
        {
            float? top = null;
            foreach (var r in stump.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null || !f.sharedMesh.isReadable) continue;
                var mats = r.sharedMaterials;
                var verts = f.sharedMesh.vertices;
                for (int sub = 0; sub < f.sharedMesh.subMeshCount && sub < mats.Length; sub++)
                {
                    if (mats[sub] == null || mats[sub].name != "Green") continue;
                    float sum = 0f; int n = 0;
                    foreach (int i in f.sharedMesh.GetTriangles(sub)) { sum += r.transform.TransformPoint(verts[i]).y; n++; }
                    if (n > 0) top = sum / n;
                }
            }
            return top;
        }

        /// A stump's cut face as wood, not grass (the model paints its top green).
        static void FreshCut(Transform stump)
        {
            if (stump == null) return;
            var block = new MaterialPropertyBlock();
            foreach (var r in stump.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || mats[i].name != "Green") continue;
                    r.GetPropertyBlock(block, i);
                    block.SetColor(BaseColorId, new Color(0.5f, 0.38f, 0.27f));
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        /// A person with a thing of the village kit in the right fist (an axe), steel where it is metal.
        void InHand(Transform person, string model, Vector3 grip)
        {
            var src = VillageKit.Load()?.Get(model);
            if (src == null) return;
            var before = new System.Collections.Generic.HashSet<Transform>(person.GetComponentsInChildren<Transform>(true));
            Battle.HeldItems.Hold(person, new Battle.Held(src, Battle.HeldHand.Right, Battle.HeldWay.Grip, 1f, grip, Vector3.up, Vector3.right));
            foreach (var t in person.GetComponentsInChildren<Transform>(true))
                if (!before.Contains(t) && t.parent != null && before.Contains(t.parent)) Steel(t.gameObject);
        }

        /// A find-spot "bird_nest": the nest up in the nearest tree, on the trunk's side toward the
        /// spot, the spot's name over it. False for any other spot.
        bool NestSpot(string name, Vector2Int tile, Transform holder, ref float top)
        {
            if (name != "bird_nest") return false;
            var w = World;
            holder.rotation = Quaternion.identity;
            var spot = holder.position;
            Vector3? trunk = null;
            float thick = 0.3f;   // from the trunk's middle out to its bark (an oak's is broad)
            float best = float.MaxValue;
            for (int y = tile.y - 4; y <= tile.y + 5; y++)
            for (int x = tile.x - 4; x <= tile.x + 5; x++)
            {
                if (!w.InBounds(x, y)) continue;
                var n = w.MaterialAt(x, y).Name;
                if (n is not ("tree" or "oak" or "pine")) continue;
                var (jx, jy) = Jitter(x, y);
                var at = w.ToWorld(x + 0.5f + jx, y + 0.5f + jy, Footing(x + 0.5f + jx, y + 0.5f + jy));
                float d = (at - spot).sqrMagnitude;
                if (d < best) { best = d; trunk = at; thick = n == "oak" ? 0.55f : 0.3f; }
            }
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(tile.x * 131 + tile.y * 7 + w.Seed);
            float R() => (float)rng.NextDouble();
            Vector3 nest;
            // up in the crown, on its side toward the spot, near the top: the camera looks down on
            // the trees, and anything under a crown is never seen
            Transform model = null;
            if (trunk is { } tr0)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!(t.name.StartsWith("CommonTree") || t.name.StartsWith("Pine"))) continue;
                    var d = t.position - tr0; d.y = 0f;
                    if (d.sqrMagnitude < 0.8f * 0.8f) { model = t; break; }
                }
            var leaves = model != null ? LeafPoints(model, MeshBounds(model).center.y) : null;
            if (trunk is { } tr && leaves != null && leaves.Count > 0)
            {
                var toward = spot - tr; toward.y = 0f;
                toward = toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.back;
                float bestScore = float.MinValue;
                var pick = leaves[0];
                foreach (var q in leaves)
                {
                    var out_ = q - tr; out_.y = 0f;
                    float score = q.y + Vector3.Dot(out_, toward) * 0.7f;
                    if (score > bestScore) { bestScore = score; pick = q; }
                }
                // on the leaves, not among them: as high as the crown round the spot
                float lid = pick.y;
                foreach (var q in leaves)
                {
                    var d = q - pick; d.y = 0f;
                    if (d.sqrMagnitude < 0.38f * 0.38f) lid = Mathf.Max(lid, q.y);
                }
                nest = new Vector3(pick.x, lid + 0.02f, pick.z) - spot;
            }
            else if (trunk is { } tr1)
            {
                var toward = spot - tr1; toward.y = 0f;
                toward = toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.forward;
                nest = tr1 + toward * (thick + 0.12f) + Vector3.up * (1.55f + R() * 0.25f) - spot;   // below the crown
                m.Log(p, tr1 - spot + Vector3.up * (nest.y - 0.25f), nest + toward * 0.25f - Vector3.up * 0.06f, 0.05f, new Color(0.34f, 0.25f, 0.17f), new Color(0.5f, 0.4f, 0.28f));
            }
            else nest = Vector3.up * 0.05f;   // no tree near: on the ground
            var twig = new Color(0.42f, 0.33f, 0.22f);
            for (int layer = 0; layer < 3; layer++)   // a ring of twigs, layer on layer, wider at the top
                for (int k = 0; k < 14; k++)
                {
                    float a = k * Mathf.PI * 2f / 14 + R() * 0.3f, rr = 0.16f + layer * 0.03f;
                    var c = nest + new Vector3(Mathf.Cos(a) * rr, 0.03f + layer * 0.035f, Mathf.Sin(a) * rr);
                    var d = new Vector3(-Mathf.Sin(a), (R() - 0.5f) * 0.3f, Mathf.Cos(a)) * (0.07f + R() * 0.03f);
                    m.Log(p, c - d, c + d, 0.012f, twig * (0.8f + R() * 0.4f), twig);
                }
            m.Egg(p, nest + Vector3.up * 0.04f, new Vector3(0.16f, 0.05f, 0.16f), new Color(0.3f, 0.24f, 0.16f), 10, 4);   // the hollow
            float eggs = R() * Mathf.PI * 2f;   // three eggs in the hollow, each a little apart
            for (int k = 0; k < 3; k++)
            {
                float a = eggs + k * 2.1f + R() * 0.3f, d = 0.04f + R() * 0.015f;
                m.Egg(p, nest + new Vector3(Mathf.Cos(a) * d, 0.09f, Mathf.Sin(a) * d), new Vector3(0.025f, 0.03f, 0.025f), new Color(0.72f, 0.84f, 0.86f), 14, 10);
            }
            for (int k = 0; k < 8; k++)   // small feathers, as they fell: on the rim, in the hollow, out on the leaves
            {
                float a = R() * Mathf.PI * 2f;
                int where = k < 4 ? 0 : k < 6 ? 1 : 2;
                float d = where == 0 ? 0.17f + R() * 0.07f : where == 1 ? R() * 0.1f : 0.3f + R() * 0.2f;
                float y = where == 0 ? 0.1f + R() * 0.03f : where == 1 ? 0.07f : 0.02f - R() * 0.03f;
                var at = nest + new Vector3(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d);
                var feather = R() < 0.5f ? new Color(0.88f, 0.86f, 0.8f) : new Color(0.55f, 0.47f, 0.38f);
                bool alongX = R() < 0.5f;   // a flat vane and a fine quill down its middle
                float len = 0.035f + R() * 0.025f;
                m.Egg(p, at, alongX ? new Vector3(len, 0.005f, 0.016f) : new Vector3(0.016f, 0.005f, len), feather, 8, 3);
                var quill = (alongX ? Vector3.right : Vector3.forward) * 0.06f;
                m.Log(p, at - quill, at + quill * 0.8f, 0.0035f, feather * 0.8f, feather);
            }
            Finish(m, p, holder, "bird nest");
            top = Mathf.Max(0.45f, nest.y + 0.4f);
            return true;
        }

        /// Smoke rising slowly from `at` and drifting off: soft grey puffs, growing as they go.
        void Smoke(Transform parent, Vector3 at, Texture2D tex, float strength)
        {
            Air(parent, "Smoke", at, new Vector3(0.25f, 0.1f, 0.25f), tex, false, Mathf.RoundToInt(30 * strength),
                (0.5f, 1.1f), (4f, 7f), new Color(0.62f, 0.62f, 0.6f, 0.45f), 0.05f, 0.25f);
            var ps = parent.GetComponentsInChildren<ParticleSystem>()[^1];
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);   // a light breeze
            vel.y = new ParticleSystem.MinMaxCurve(0.35f * strength, 0.6f * strength);
            vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
        }
    }
}
