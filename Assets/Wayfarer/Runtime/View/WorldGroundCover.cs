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
            int field = w.MaterialId("field"), hayfield = w.MaterialId("hayfield");
            var hayRows = HayRows();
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
            var mushrooms = Models(PropKind.Mushrooms);
            int mud = w.MaterialId("mud");

            // no stones where people work or eat: a scythe would go through them
            var swept = new HashSet<int>();
            foreach (var p in w.Props)
                if (p.kind is "field meal" or "bee table" || p.kind == "villager" && p.role is "mower" or "stacker" or "haymaker" or "smith" or "gardener" or "gardener's wife" or "ploughman")
                    for (int dy = -3; dy < p.h + 3; dy++)
                        for (int dx = -3; dx < p.w + 3; dx++)
                            if (w.InBounds(p.x + dx, p.y + dy)) swept.Add(w.Index(p.x + dx, p.y + dy));

            foreach (var n in w.Npcs)
                if (n.Kind == "farmer")
                    for (int dy = -2; dy < 4; dy++)
                        for (int dx = -2; dx < 4; dx++)
                            if (w.InBounds(n.Tile.x + dx, n.Tile.y + dy)) swept.Add(w.Index(n.Tile.x + dx, n.Tile.y + dy));

            // one piece at (px, py) in tile coordinates, `height` tall
            void Put(GameObject[] models, float px, float py, float height, System.Random rng, int shade)
            {
                if (models.Length == 0) return;
                if (models == stones && swept.Contains(w.Index(Mathf.Clamp((int)px, 0, w.Width - 1), Mathf.Clamp((int)py, 0, w.Height - 1)))) return;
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

            // every field (a patch of field tiles) sown with one crop or left fallow, its rows along
            // its longer side
            var plot = new Dictionary<int, (int crop, bool alongX)>();
            if (field >= 0)
                for (int y0 = 0; y0 < w.Height; y0++)
                for (int x0 = 0; x0 < w.Width; x0++)
                {
                    int t0 = w.Index(x0, y0);
                    if (w.Tiles[t0] != field || plot.ContainsKey(t0)) continue;
                    var tiles = new List<int> { t0 };
                    plot[t0] = default;
                    int minX = x0, maxX = x0, minY = y0, maxY = y0;
                    for (int i = 0; i < tiles.Count; i++)
                    {
                        int tx = tiles[i] % w.Width, ty = tiles[i] / w.Width;
                        minX = Mathf.Min(minX, tx); maxX = Mathf.Max(maxX, tx); minY = Mathf.Min(minY, ty); maxY = Mathf.Max(maxY, ty);
                        foreach (var (nx, ny) in new[] { (tx - 1, ty), (tx + 1, ty), (tx, ty - 1), (tx, ty + 1) })
                        {
                            if (!w.InBounds(nx, ny)) continue;
                            int n = w.Index(nx, ny);
                            if (w.Tiles[n] != field || plot.ContainsKey(n)) continue;
                            plot[n] = default;
                            tiles.Add(n);
                        }
                    }
                    float h = Hash01(minX * 7 + w.Seed, minY * 3 + 1);
                    var sown = (h < 0.45f ? 3 : h < 0.85f ? 4 : -1, maxX - minX >= maxY - minY);   // wheat, barley, fallow
                    foreach (var t in tiles) plot[t] = sown;
                }

            float size = coverSize;
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                int t = w.Index(x, y), m = w.Tiles[t];
                if (rim[t] || model[m] != PropKind.None || (shore != null && shore[t])) continue;
                var rng = new System.Random(t * 97 + w.Seed * 13 + 5);
                float R() => (float)rng.NextDouble();
                if (m == field && field >= 0)
                {
                    var (crop, alongX) = plot[t];
                    if (crop < 0)   // fallow: grazed grass and weeds, the soil barely showing
                    {
                        int weeds = Mathf.FloorToInt(grassPerTile * 1.3f + R());
                        for (int i = 0; i < weeds; i++)
                            Put(R() < 0.35f ? dryGrass : shortGrass, x + R(), y + R(), (0.18f + 0.14f * R()) * size, rng, 1);
                        continue;
                    }
                    // sown thick, three rows a tile; the crop taller or shorter in slow patches
                    float grow = 0.75f + 0.45f * Mathf.PerlinNoise(x * 0.13f + 11f, y * 0.13f + 4f);
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; i < 5; i++)
                        {
                            if (R() < 0.06f) continue;
                            float along = (i + 0.5f + (R() - 0.5f) * 0.8f) / 5f, across = (row + 0.5f) / 3f + (R() - 0.5f) * 0.12f;
                            Put(crop == 3 ? dryGrass : tallGrass, x + (alongX ? along : across), y + (alongX ? across : along),
                                (0.5f + 0.2f * R()) * grow * size, rng, crop);
                        }
                    continue;
                }
                if (m == hayfield && hayfield >= 0)
                {
                    // mown: short pale stubble all over, now and then a tuft the scythe missed
                    int stubble = Mathf.FloorToInt(grassPerTile * 1.4f + R());
                    for (int i = 0; i < stubble; i++)
                        Put(R() < 0.3f ? dryGrass : shortGrass, x + R(), y + R(), (0.06f + 0.04f * R()) * size, rng, 9);
                    if (R() < 0.15f) Put(tallGrass, x + R(), y + R(), (0.22f + 0.1f * R()) * size, rng, 1);
                    if (hayRows.TryGetValue(t, out var hayAlongX))   // tufts of hay poking out of the windrow (WorldMeadow)
                    {
                        int row = hayAlongX ? y : x;
                        for (int i = 0; i < 12; i++)
                        {
                            float along = (hayAlongX ? x : y) + R();
                            float across = row + 0.5f + HayWander(along, row) + (R() - 0.5f) * 0.4f * HayThick(along, row);
                            Put(R() < 0.6f ? dryGrass : tallGrass, hayAlongX ? along : across, hayAlongX ? across : along,
                                (0.24f + 0.12f * R()) * HayThick(along, row) * size, rng, 10);
                        }
                    }
                    continue;
                }
                if (m == grass || m == flowers)
                {
                    // patches: thick here, thin there; the shade follows a slower noise of its own
                    float n = Mathf.PerlinNoise(x * 0.11f + 3.1f, y * 0.11f + 7.7f) * 0.7f + Mathf.PerlinNoise(x * 0.37f, y * 0.37f) * 0.3f;
                    float thick = Mathf.Lerp(1f, Mathf.Clamp01(n * 1.9f - 0.35f) * 1.6f, grassPatchiness);
                    int shade = Mathf.Clamp(Mathf.FloorToInt(Mathf.PerlinNoise(x * 0.06f + 11f, y * 0.06f + 5f) * 3.4f - 0.2f), 0, 2);
                    // trodden thin next to a road
                    if (NextTo(w, x, y, dirt)) thick *= 0.45f;
                    // by a sealed spring: thin, dry straw, no flowers (WorldRuins.cs)
                    float parched = ParchedAmount(x, y);
                    thick *= 1f - parched * 0.7f;
                    int tufts = Mathf.FloorToInt(grassPerTile * thick + R());
                    for (int i = 0; i < tufts; i++)
                    {
                        float px = x + R(), py = y + R();
                        float r = R();
                        if (R() < parched) Put(dryGrass, px, py, (0.16f + 0.12f * R()) * size, rng, 8);
                        else if (r < 0.06f + 0.1f * (1f - n)) Put(dryGrass, px, py, (0.22f + 0.12f * R()) * size, rng, shade);
                        else if (r < 0.22f + 0.25f * thick) Put(tallGrass, px, py, (0.28f + 0.16f * R()) * size, rng, shade);
                        else Put(shortGrass, px, py, (0.16f + 0.1f * R()) * size, rng, shade);
                    }
                    // flowers in clumps where their own noise is high; clover in low wet hollows
                    float bloom = Mathf.PerlinNoise(x * 0.17f + 41f, y * 0.17f + 13f);
                    float cut = 1f - (m == flowers ? Mathf.Max(0.75f, flowerPatches) : flowerPatches) * 0.6f;
                    if (bloom > cut && parched < 0.3f)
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
                else if (m == mud && mud >= 0 && Swampy(x, y))
                {
                    // the bog's ground: sedge in tussocky clumps, moss cushions where it is wet, now and
                    // then a few mushrooms or a stone (the same noise as the painted moss, BogGround)
                    float wet = BogMoss(x, y);
                    float clumps = Mathf.PerlinNoise(x * 0.31f + 5.5f, y * 0.31f + 9.1f);
                    int sedge = Mathf.FloorToInt(grassPerTile * bogSedge * (0.25f + 1.2f * Mathf.Clamp01(clumps * 1.6f - 0.4f)) + R());
                    for (int i = 0; i < sedge; i++)
                        Put(R() < 0.55f ? dryGrass : tallGrass, x + R(), y + R(), (0.3f + 0.25f * R()) * size, rng, R() < 0.5f ? 5 : 6);
                    int moss = Mathf.FloorToInt(wet * 4f * bogSedge + R() * 0.6f);
                    for (int i = 0; i < moss; i++) Put(clover, x + R(), y + R(), (0.09f + 0.05f * R()) * size, rng, 7);
                    if (R() < 0.04f)
                    {
                        float cx = x + R(), cy = y + R();
                        int n = 1 + rng.Next(3);
                        for (int i = 0; i < n; i++) Put(mushrooms, cx + (R() - 0.5f) * 0.3f, cy + (R() - 0.5f) * 0.3f, (0.16f + 0.08f * R()) * size, rng, 0);
                    }
                    if (R() < coverStones) Put(stones, x + R(), y + R(), 0.1f, rng, 0);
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
                var c = shade == 3 ? new Color(0.98f, 0.80f, 0.40f)          // ripe wheat
                      : shade == 4 ? new Color(0.74f, 0.74f, 0.46f)          // barley, turning, a dusty green-gold
                      : shade == 5 ? new Color(0.62f, 0.60f, 0.33f)          // the bog's sedge, yellowing
                      : shade == 6 ? new Color(0.45f, 0.52f, 0.28f)          // ... and green
                      : shade == 7 ? new Color(0.36f, 0.47f, 0.20f)          // moss
                      : shade == 8 ? new Color(0.66f, 0.58f, 0.42f)          // dead straw by a sealed spring
                      : shade == 9 ? new Color(0.80f, 0.78f, 0.46f)          // a mown meadow's stubble
                      : shade == 10 ? new Color(0.78f, 0.74f, 0.44f)         // hay in the windrows
                      : tint * (1f + (shade - 1) * grassShades);
                c.a = 1f;
                draw.Add(mesh, sub, mat, list, views != null && group >= 0 ? views[group].Full : null, leafy ? c : (Color?)null);
                total += list.Count;
            }
            Debug.Log($"[Wayfarer] ground cover: {total} pieces in {batches.Count} batches");
        }

        /// The kitchen gardens of a laid-out village: a bed per tile, the rows along each garden's
        /// longer side, two rows of each crop by turns.
        void BuildGardens()
        {
            var w = World;
            int garden = w.MaterialId("garden");
            if (garden < 0) return;
            var seen = new bool[w.Tiles.Length];
            var beds = new Dictionary<int, List<(Vector3, bool, int, int)>>();
            int cols = (w.Width + CoverChunk - 1) / CoverChunk;
            for (int y0 = 0; y0 < w.Height; y0++)
            for (int x0 = 0; x0 < w.Width; x0++)
            {
                if (seen[w.Index(x0, y0)] || w.Tiles[w.Index(x0, y0)] != garden) continue;
                // one garden: its tiles and how far it reaches each way
                var tiles = new List<Vector2Int>();
                var q = new Queue<Vector2Int>();
                q.Enqueue(new(x0, y0));
                seen[w.Index(x0, y0)] = true;
                int minX = x0, maxX = x0, minY = y0, maxY = y0;
                while (q.Count > 0)
                {
                    var p = q.Dequeue();
                    tiles.Add(p);
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                    foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                    {
                        var n = p + d;
                        if (!w.InBounds(n.x, n.y) || seen[w.Index(n.x, n.y)] || w.Tiles[w.Index(n.x, n.y)] != garden) continue;
                        seen[w.Index(n.x, n.y)] = true;
                        q.Enqueue(n);
                    }
                }
                bool alongX = maxX - minX >= maxY - minY;
                int id = w.Index(x0, y0);
                foreach (var p in tiles)
                {
                    int row = alongX ? p.y - minY : p.x - minX;
                    int crop = (int)(Hash01(id % 9973 + row / 2, row / 2 * 5 + 3) * 4f) % 4;
                    var at = w.ToWorld(p.x + 0.5f, p.y + 0.5f, Surface(p.x + 0.5f, p.y + 0.5f));
                    int group = views != null ? tileGroup[w.Index(p.x, p.y)] : p.y / CoverChunk * cols + p.x / CoverChunk;
                    if (!beds.TryGetValue(group, out var list)) beds[group] = list = new();
                    list.Add((at, alongX, crop, w.Index(p.x, p.y) * 13 + w.Seed));
                }
            }
            if (beds.Count == 0) return;
            var atlas = new ColorAtlas();
            var mat = Own(MakeMaterial(Color.white));
            var holder = new GameObject("Gardens").transform;
            holder.SetParent(root, false);
            foreach (var (group, list) in beds)
            {
                var mesh = Own(PropMesher.BuildGarden(list, atlas));
                mesh.name = $"Garden {group}";
                var go = new GameObject(mesh.name);
                go.transform.SetParent(views != null && group >= 0 ? views[group].Full.transform : holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            mat.SetTexture(BaseMapId, Own(atlas.ToTexture()));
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
