using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// Tufts of grass, clover, flowers and small stones over the open ground, so a meadow is not
    /// one flat colour: the nature kit's Grass, Flowers and Rubble models, scattered by the tile's
    /// own seed. There are tens of thousands of them, so they are no objects: GroundCoverDraw draws
    /// each model's mesh instanced, a batch per piece of the map, only where that piece is in
    /// sight (its region's full view under the fog of war).
    public sealed partial class WorldView
    {
        [Header("Трава и мелочь на земле")]
        [Tooltip("Пучки травы, клевер, цветы и камешки на открытой земле.")]
        [SerializeField] bool groundCover = true;
        [Tooltip("Сколько пучков травы на клетку луга в среднем (густота).")]
        [Range(0f, 24f)] [SerializeField] float grassPerTile = 10f;
        [Tooltip("Насколько густота гуляет пятнами: 0 — ровный ковёр, 1 — проплешины и заросли.")]
        [Range(0f, 1f)] [SerializeField] float grassPatchiness = 0.6f;
        [Tooltip("Цветочные пятна: доля луга под ними (на цветочной поляне — почти вся).")]
        [Range(0f, 1f)] [SerializeField] float flowerPatches = 0.12f;
        [Tooltip("Камешки: доля клеток с горсткой (и у дорог).")]
        [Range(0f, 1f)] [SerializeField] float coverStones = 0.05f;
        [Tooltip("Размер пучков (1 — как в наборе).")]
        [Range(0.3f, 2f)] [SerializeField] float coverSize = 0.8f;
        [Tooltip("Оттенок травы на земле: ближе к цвету луга — трава сливается с землёй, как настоящая.")]
        [SerializeField] Color grassTint = new(0.55f, 0.66f, 0.42f);
        [Tooltip("Насколько отличаются соседние пятна травы по цвету (светлее / темнее).")]
        [Range(0f, 0.4f)] [SerializeField] float grassShades = 0.14f;

        const int CoverChunk = 12;   // tiles a side of one draw batch: the camera skips those out of view

        void BuildGroundCover(PropKind[] model, bool[] rim)
        {
            if (!groundCover || people == null || people.nature == null) return;
            var nature = people.nature;
            var w = World;
            int grass = w.MaterialId("grass"), flowers = w.MaterialId("flowers"), dirt = w.MaterialId("dirt");
            var parts = new Dictionary<GameObject, Part[]>();
            var batches = new Dictionary<(int group, int chunk, Mesh mesh, int sub, Material mat, int shade), List<Matrix4x4>>();
            int cols = (w.Width + CoverChunk - 1) / CoverChunk;

            GameObject[] Models(PropKind kind, params string[] names)
            {
                var set = nature.sets.Find(s => s.kind == kind && s.models.Length > 0 && s.models[0] != null);
                if (set == null) return Array.Empty<GameObject>();
                var picked = Array.FindAll(set.models, m => m != null && Array.IndexOf(names, m.name) >= 0);
                return picked.Length > 0 ? picked : Array.FindAll(set.models, m => m != null);
            }
            var shortGrass = Models(PropKind.Grass, "Grass_Common_Short");
            var tallGrass = Models(PropKind.Grass, "Grass_Common_Tall");
            var dryGrass = Models(PropKind.Grass, "Grass_Wispy_Short", "Grass_Wispy_Tall");
            var blooms = Models(PropKind.Flowers, "Flower_3_Group", "Flower_4_Group");
            var clover = Models(PropKind.Flowers, "Clover_1", "Clover_2");
            var stones = Models(PropKind.Rubble);

            // one piece at (px, py) in tile coordinates, `height` tall
            void Put(GameObject[] models, float px, float py, float height, System.Random rng, int shade)
            {
                if (models.Length == 0) return;
                var prefab = models[rng.Next(models.Length)];
                if (!parts.TryGetValue(prefab, out var ps)) parts[prefab] = ps = Parts(prefab);
                if (ps.Length == 0) return;
                float k = ps[0].Height > 0.001f ? height / ps[0].Height : 1f;
                var at = w.ToWorld(px, py, Surface(px, py)) + Vector3.up * (-ps[0].Bottom * k - height * 0.08f);
                // a little leaning, wider or narrower: no two tufts alike
                float wide = 0.8f + 0.5f * (float)rng.NextDouble();
                var place = Matrix4x4.TRS(at, Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 14f, (float)rng.NextDouble() * 360f, 0f),
                                          new Vector3(k * wide, k, k * wide));
                int tx = Mathf.Clamp((int)px, 0, w.Width - 1), ty = Mathf.Clamp((int)py, 0, w.Height - 1);
                int group = views != null ? tileGroup[w.Index(tx, ty)] : -1;
                int chunk = ty / CoverChunk * cols + tx / CoverChunk;
                foreach (var p in ps)
                    for (int s = 0; s < p.Materials.Length && s < p.Mesh.subMeshCount; s++)
                    {
                        var key = (group, chunk, p.Mesh, s, p.Materials[s], shade);
                        if (!batches.TryGetValue(key, out var list)) batches[key] = list = new List<Matrix4x4>();
                        list.Add(place * p.Local);
                    }
            }

            float size = coverSize;
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int t = w.Index(x, y), m = w.Tiles[t];
                if (rim[t] || model[m] != PropKind.None || (shore != null && shore[t])) continue;
                var rng = new System.Random(t * 97 + w.Seed * 13 + 5);
                float R() => (float)rng.NextDouble();
                if (m == grass || m == flowers)
                {
                    // patches: thick here, thin there; the shade follows a slower noise of its own
                    float n = Mathf.PerlinNoise(x * 0.11f + 3.1f, y * 0.11f + 7.7f) * 0.7f + Mathf.PerlinNoise(x * 0.37f, y * 0.37f) * 0.3f;
                    float thick = Mathf.Lerp(1f, Mathf.Clamp01(n * 1.9f - 0.35f) * 1.6f, grassPatchiness);
                    int shade = Mathf.Clamp(Mathf.FloorToInt(Mathf.PerlinNoise(x * 0.06f + 11f, y * 0.06f + 5f) * 3.4f - 0.2f), 0, 2);
                    // trodden thin next to a road
                    if (NextTo(w, x, y, dirt)) thick *= 0.45f;
                    int tufts = Mathf.FloorToInt(grassPerTile * thick + R());
                    for (int i = 0; i < tufts; i++)
                    {
                        float px = x + R(), py = y + R();
                        float r = R();
                        if (r < 0.06f + 0.1f * (1f - n)) Put(dryGrass, px, py, (0.22f + 0.12f * R()) * size, rng, shade);
                        else if (r < 0.22f + 0.25f * thick) Put(tallGrass, px, py, (0.28f + 0.16f * R()) * size, rng, shade);
                        else Put(shortGrass, px, py, (0.16f + 0.1f * R()) * size, rng, shade);
                    }
                    // flowers in clumps where their own noise is high; clover in low wet hollows
                    float bloom = Mathf.PerlinNoise(x * 0.17f + 41f, y * 0.17f + 13f);
                    float cut = 1f - (m == flowers ? Mathf.Max(0.75f, flowerPatches) : flowerPatches) * 0.6f;
                    if (bloom > cut)
                    {
                        int count = 2 + (int)((bloom - cut) / (1f - cut) * 6f);
                        float cx = x + R(), cy = y + R();
                        for (int i = 0; i < count; i++)
                            Put(blooms, cx + (R() - 0.5f) * 0.7f, cy + (R() - 0.5f) * 0.7f, (0.2f + 0.1f * R()) * size, rng, 0);
                    }
                    else if (n < 0.35f && R() < 0.25f)
                        Put(clover, x + R(), y + R(), 0.12f * size, rng, shade);
                    if (R() < coverStones) Put(stones, x + R(), y + R(), 0.12f, rng, 0);
                }
                else if (m == dirt && R() < coverStones * 1.5f)
                    Put(stones, x + R(), y + R(), 0.1f, rng, 0);
            }
            if (batches.Count == 0) return;

            var go = new GameObject("Ground cover");
            go.transform.SetParent(root, false);
            var draw = go.AddComponent<GroundCoverDraw>();
            var tint = nature.leafTint != Color.white ? nature.leafTint * grassTint : grassTint;
            int total = 0;
            foreach (var ((group, _, mesh, sub, mat, shade), list) in batches)
            {
                // grass and leaves (cut out) take the tint, a shade lighter or darker by patch; stones and petals keep theirs
                bool leafy = mat != null && mat.renderQueue >= (int)RenderQueue.AlphaTest;
                var c = tint * (1f + (shade - 1) * grassShades);
                c.a = 1f;
                draw.Add(mesh, sub, mat, list, views != null && group >= 0 ? views[group].Full : null, leafy ? c : (Color?)null);
                total += list.Count;
            }
            Debug.Log($"[Wayfarer] ground cover: {total} pieces in {batches.Count} batches");
        }

        static bool NextTo(WorldData w, int x, int y, int material)
        {
            for (int d = 0; d < 4; d++)
            {
                int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                if (w.InBounds(nx, ny) && w.Tiles[w.Index(nx, ny)] == material) return true;
            }
            return false;
        }

        /// A model's meshes, each with its place in the model, and the model's height and bottom.
        readonly struct Part
        {
            public readonly Mesh Mesh;
            public readonly Material[] Materials;
            public readonly Matrix4x4 Local;
            public readonly float Height, Bottom;
            public Part(Mesh mesh, Material[] materials, Matrix4x4 local, float height, float bottom)
            {
                Mesh = mesh; Materials = materials; Local = local; Height = height; Bottom = bottom;
            }
        }

        static Part[] Parts(GameObject prefab)
        {
            var list = new List<(Mesh, Material[], Matrix4x4)>();
            float low = float.MaxValue, high = float.MinValue;
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = f.GetComponent<MeshRenderer>();
                if (f.sharedMesh == null || r == null) continue;
                var m = prefab.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var b = f.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1)));
                    low = Mathf.Min(low, p.y);
                    high = Mathf.Max(high, p.y);
                }
                list.Add((f.sharedMesh, r.sharedMaterials, m));
            }
            if (list.Count == 0) return Array.Empty<Part>();
            var result = new Part[list.Count];
            for (int i = 0; i < list.Count; i++)
                result[i] = new Part(list[i].Item1, list[i].Item2, list[i].Item3, high - low, low);
            return result;
        }
    }

    /// Draws the ground cover: per batch one mesh with one material at many places, instanced, when
    /// its piece of the map is shown. No shadows (thousands of little shadows cost more than they give).
    public sealed class GroundCoverDraw : MonoBehaviour
    {
        sealed class Batch
        {
            public Mesh Mesh;
            public int Sub;
            public Material Material;
            public readonly List<Matrix4x4[]> Chunks = new();
            public Bounds Bounds;
            public GameObject Gate;
            public MaterialPropertyBlock Props;
        }

        readonly List<Batch> batches = new();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        const int MaxInstances = 1023;

        public void Add(Mesh mesh, int sub, Material material, List<Matrix4x4> places, GameObject gate, Color? tint)
        {
            if (mesh == null || material == null || places.Count == 0) return;
            var b = new Batch { Mesh = mesh, Sub = sub, Material = material, Gate = gate };
            Bounds? all = null;
            foreach (var m in places)
            {
                var c = m.GetColumn(3);
                if (all == null) all = new Bounds(c, Vector3.one);
                else { var a = all.Value; a.Encapsulate(c); all = a; }
            }
            b.Bounds = all.Value;
            b.Bounds.Expand(2f);
            for (int i = 0; i < places.Count; i += MaxInstances)
                b.Chunks.Add(places.GetRange(i, Mathf.Min(MaxInstances, places.Count - i)).ToArray());
            if (tint != null)
            {
                b.Props = new MaterialPropertyBlock();
                b.Props.SetColor(BaseColorId, tint.Value);
            }
            if (!material.enableInstancing) material.enableInstancing = true;
            batches.Add(b);
        }

        void LateUpdate()
        {
            int layer = gameObject.layer;
            foreach (var b in batches)
            {
                if (b.Gate != null && !b.Gate.activeInHierarchy) continue;
                var rp = new RenderParams(b.Material)
                {
                    worldBounds = b.Bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    layer = layer,
                    matProps = b.Props,
                };
                foreach (var chunk in b.Chunks) Graphics.RenderMeshInstanced(rp, b.Mesh, b.Sub, chunk);
            }
        }
    }
}
