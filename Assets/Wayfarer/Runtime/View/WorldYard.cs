using UnityEngine;

namespace Wayfarer.View
{
    /// Things of a yard with no model in the kits, made of boxes here: the privy in the yard's far
    /// corner, the dung heap by the byre, the peg a cow is tied to. Where they stand is the world
    /// file's (village.json furnish); they block like any prop.
    public sealed partial class WorldView
    {
        void YardThing(string kind, Vector3 at, Vector3 look, Transform parent, int seed)
        {
            var holder = new GameObject(kind == "outhouse" ? "Outhouse" : "Dung heap").transform;
            holder.SetParent(parent, false);
            holder.position = at;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var turn = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.back);
            if (kind == "outhouse") Outhouse(m, p, turn, R);
            else DungHeap(m, p, turn, R, rng);
            Emit(holder, m, p, kind);
        }

        /// A privy: a narrow box of grey planks, a lean-to roof, a door to the yard with a little
        /// diamond cut in it.
        static void Outhouse(SwampMeshes m, Pieces p, Quaternion turn, System.Func<float> R)
        {
            var wood = new Color(0.47f, 0.42f, 0.35f);
            var dark = new Color(0.2f, 0.17f, 0.14f);
            const float half = 0.38f, high = 0.95f;
            m.Box(p, Vector3.up * high, new Vector3(half, high, half), turn, wood);
            for (int k = -2; k <= 2; k++)   // the gaps between the planks, on both sides
            {
                m.Box(p, turn * new Vector3(half + 0.003f, high, k * 0.15f), new Vector3(0.004f, high, 0.008f), turn, dark);
                m.Box(p, turn * new Vector3(-half - 0.003f, high, k * 0.15f), new Vector3(0.004f, high, 0.008f), turn, dark);
            }
            // the door, a little out from the front, a shade darker, its diamond high up
            var door = Color.Lerp(wood, new Color(0.38f, 0.3f, 0.22f), 0.5f + R() * 0.3f);
            m.Box(p, turn * new Vector3(0f, 0.82f, half + 0.02f), new Vector3(0.27f, 0.8f, 0.02f), turn, door);
            m.Box(p, turn * new Vector3(0f, 1.38f, half + 0.042f), new Vector3(0.05f, 0.05f, 0.004f), turn * Quaternion.Euler(0f, 0f, 45f), dark);
            m.Box(p, turn * new Vector3(0.2f, 0.85f, half + 0.05f), new Vector3(0.02f, 0.035f, 0.015f), turn, dark);   // the latch
            // the roof, sloping down to the back
            var roof = Color.Lerp(new Color(0.36f, 0.3f, 0.24f), new Color(0.3f, 0.32f, 0.24f), R());
            m.Box(p, turn * new Vector3(0f, 2f, 0.02f), new Vector3(half + 0.12f, 0.035f, half + 0.16f), turn * Quaternion.Euler(-12f, 0f, 0f), roof);
            m.Box(p, turn * new Vector3(0f, 0.04f, half + 0.12f), new Vector3(0.18f, 0.04f, 0.1f), turn, new Color(0.45f, 0.44f, 0.4f));   // a stone for a step
        }

        /// The dung heap: dark mounds with straw through them, a pitchfork stuck in.
        static void DungHeap(SwampMeshes m, Pieces p, Quaternion turn, System.Func<float> R, System.Random rng)
        {
            var dung = new Color(0.24f, 0.17f, 0.1f);
            m.Mound(p, turn * new Vector3(-0.35f, 0f, 0f), 0.55f, 0.5f, dung, rng);
            m.Mound(p, turn * new Vector3(0.4f, 0f, 0.05f), 0.45f, 0.38f, dung * 1.15f, rng);
            var straw = new Color(0.72f, 0.62f, 0.36f);
            for (int k = 0; k < 14; k++)
            {
                var at = turn * new Vector3((R() - 0.5f) * 1.5f, 0.12f + R() * 0.3f, (R() - 0.5f) * 0.7f);
                m.Box(p, at, new Vector3(0.006f, 0.006f, 0.09f + R() * 0.06f), Quaternion.Euler((R() - 0.5f) * 40f, R() * 180f, 0f), straw * (0.8f + R() * 0.3f));
            }
            // the fork, leaning into the heap
            var lean = turn * Quaternion.Euler(-25f, 20f, 0f);
            var foot = turn * new Vector3(0.45f, 0.25f, 0.1f);
            var handle = new Color(0.5f, 0.38f, 0.24f);
            m.Box(p, foot + lean * new Vector3(0f, 0.65f, 0f), new Vector3(0.015f, 0.6f, 0.015f), lean, handle);
            for (int k = -1; k <= 1; k++)
                m.Box(p, foot + lean * new Vector3(k * 0.05f, 0f, 0f), new Vector3(0.006f, 0.1f, 0.006f), lean, new Color(0.35f, 0.35f, 0.36f));
        }

        /// The peg a tethered cow is tied to, and the rope to her head.
        void Tether(Vector3 at, Vector3 look, Transform parent, int seed)
        {
            var holder = new GameObject("Tether").transform;
            holder.SetParent(parent, false);
            holder.position = at;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var dir = look.sqrMagnitude > 0.01f ? look.normalized : Vector3.back;
            var side = Vector3.Cross(Vector3.up, dir);
            var peg = dir * 1.25f + side * 0.35f;
            m.Box(p, peg + Vector3.up * 0.25f, new Vector3(0.03f, 0.25f, 0.03f), Quaternion.Euler(0f, seed % 90, 0f), new Color(0.42f, 0.32f, 0.2f));
            var head = dir * (0.75f * animalScale) + Vector3.up * (0.55f * animalScale);
            var a = peg + Vector3.up * 0.42f;
            var mid = (a + head) / 2f - Vector3.up * 0.08f;   // the rope sags
            foreach (var (from, to) in new[] { (a, mid), (mid, head) })
                m.Box(p, (from + to) / 2f, new Vector3(0.008f, 0.008f, Vector3.Distance(from, to) / 2f), Quaternion.LookRotation(to - from), new Color(0.55f, 0.47f, 0.32f));
            Emit(holder, m, p, "tether");
        }

        void Emit(Transform holder, SwampMeshes m, Pieces p, string name)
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
    }
}
