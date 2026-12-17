using UnityEngine;

namespace Wayfarer.View
{
    /// The oak wood at a fat village's gate (its oaks are the world file's "oak" tiles): under each
    /// oak last year's leaves and acorns, and here and there the turf torn up where the swine have
    /// been rooting for them. All only for the eye, on open ground: nothing here blocks.
    public sealed partial class WorldView
    {
        void BuildOakwood()
        {
            var w = World;
            int oak = -1;
            for (int i = 0; i < w.Materials.Length; i++)
                if (w.Materials[i].Name == "oak") oak = i;
            if (oak < 0) return;
            var m = new SwampMeshes();
            var holder = Holder(root, "Oak wood");
            bool Open(int x, int y)   // grass under the crowns, not the paths
            {
                if (!w.InBounds(x, y)) return false;
                var n = w.MaterialAt(x, y).Name;
                return n == "grass" || n == "flowers";
            }
            Color[] leaves =
            {
                new(0.62f, 0.45f, 0.18f), new(0.55f, 0.32f, 0.15f), new(0.45f, 0.32f, 0.17f), new(0.52f, 0.48f, 0.25f),
            };
            var earth = new Color(0.38f, 0.28f, 0.18f);
            for (int t = 0; t < w.Tiles.Length; t++)
            {
                if (w.Tiles[t] != oak) continue;
                int ox = t % w.Width, oy = t / w.Width;
                var rng = new System.Random(w.Seed * 31 + t);
                float R() => (float)rng.NextDouble();
                var p = m.For(tileGroup != null ? tileGroup[t] : -1);
                Vector3 On(float tx, float ty, float up) => w.ToWorld(tx, ty, Footing(tx, ty) + up);
                bool Spot(float radius, float inner, out float tx, out float ty)
                {
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        float a = R() * Mathf.PI * 2f, d = inner + Mathf.Sqrt(R()) * (radius - inner);
                        tx = ox + 0.5f + Mathf.Cos(a) * d;
                        ty = oy + 0.5f + Mathf.Sin(a) * d;
                        if (Open(Mathf.FloorToInt(tx), Mathf.FloorToInt(ty))) return true;
                    }
                    tx = ty = 0f;
                    return false;
                }
                // last year's leaves, thickest near the trunk
                for (int k = 0; k < 90; k++)
                {
                    if (!Spot(3.4f, 0.4f, out var tx, out var ty)) continue;
                    m.Disc(p, On(tx, ty, 0.01f + R() * 0.006f), 0.035f + R() * 0.025f, R() * 6.3f, 0f,
                           leaves[rng.Next(leaves.Length)] * (0.85f + R() * 0.3f), 5);
                }
                // acorns: a nut, most in their cup (a shade larger than life, else no eye finds them)
                for (int k = 0; k < 18; k++)
                {
                    if (!Spot(3f, 0.5f, out var tx, out var ty)) continue;
                    var at = On(tx, ty, 0.03f);
                    var nut = Color.Lerp(new Color(0.66f, 0.5f, 0.24f), new Color(0.55f, 0.5f, 0.22f), R());
                    m.Egg(p, at, new Vector3(0.032f, 0.045f, 0.032f), nut, 6, 4);
                    if (R() < 0.7f)   // most still in their cup
                        m.Egg(p, at + Vector3.up * 0.032f, new Vector3(0.037f, 0.02f, 0.037f), new Color(0.45f, 0.36f, 0.22f), 6, 3);
                }
                // where the swine have been: a patch of torn-up earth with clods and bits of turf
                if (R() < 0.65f)
                {
                    int patches = 1 + (R() < 0.4f ? 1 : 0);
                    for (int k = 0; k < patches; k++)
                    {
                        if (!Spot(3.6f, 1.8f, out var cx, out var cy)) continue;
                        float size = 0.6f + R() * 0.5f;
                        for (int b = 0; b < 6; b++)   // overlapping low lumps make a ragged patch
                        {
                            float a = R() * Mathf.PI * 2f, d = R() * size * 0.7f;
                            float tx = cx + Mathf.Cos(a) * d, ty = cy + Mathf.Sin(a) * d;
                            if (!Open(Mathf.FloorToInt(tx), Mathf.FloorToInt(ty))) continue;
                            m.Mound(p, On(tx, ty, -0.015f), 0.25f + R() * 0.2f, 0.04f + R() * 0.02f, earth * (0.9f + R() * 0.25f), rng);
                        }
                        for (int c = 0; c < 14; c++)
                        {
                            float a = R() * Mathf.PI * 2f, d = Mathf.Sqrt(R()) * size;
                            float tx = cx + Mathf.Cos(a) * d, ty = cy + Mathf.Sin(a) * d;
                            if (!Open(Mathf.FloorToInt(tx), Mathf.FloorToInt(ty))) continue;
                            float r = 0.03f + R() * 0.035f;
                            m.Egg(p, On(tx, ty, r * 0.4f), new Vector3(r, r * 0.6f, r * 0.9f), earth * (0.8f + R() * 0.4f), 6, 4);
                        }
                        for (int c = 0; c < 6; c++)   // turf turned over at the edge, green side up or roots up
                        {
                            float a = R() * Mathf.PI * 2f, d = size * (0.8f + R() * 0.4f);
                            float tx = cx + Mathf.Cos(a) * d, ty = cy + Mathf.Sin(a) * d;
                            if (!Open(Mathf.FloorToInt(tx), Mathf.FloorToInt(ty))) continue;
                            var col = R() < 0.6f ? new Color(0.33f, 0.42f, 0.2f) : new Color(0.4f, 0.31f, 0.2f);
                            m.Box(p, On(tx, ty, 0.04f), new Vector3(0.1f + R() * 0.06f, 0.025f, 0.07f),
                                  Quaternion.Euler((R() - 0.5f) * 50f, R() * 360f, (R() - 0.5f) * 50f), col);
                        }
                    }
                }
            }
            if (m.byGroup.Count == 0) return;
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, Own(m.atlas.ToTexture()));
            foreach (var (g, p) in m.byGroup)
            {
                if (p.v.Count == 0) continue;
                var mesh = Own(new Mesh { name = $"Oak wood {g}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
                mesh.SetVertices(p.v);
                mesh.SetUVs(0, p.uv);
                mesh.SetTriangles(p.t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var go = new GameObject(mesh.name);
                go.transform.SetParent(views != null && g >= 0 ? views[g].Full.transform : holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }
    }
}
