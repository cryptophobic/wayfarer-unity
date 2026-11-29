using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.Battle
{
    /// Which model stands for which unit kind (tactics' "knight", "wolf"...). Kinds without an entry
    /// are drawn as primitives. Built by Wayfarer > Build Unit Models; edit it in the inspector.
    [CreateAssetMenu(menuName = "Wayfarer/Unit Models", fileName = "UnitModels")]
    public sealed class UnitModels : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string kind;
            public GameObject model;
            public RuntimeAnimatorController controller;
            [Tooltip("Props in the hands (children of a 'handslot') to keep; the rest are hidden")]
            public string[] props = Array.Empty<string>();
            public float scale = 0.55f;
            [Tooltip("Height on the board after scaling, for the label")]
            public float height = 1.25f;
            [Tooltip("Turn the model by this many degrees if it does not face forward")]
            public float yaw;
            [Tooltip("Above 0: size the model so its length (or width) is this many cells; scale and height are then ignored")]
            public float fitLength;
            [Tooltip("Colours by material name, e.g. a natural coat for an animal")]
            public Tint[] colors = Array.Empty<Tint>();
            [Tooltip("How much one individual's colours differ from another's (0 = all the same)")]
            [Range(0f, 0.3f)] public float colorVariation;
        }

        [Serializable]
        public struct Tint
        {
            public string material;
            public Color color;
            public Tint(string material, Color color) { this.material = material; this.color = color; }
        }

        public List<Entry> entries = new();

        public Entry For(string kind) => entries.Find(e => e.kind == kind && e.model != null);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// Turn, size and colour a freshly instantiated model as the entry says; returns its height.
        /// seed picks this individual's shade of the colours.
        public static float Dress(Transform model, Entry e, int seed)
        {
            model.localRotation = Quaternion.Euler(0f, e.yaw, 0f);
            float height = e.height;
            if (e.fitLength > 0f)
            {
                model.localScale = Vector3.one;
                var renderers = model.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    var b = renderers[0].bounds;
                    foreach (var r in renderers) b.Encapsulate(r.bounds);
                    float scale = e.fitLength / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
                    model.localScale = Vector3.one * scale;
                    height = b.size.y * scale;
                }
            }
            else model.localScale = Vector3.one * e.scale;

            if (e.colors.Length > 0)
            {
                var rng = new System.Random(seed);
                float k = ((float)rng.NextDouble() * 2f - 1f) * e.colorVariation;
                var block = new MaterialPropertyBlock();
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        int t = Array.FindIndex(e.colors, c => string.Equals(c.material, mats[i].name, StringComparison.OrdinalIgnoreCase));
                        if (t < 0) continue;
                        var c = e.colors[t].color;
                        r.GetPropertyBlock(block, i);
                        block.SetColor(BaseColorId, new Color(Mathf.Clamp01(c.r * (1f + k)), Mathf.Clamp01(c.g * (1f + k)),
                                                              Mathf.Clamp01(c.b * (1f + k)), c.a));
                        r.SetPropertyBlock(block, i);
                    }
                }
            }
            return height;
        }

        /// Hide the props in the model's hands (children of a 'handslot') that `keep` does not name.
        public static void KeepProps(Transform model, string[] keep)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (r.transform.parent != null && r.transform.parent.name.StartsWith("handslot")
                    && Array.IndexOf(keep, r.name) < 0)
                    r.gameObject.SetActive(false);
        }
    }
}
