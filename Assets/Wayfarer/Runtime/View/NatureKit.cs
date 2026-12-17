using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wayfarer.View
{
    /// Models of trees, bushes and rocks (Quaternius Stylized Nature MegaKit) standing in for the
    /// procedural props of PropMesher: per kind a few models, their height in cells and how much it
    /// varies. Built by the menu Wayfarer → Build Unit Models; edits in the Inspector are kept.
    [CreateAssetMenu(menuName = "Wayfarer/Nature Kit")]
    public sealed class NatureKit : ScriptableObject
    {
        [Serializable]
        public sealed class Set
        {
            public PropKind kind;
            [Tooltip("Модели этого вида (берётся случайная)")] public GameObject[] models = Array.Empty<GameObject>();
            [Tooltip("Высота в клетках (человек — около 1.5)")] public float height = 1f;
            [Tooltip("Насколько высота гуляет (0.2 = ±20%)")] [Range(0f, 0.6f)] public float sizeVariation = 0.2f;
            [Tooltip("Сколько штук кучкой на одно место (камешки)")] [Range(1, 6)] public int cluster = 1;
            [Tooltip("Во сколько раз шире, чем нарисовано (дуб раскидистый); 0 — как нарисовано")] public float widen;
            [Tooltip("Оттенок листвы только этого вида (белый — общий)")] public Color tint = Color.white;
        }

        public List<Set> sets = new();
        [Tooltip("Оттенок листвы и травы (белый — как нарисовано)")]
        public Color leafTint = Color.white;

        public bool Has(PropKind kind) => For(kind) != null;

        Set For(PropKind kind) => sets.Find(s => s.kind == kind && s.models.Length > 0 && s.models[0] != null);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// Put a model of `kind` at `at` (seeded: the same seed, the same tree). `scale` multiplies
        /// the set's height; `footprint` above 0 also squeezes or widens it to that many cells across
        /// (a boulder filling its cell). Returns null when the kit has no such models.
        public GameObject Place(PropKind kind, Vector3 at, int seed, Transform parent, float scale = 1f, float footprint = 0f)
        {
            var set = For(kind);
            if (set == null) return null;
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            GameObject first = null;
            for (int i = 0; i < set.cluster; i++)
            {
                var prefab = set.models[rng.Next(set.models.Length)];
                if (prefab == null) continue;
                var go = Instantiate(prefab, parent, false);
                go.name = prefab.name;
                var spot = at;
                if (set.cluster > 1) spot += new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 0.7f;
                go.transform.SetLocalPositionAndRotation(spot, Quaternion.Euler(0f, R() * 360f, 0f));
                var box = Measure(prefab);
                var size = box.size;
                float height = set.height * scale * (1f + (R() * 2f - 1f) * set.sizeVariation);
                float k = size.y > 0.001f ? height / size.y : 1f;
                var s = Vector3.one * k;
                if (footprint > 0f)
                {
                    float across = Mathf.Max(size.x, size.z);
                    if (across > 0.001f) s.x = s.z = footprint / across;
                }
                if (set.widen > 0f) { s.x *= set.widen; s.z *= set.widen; }
                go.transform.localScale = s;
                // standing on the ground whatever the model's pivot, a little sunk in (no gap at the edge)
                go.transform.localPosition = spot + Vector3.up * (-box.min.y * s.y - height * 0.04f);
                if (leafTint != Color.white || set.tint != Color.white && set.tint.a > 0f) Tint(go, set.tint);
                first ??= go;
            }
            return first;
        }

        readonly Dictionary<GameObject, Bounds> sizes = new();

        /// The model's box at scale 1 (from its meshes, without instantiating it).
        Bounds Measure(GameObject prefab)
        {
            if (sizes.TryGetValue(prefab, out var size)) return size;
            Bounds? all = null;
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                var b = f.sharedMesh.bounds;
                var m = prefab.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                for (int c = 0; c < 8; c++)
                {
                    var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1)));
                    if (all == null) all = new Bounds(p, Vector3.zero);
                    else { var a = all.Value; a.Encapsulate(p); all = a; }
                }
            }
            return sizes[prefab] = all ?? new Bounds(Vector3.up * 0.5f, Vector3.one);
        }

        void Tint(GameObject go, Color own)
        {
            var tint = own != Color.white && own.a > 0f ? leafTint * own : leafTint;
            var block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || mats[i].renderQueue < (int)RenderQueue.AlphaTest) continue;   // leaves and grass are cut out
                    r.GetPropertyBlock(block, i);
                    block.SetColor(BaseColorId, tint);
                    r.SetPropertyBlock(block, i);
                }
            }
        }
    }
}
