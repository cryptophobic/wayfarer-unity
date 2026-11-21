using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// Loads a world (manifest + documents) and builds it in 3D: chunked terrain meshes plus simple markers for
    /// doors, items, NPCs, spawn and goal. Placeholder art on purpose: the point is to prove the
    /// data path (JSON -> WorldData -> scene) and the coordinate mapping.
    public sealed class WorldView : MonoBehaviour
    {
        public enum Coloring { Materials, Regions }

        [Tooltip("The world's manifest.json.")]
        [SerializeField] TextAsset manifest;
        [Tooltip("Documents the manifest names, matched by file name. Filled from the manifest's folder in the Editor.")]
        [SerializeField] List<TextAsset> documents = new();
        [Tooltip("URP Lit (or compatible) material; its base map is replaced by the colour atlas.")]
        [SerializeField] Material baseMaterial;
        [SerializeField] Coloring coloring = Coloring.Materials;
        [SerializeField, Range(8, 64)] int chunkSize = 32;
        [Tooltip("Small per-tile variation in blocker height and ground shade.")]
        [SerializeField] bool variation = true;
        [Tooltip("Fake rolling ground to test elevation until the generator exports real heights.")]
        [SerializeField] bool demoElevation;
        [SerializeField] float demoElevationAmplitude = 3f;
        [SerializeField] List<TileStyle> styles = TileStyle.Defaults();

        public WorldData World { get; private set; }
        public event Action<WorldData> Built;

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        readonly List<UnityEngine.Object> owned = new();   // runtime meshes, materials, textures
        Transform root;
        bool dirty;

        void Start()
        {
            if (manifest != null) Load(manifest.text, ReadDocument);
        }

        string ReadDocument(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            var doc = documents.Find(d => d != null && d.name == name);
            return doc != null ? doc.text : null;
        }

        void OnValidate()
        {
#if UNITY_EDITOR
            CollectDocuments();
#endif
            if (Application.isPlaying && World != null) dirty = true;   // rebuild on the next Update
        }

#if UNITY_EDITOR
        /// Every JSON next to the manifest, so a re-export with new documents needs no wiring.
        void CollectDocuments()
        {
            if (manifest == null) return;
            static string Dir(string assetPath) => Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            var folder = Dir(UnityEditor.AssetDatabase.GetAssetPath(manifest));
            var found = new List<TextAsset>();
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:TextAsset", new[] { folder }))
            {
                var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (Dir(path) != folder || path.EndsWith("/manifest.json")) continue;
                found.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>(path));
            }
            if (!found.SequenceEqual(documents)) documents = found;
        }
#endif

        void Update()
        {
            if (!dirty) return;
            dirty = false;
            if (demoElevation) FillDemoElevation(World, demoElevationAmplitude);
            else Array.Clear(World.Elevation, 0, World.Elevation.Length);
            Rebuild();
        }

        void OnDestroy() => Clear();

        public void Load(string manifestJson, Func<string, string> read)
        {
            World = WorldLoader.Load(manifestJson, read);
            if (demoElevation) FillDemoElevation(World, demoElevationAmplitude);
            Rebuild();
        }

        [ContextMenu("Rebuild")]
        public void Rebuild()
        {
            if (World == null) return;
            Clear();
            root = new GameObject("Generated").transform;
            root.SetParent(transform, false);

            var styleOf = ResolveStyles(World);
            BuildTerrain(styleOf);
            BuildMarkers(styleOf);
            Built?.Invoke(World);
        }

        void Clear()
        {
            foreach (var o in owned) if (o != null) Destroy(o);
            owned.Clear();
            if (root != null) Destroy(root.gameObject);
            root = null;
        }

        // ---------- terrain ----------

        TileStyle[] ResolveStyles(WorldData w)
        {
            var byName = new Dictionary<string, TileStyle>();
            foreach (var s in styles) byName[s.material] = s;
            var result = new TileStyle[w.Materials.Length];
            foreach (var m in w.Materials)
            {
                if (!byName.TryGetValue(m.Name, out var s))
                {
                    Debug.LogWarning($"[Wayfarer] no TileStyle for material '{m.Name}', drawing magenta", this);
                    s = new TileStyle(m.Name, Color.magenta, m.Walkable ? 0f : 1f);
                }
                result[m.Id] = s;
            }
            return result;
        }

        void BuildTerrain(TileStyle[] styleOf)
        {
            var w = World;
            float Top(int x, int y)
            {
                float h = styleOf[w.Tiles[w.Index(x, y)]].height;
                if (variation && h > 0.3f) h *= 0.85f + 0.3f * Hash01(x, y);
                return w.ElevationAt(x, y) + h;
            }

            Color32 Col(int x, int y)
            {
                Color c;
                if (coloring == Coloring.Regions)
                {
                    int r = w.RegionAt(x, y);
                    c = r == WorldData.Wall ? new Color(0.25f, 0.25f, 0.28f) : RegionColor(r);
                    if (!w.MaterialAt(x, y).Walkable) c *= 0.6f;
                }
                else c = styleOf[w.Tiles[w.Index(x, y)]].color;
                if (variation) c *= 0.95f + 0.1f * Mathf.Floor(Hash01(y, x) * 4f) / 3f;   // 4 shades
                c.a = 1f;
                return c;
            }

            var atlas = new ColorAtlas();
            var chunks = TerrainMesher.Build(w, chunkSize, Top, Col, atlas);
            var tex = Own(atlas.ToTexture());
            var mat = Own(MakeMaterial(Color.white));
            mat.SetTexture(BaseMapId, tex);

            var terrain = new GameObject("Terrain").transform;
            terrain.SetParent(root, false);
            foreach (var (mesh, rect) in chunks)
            {
                Own(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(terrain, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        // ---------- markers ----------

        void BuildMarkers(TileStyle[] styleOf)
        {
            var w = World;
            var markers = new GameObject("Markers").transform;
            markers.SetParent(root, false);

            var doorMat = Own(MakeMaterial(new Color(0.55f, 0.35f, 0.15f)));
            var shortcutMat = Own(MakeMaterial(new Color(0.55f, 0.3f, 0.75f)));
            var obstacleMat = Own(MakeMaterial(new Color(0.85f, 0.2f, 0.15f)));
            var itemMat = Own(MakeMaterial(new Color(1f, 0.85f, 0.1f)));
            var npcMat = Own(MakeMaterial(new Color(0.2f, 0.6f, 0.95f)));
            var spawnMat = Own(MakeMaterial(new Color(0.2f, 0.95f, 0.4f)));
            var goalMat = Own(MakeMaterial(new Color(1f, 0.75f, 0.2f)));

            float Ground(Vector2Int t) => w.ElevationAt(t.x, t.y);

            foreach (var d in w.Doors)
            {
                var c = w.ToWorld(d.Tile.x + 1, d.Tile.y + 1, Ground(d.Tile));
                var label = $"Door {d.Id} {d.Kind} {d.A}-{d.B}" + (d.HasObstacle ? $" [{d.Obstacle}]" : "");
                var frame = d.Kind == "shortcut" ? shortcutMat : doorMat;
                // Two posts along the wall line make the gap readable from any angle.
                bool horizontalWall = w.IsWalkable(d.Tile.x, d.Tile.y - 1) || w.IsWalkable(d.Tile.x + 1, d.Tile.y - 1);
                var g = new GameObject(label).transform;
                g.SetParent(markers, false);
                g.position = c;
                for (int s = -1; s <= 1; s += 2)
                {
                    var off = horizontalWall ? new Vector3(s * 1.1f, 0.8f, 0) : new Vector3(0, 0.8f, s * 1.1f);
                    Primitive(PrimitiveType.Cube, "post", g, c + off, new Vector3(0.2f, 1.6f, 0.2f), frame);
                }
                if (d.HasObstacle)
                    Primitive(PrimitiveType.Cube, d.Obstacle, g, c + Vector3.up * 0.6f, new Vector3(1.8f, 1.2f, 1.8f), obstacleMat);
            }
            foreach (var it in w.Items)
                Primitive(PrimitiveType.Cube, $"Item {it.Name}", markers,
                    w.ToWorld(it.Tile.x + 1, it.Tile.y + 1, Ground(it.Tile) + 0.5f), Vector3.one * 0.6f, itemMat)
                    .rotation = Quaternion.Euler(45f, 0f, 45f);
            foreach (var n in w.Npcs)
                Primitive(PrimitiveType.Capsule, $"NPC {n.Name} ({n.Kind})", markers,
                    w.ToWorld(n.Tile.x + 1, n.Tile.y + 1, Ground(n.Tile) + 1f), new Vector3(0.8f, 1f, 0.8f), npcMat);
            Primitive(PrimitiveType.Cylinder, "Spawn", markers,
                w.TileCenter(w.Spawn.x, w.Spawn.y) + Vector3.up * 0.05f, new Vector3(1.5f, 0.05f, 1.5f), spawnMat);
            Primitive(PrimitiveType.Cylinder, "Goal", markers,
                w.TileCenter(w.Goal.x, w.Goal.y) + Vector3.up * 0.05f, new Vector3(1.5f, 0.05f, 1.5f), goalMat);
        }

        static Transform Primitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());   // markers are visual only for now
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.identity);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // ---------- helpers ----------

        Material MakeMaterial(Color color)
        {
            Material m;
            if (baseMaterial != null) m = new Material(baseMaterial);
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new InvalidOperationException("URP Lit shader not found; assign Base Material");
                m = new Material(shader);
            }
            m.SetTexture(BaseMapId, null);
            m.SetColor(BaseColorId, color);
            m.SetFloat(SmoothnessId, 0.1f);
            return m;
        }

        T Own<T>(T o) where T : UnityEngine.Object { owned.Add(o); return o; }

        static Color RegionColor(int r)
        {
            float hue = (r * 0.618034f) % 1f;   // golden ratio spreads neighbouring ids apart
            return Color.HSVToRGB(hue, 0.55f, 0.85f);
        }

        static float Hash01(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }

        /// Stand-in for real heights: smooth noise, terraced to 0.5 per 2x2 cell.
        public static void FillDemoElevation(WorldData w, float amplitude)
        {
            for (int y = 0; y < w.Height; y++)
            for (int x = 0; x < w.Width; x++)
            {
                float cx = x / w.CellSize, cy = y / w.CellSize;
                float n = Mathf.PerlinNoise(cx * 0.06f + 11.3f, cy * 0.06f + 7.1f);
                w.Elevation[w.Index(x, y)] = Mathf.Round(n * amplitude * 2f) / 2f;
            }
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            if (World == null) return;
            var style = new GUIStyle { normal = { textColor = Color.white }, fontStyle = FontStyle.Bold };
            foreach (var r in World.Regions)
                UnityEditor.Handles.Label(World.ToWorld(r.Center.x, r.Center.y, 3f), $"{r.Id} {r.NameUk}\n{r.Biome}", style);
        }
#endif
    }
}
