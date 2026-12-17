using UnityEngine;

namespace Wayfarer.View
{
    /// The fisherman on the lake nearest the village (worldgen/fishery.py): his jetty is boards (the
    /// planks of BuildBoardwalk), he stands at its end with a rod, the line down to a float on the
    /// water; a rowboat lies along the jetty, tied to it; on the bank a rack of nets drying. Only for
    /// the eye: where each stands comes from the world file.
    public sealed partial class WorldView
    {
        static readonly string[] FisheryKinds = { "rowboat", "net rack" };

        bool FisheryProp(Transform parent, Wayfarer.World.PropJson prop, Vector3 at, Vector3 look, int seed)
        {
            if (System.Array.IndexOf(FisheryKinds, prop.kind) < 0) return false;
            var w = World;
            var holder = new GameObject(prop.kind).transform;
            holder.SetParent(parent, false);
            holder.position = at;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var turn = Quaternion.LookRotation(look);
            var rope = new Color(0.55f, 0.48f, 0.34f);
            if (prop.kind == "rowboat")
            {
                // on the water, its length along the jetty, the bow out toward the open water
                float tx = prop.x, ty = prop.y;   // no tiles of its own: a corner
                int cx = Mathf.Clamp((int)tx, 0, w.Width - 1), cy = Mathf.Clamp((int)ty, 0, w.Height - 1);
                float level = w.ElevationAt(cx, cy) - 0.07f;
                holder.position = w.ToWorld(tx, ty, level);
                var rot = turn * Quaternion.Euler(0f, (R() - 0.5f) * 10f, 0f);
                var rim = Vector3.up * 0.27f;
                Rowboat(m, p, rim, rot);
                // tied by the bow to a post of the jetty, on whichever side the boards are
                int boards = w.MaterialId("boards");
                var across = Vector3.Cross(Vector3.up, look);
                float sign = 1f;
                foreach (float sg in new[] { 1f, -1f })
                {
                    var probe = holder.position + across * sg * 1.5f;
                    var tile = w.ToTile(probe);
                    if (w.InBounds(tile.x, tile.y) && w.Tiles[w.Index(tile.x, tile.y)] == boards) { sign = sg; break; }
                }
                // the file puts it on the far edge of its row of water: into the row's middle
                holder.position += across * sign * 0.5f;
                var bow = rim + rot * new Vector3(0f, 0.1f, 1.1f);
                var post = new Vector3(0f, 0f, 0f) + look * 0.9f + across * sign * 0.52f;
                m.Box(p, post + Vector3.up * 0.15f, new Vector3(0.05f, 0.4f, 0.05f), Quaternion.Euler(3f, R() * 90f, -4f), Wood[4]);
                m.Log(p, bow, post + Vector3.up * 0.45f, 0.012f, rope, rope);
            }
            else   // "net rack": posts with a bar, a net hanging from it to dry, floats along its top
            {
                float span = Mathf.Max(prop.w, prop.h) - 0.4f, height = 1.6f;
                var along = Vector3.Cross(Vector3.up, look);   // the rack runs across the way it faces
                Vector3 A(float s, float y) => along * s + Vector3.up * y;
                int posts = span > 2f ? 3 : 2;
                for (int k = 0; k < posts; k++)
                {
                    float s = -span / 2f + span * k / (posts - 1);
                    m.Log(p, A(s, -0.1f), A(s + (R() - 0.5f) * 0.06f, height + 0.05f), 0.045f, Wood[4], Wood[2]);
                }
                m.Log(p, A(-span / 2f - 0.15f, height - 0.05f), A(span / 2f + 0.15f, height - 0.08f), 0.03f, Wood[1], Wood[2]);
                var net = new Color(0.24f, 0.22f, 0.18f);
                float NetY(float s) => 0.4f + 0.18f * (s * 2f / span) * (s * 2f / span);   // the hem sags in the middle
                const float mesh = 0.11f;
                for (float s = -span / 2f + 0.1f; s <= span / 2f - 0.1f; s += mesh)   // strands down
                {
                    float wave = Mathf.Sin(s * 5f) * 0.04f;
                    var a = A(s, height - 0.08f);
                    var b = A(s, NetY(s)) + look * wave;
                    m.Box(p, (a + b) * 0.5f, new Vector3(0.008f, (a - b).magnitude * 0.5f, 0.008f), Quaternion.FromToRotation(Vector3.up, a - b), net);
                }
                for (float y = height - 0.08f - mesh; y > NetY(span / 2f) + 0.02f; y -= mesh)   // and across
                    m.Box(p, A(0f, y) + look * Mathf.Sin(y * 7f) * 0.02f, new Vector3(span / 2f - 0.1f, 0.008f, 0.008f), turn, net);
                for (float s = -span / 2f + 0.2f; s < span / 2f - 0.1f; s += 0.32f)   // cork floats on the top line
                    m.Box(p, A(s, height - 0.16f) + look * 0.02f, new Vector3(0.05f, 0.035f, 0.025f), turn, new Color(0.72f, 0.6f, 0.4f));
                for (float s = -span / 2f + 0.2f; s < span / 2f - 0.1f; s += 0.3f)   // lead weights on the hem
                    m.Box(p, A(s, NetY(s)), new Vector3(0.025f, 0.02f, 0.02f), turn, new Color(0.3f, 0.3f, 0.32f));
            }
            EmitModel(m, p, holder, prop.kind);
            return true;
        }

        void EmitModel(SwampMeshes m, Pieces p, Transform holder, string name)
        {
            if (p.v.Count == 0) return;
            var mesh = Own(new Mesh { name = name });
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

        /// The fisherman's rod in his right hand, its line down to a float on the water before him.
        void FishingRod(Transform person, Vector3 look)
        {
            var w = World;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var cane = new Color(0.62f, 0.52f, 0.33f);
            m.Log(p, new Vector3(0f, -0.35f, 0f), new Vector3(0f, 1.2f, 0f), 0.018f, cane * 0.85f, cane);
            m.Log(p, new Vector3(0f, 1.2f, 0f), new Vector3(0f, 2.6f, 0f), 0.009f, cane, cane);
            var src = new GameObject("Fishing rod");
            src.SetActive(false);
            var mesh = Own(new Mesh { name = "Fishing rod" });
            mesh.SetVertices(p.v);
            mesh.SetUVs(0, p.uv);
            mesh.SetTriangles(p.t, 0);
            mesh.RecalculateNormals();
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(m.atlas.ToTexture()));
            src.AddComponent<MeshFilter>().sharedMesh = mesh;
            src.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var tip = new GameObject("Rod tip").transform;
            tip.SetParent(src.transform, false);
            tip.localPosition = new Vector3(0f, 2.6f, 0f);
            Battle.HeldItems.Hold(person, new Battle.Held(src, Battle.HeldHand.Right, Battle.HeldWay.Grip, 1f, Vector3.zero, Vector3.up, Vector3.right) { turn = new Vector3(0f, 0f, 0f) });
            Destroy(src);
            Transform held = null;
            foreach (var t in person.GetComponentsInChildren<Transform>(true))
                if (t.name == "Rod tip") held = t;
            if (held == null) return;
            held.parent.gameObject.SetActive(true);
            // the float: out before him on the water
            var spot = person.position + look * 2.8f;
            var tile = w.ToTile(spot);
            int tx = Mathf.Clamp(tile.x, 0, w.Width - 1), ty = Mathf.Clamp(tile.y, 0, w.Height - 1);
            spot.y = w.ElevationAt(tx, ty) - 0.07f;
            var bob = new SwampMeshes();
            var bp = bob.For(-1);
            bob.Egg(bp, Vector3.up * 0.02f, new Vector3(0.035f, 0.03f, 0.035f), new Color(0.75f, 0.2f, 0.12f));
            bob.Egg(bp, Vector3.up * 0.055f, new Vector3(0.02f, 0.025f, 0.02f), new Color(0.9f, 0.88f, 0.8f));
            var floatHolder = new GameObject("Float").transform;
            floatHolder.SetParent(person.parent, false);
            floatHolder.position = spot;
            EmitModel(bob, bp, floatHolder, "Float");
            var line = floatHolder.gameObject.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.widthMultiplier = 0.008f;
            line.sharedMaterial = Own(MakeMaterial(new Color(0.85f, 0.85f, 0.8f)));
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            floatHolder.gameObject.AddComponent<FishingLine>().Tie(held, floatHolder, look);

            // a bucket of water by his feet, for the catch
            var kit = VillageKit.Load();
            var src2 = kit != null ? kit.Get("Bucket_Wooden_1") : null;
            if (src2 == null) return;
            var side = Vector3.Cross(Vector3.up, look);
            var feet = person.position;
            var bucket = Instantiate(src2, person.parent, false).transform;
            Battle.HeldItems.Tint(bucket.gameObject);
            bucket.position = feet + side * 0.55f - look * 0.15f;
            bucket.rotation = Quaternion.Euler(0f, 37f, 0f) * bucket.rotation;
            var size = Bounds(bucket).size.magnitude;   // a wooden bucket, not a tub
            if (size > 1e-3f) bucket.localScale *= 0.5f / size;
            StandOn(bucket, feet.y);
            var b = Bounds(bucket);
            var wet = new SwampMeshes();
            var wp = wet.For(-1);
            wet.Disc(wp, Vector3.zero, Mathf.Min(b.extents.x, b.extents.z) * 0.82f, 0f, 0f, new Color(0.24f, 0.42f, 0.52f), 12);
            var water = new GameObject("Water in the bucket").transform;
            water.SetParent(bucket, true);
            water.position = new Vector3(b.center.x, b.max.y - 0.05f, b.center.z);
            water.rotation = Quaternion.identity;
            water.localScale = new Vector3(1f / bucket.lossyScale.x, 1f / bucket.lossyScale.y, 1f / bucket.lossyScale.z);
            EmitModel(wet, wp, water, "Water");
        }
    }

    /// Keeps a fishing line drawn from the rod's tip (it sways with the hand) down to the float.
    public sealed class FishingLine : MonoBehaviour
    {
        Transform tip, bob, rod;
        LineRenderer line;
        Vector3 aim;

        public void Tie(Transform rodTip, Transform floatAt, Vector3 look)
        {
            tip = rodTip;
            bob = floatAt;
            rod = rodTip.parent;
            aim = (look.normalized * 0.8f + Vector3.up * 0.55f).normalized;   // out over the water, up a little
            line = GetComponent<LineRenderer>();
        }

        void LateUpdate()
        {
            if (tip == null || line == null) return;
            // the hand moves as he breathes; the rod keeps pointing out over the water from it
            rod.rotation = Quaternion.FromToRotation(Vector3.up, aim);
            line.SetPosition(0, tip.position);
            line.SetPosition(1, bob.position + Vector3.up * 0.07f);
        }
    }
}
