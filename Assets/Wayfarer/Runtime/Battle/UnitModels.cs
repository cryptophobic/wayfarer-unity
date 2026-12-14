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
        /// A clip's own name: "Armature|Walk" -> "Walk"; a model that names its clips after itself
        /// ("SpiderArmature|Spider_Walk") the same -> "Walk".
        public static string ClipName(string clip)
        {
            var name = clip.Substring(clip.LastIndexOf('|') + 1);
            foreach (var own in OwnPrefixes)
                if (name.StartsWith(own)) return name.Substring(own.Length);
            return name;
        }

        static readonly string[] OwnPrefixes = { "Spider_" };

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
            [Tooltip("Новые цвета для полос палитры KayKit (номер полосы — какая часть одежды, см. подпись)")]
            public Swatch[] swatches = Array.Empty<Swatch>();
            [Tooltip("Части модели, которые спрятать (например Barbarian_Hat, Rogue_Cape)")]
            public string[] hide = Array.Empty<string>();
            [Tooltip("Что надеть или дать в руки (в мире): straw hat, veil hat, crook, pitchfork, net, basket, quiver, lantern")]
            public string[] accessories = Array.Empty<string>();
            [Tooltip("Отдельные модели на том же скелете: волосы, борода, брови (Quaternius)")]
            public GameObject[] attachments = Array.Empty<GameObject>();
            [Tooltip("Оружие и вещи в руках (люди Quaternius): меч, топор, щит, книга")]
            public Held[] held = Array.Empty<Held>();
            [Tooltip("Другая расцветка одежды (Quaternius): текстура вместо той, что с тем же именем без номера, например T_Peasant_2_BaseColor вместо T_Peasant_BaseColor")]
            public Texture2D[] outfit = Array.Empty<Texture2D>();
            [Tooltip("Цвет волос, бороды и бровей (прозрачный — как в модели)")]
            public Color hairColor = new(0f, 0f, 0f, 0f);
        }

        /// One colour strip of a KayKit palette texture (8 columns x 4 rows, numbered from the top left)
        /// and the colour it becomes; its light-to-dark shading is kept.
        [Serializable]
        public struct Swatch
        {
            [Tooltip("Что это за часть (для себя)")] public string note;
            [Range(0, 31)] public int index;
            public Color color;
            public Swatch(int index, Color color, string note) { this.index = index; this.color = color; this.note = note; }
        }

        [Serializable]
        public struct Tint
        {
            public string material;
            public Color color;
            public Tint(string material, Color color) { this.material = material; this.color = color; }
        }

        /// The body of the KayKit people (all of them, in the world and in battle): doll-like, slimmer.
        [Serializable]
        public sealed class DollShape
        {
            [Tooltip("Менять пропорции людей (выключено — как в KayKit)")]
            public bool on = true;
            [Tooltip("Размер головы: 1 — как в KayKit")]
            [Range(0.4f, 1.2f)] public float head = 0.64f;
            [Header("Тулуб")]
            [Range(0.6f, 1.6f)] public float torsoLength = 1.2f;
            [Tooltip("Толщина: меньше 1 — стройнее")]
            [Range(0.4f, 1.3f)] public float torsoThickness = 0.74f;
            [Header("Руки")]
            [Range(0.6f, 2f)] public float armLength = 1.4f;
            [Range(0.4f, 1.3f)] public float armThickness = 0.72f;
            [Tooltip("Кисти (оружие в руках своего размера не меняет)")]
            [Range(0.4f, 1.3f)] public float hands = 0.85f;
            [Header("Ноги")]
            [Range(0.6f, 2.4f)] public float legLength = 1.7f;
            [Range(0.4f, 1.3f)] public float legThickness = 0.72f;
            [Range(0.4f, 1.3f)] public float feet = 0.85f;
        }

        [Header("Пропорции людей")]
        public DollShape doll = new();

        /// The shape in use (the loaded asset's), read every frame by Proportions.
        public static DollShape Doll => active != null && active.doll != null ? active.doll : fallback;
        static UnitModels active;
        static readonly DollShape fallback = new();
        void OnEnable() => active = this;

        public List<Entry> entries = new();

        [Tooltip("Деревья, кусты и камни моделями (вместо нарисованных кодом); пусто — как раньше")]
        public View.NatureKit nature;

        [Tooltip("Вещи для деревни (Fantasy Props MegaKit): бочки, ящики, прилавки, флаги, фонари; ищутся по имени")]
        public List<GameObject> village = new();

        /// A village thing by its model's name; null if there is none.
        public GameObject Village(string name) => village.Find(g => g != null && g.name == name);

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

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                if (Array.IndexOf(e.hide, r.name) >= 0) r.gameObject.SetActive(false);
            if (e.swatches.Length > 0) Repaint(model, e);
            foreach (var a in e.attachments) if (a != null) Attach(model, a);
            if (e.held != null) foreach (var h in e.held) HeldItems.Hold(model, h);
            if (e.outfit.Length > 0) Reclothe(model, e.outfit);
            if (e.hairColor.a > 0f)
            {
                var block = new MaterialPropertyBlock();
                foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!r.name.StartsWith("Hair") && !r.name.StartsWith("Eyebrows")) continue;
                    for (int i = 0; i < r.sharedMaterials.Length; i++)
                    {
                        r.GetPropertyBlock(block, i);
                        block.SetColor(BaseColorId, e.hairColor);
                        r.SetPropertyBlock(block, i);
                    }
                }
            }
            var shape = Proportions.Fit(model);
            if (shape != null) height += shape.ExtraHeight * model.localScale.y;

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

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly Dictionary<(Texture2D, string), Texture2D> repainted = new();   // one texture per palette + swatch set

        /// Give the model a copy of its palette texture with the entry's swatches recoloured.
        static void Repaint(Transform model, Entry e)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i] != null ? mats[i].GetTexture(BaseMapId) as Texture2D : null;
                    if (src == null) continue;
                    var tex = Repainted(src, e.swatches);
                    r.GetPropertyBlock(block, i);
                    block.SetTexture(BaseMapId, tex);
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        static Texture2D Repainted(Texture2D src, Swatch[] swatches)
        {
            var key = (src, string.Join(";", Array.ConvertAll(swatches, s => s.index + "=" + ColorUtility.ToHtmlStringRGB(s.color))));
            if (repainted.TryGetValue(key, out var done) && done != null) return done;

            // the source may not be readable: copy it through the GPU
            int w = src.width, h = src.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false) { name = src.name + " (look)", filterMode = src.filterMode, wrapMode = src.wrapMode };
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            var px = tex.GetPixels32();
            int sw = w / 8, sh = h / 4;
            foreach (var s in swatches)
            {
                int col = s.index % 8, row = s.index / 8;
                int x0 = col * sw, y0 = h - (row + 1) * sh;   // rows count from the top, pixels from the bottom
                // keep only the strip's lightness (its shading from light to dark and the highlight band)
                // and take the hue from the new colour: a pure green strip has no red to scale, so
                // scaling channels could never turn it brown
                static float Light(Color32 p) => 0.299f * p.r + 0.587f * p.g + 0.114f * p.b;
                float mean = 0f; int n = 0;
                for (int y = y0; y < y0 + sh; y++)
                for (int x = x0; x < x0 + sw; x++) { mean += Light(px[y * w + x]); n++; }
                mean = Mathf.Max(4f, mean / n);
                Color32 c = s.color;
                for (int y = y0; y < y0 + sh; y++)
                for (int x = x0; x < x0 + sw; x++)
                {
                    var p = px[y * w + x];
                    float k = Light(p) / mean;
                    px[y * w + x] = new Color32((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255),
                                                (byte)Mathf.Clamp(c.b * k, 0, 255), p.a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return repainted[key] = tex;
        }

        /// Swap the outfit's colour textures for their variants ("T_Peasant_2_BaseColor" stands in
        /// for "T_Peasant_BaseColor").
        static void Reclothe(Transform model, Texture2D[] variants)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var tex = mats[i] != null && mats[i].HasProperty(BaseMapId) ? mats[i].GetTexture(BaseMapId) : null;
                    if (tex == null) continue;
                    var swap = Array.Find(variants, v => v != null && System.Text.RegularExpressions.Regex.Replace(v.name, @"_\d+_", "_") == tex.name);
                    if (swap == null) continue;
                    r.GetPropertyBlock(block, i);
                    block.SetTexture(BaseMapId, swap);
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        /// Put a separately rigged part (hair, a beard) on the model: its skinned meshes move onto
        /// the model and onto the model's bones of the same names; the rest of it is thrown away.
        static void Attach(Transform model, GameObject part)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) bones.TryAdd(t.name, t);
            var copy = UnityEngine.Object.Instantiate(part);
            bool headOnly = part.name.Contains("FullBody");   // a whole body lent for its head: the outfits have none
            foreach (var smr in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (headOnly)
                {
                    var head = HeadOf(smr);
                    if (head == null) { smr.gameObject.SetActive(false); continue; }
                    smr.sharedMesh = head;
                }
                var list = smr.bones;
                for (int i = 0; i < list.Length; i++)
                    if (list[i] != null && bones.TryGetValue(list[i].name, out var b)) list[i] = b;
                smr.bones = list;
                if (smr.rootBone != null && bones.TryGetValue(smr.rootBone.name, out var root)) smr.rootBone = root;
                smr.transform.SetParent(model, false);
            }
            if (Application.isPlaying) UnityEngine.Object.Destroy(copy); else UnityEngine.Object.DestroyImmediate(copy);
        }

        static readonly Dictionary<Mesh, Mesh> heads = new();

        /// The head and neck of a skinned body: only the triangles whose corners all hang mostly on
        /// the head (or anything under it) or the neck. Null when nothing is left. One per source mesh.
        static Mesh HeadOf(SkinnedMeshRenderer smr)
        {
            var src = smr.sharedMesh;
            if (src == null) return null;
            if (heads.TryGetValue(src, out var done) && done != null) return done;
            var bones = smr.bones;
            var keep = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                for (var t = bones[i]; t != null; t = t.parent)
                    if (t.name == "Head" || t.name.StartsWith("neck")) { keep[i] = true; break; }
            var weights = src.boneWeights;
            var ok = new bool[src.vertexCount];
            for (int v = 0; v < ok.Length && v < weights.Length; v++)
            {
                var w = weights[v];
                int top = w.boneIndex0;
                float best = w.weight0;
                if (w.weight1 > best) { best = w.weight1; top = w.boneIndex1; }
                if (w.weight2 > best) { best = w.weight2; top = w.boneIndex2; }
                if (w.weight3 > best) top = w.boneIndex3;
                ok[v] = top >= 0 && top < keep.Length && keep[top];
            }
            var mesh = UnityEngine.Object.Instantiate(src);
            mesh.name = src.name + " (head)";
            mesh.hideFlags = HideFlags.DontSave;   // kept between scene loads (it is shared by everyone wearing it)
            int kept = 0;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tris = src.GetTriangles(s);
                var list = new List<int>(tris.Length);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                    if (ok[tris[i]] && ok[tris[i + 1]] && ok[tris[i + 2]])
                    {
                        list.Add(tris[i]); list.Add(tris[i + 1]); list.Add(tris[i + 2]);
                    }
                mesh.SetTriangles(list, s);
                kept += list.Count;
            }
            if (kept == 0) { if (Application.isPlaying) UnityEngine.Object.Destroy(mesh); else UnityEngine.Object.DestroyImmediate(mesh); mesh = null; }
            return heads[src] = mesh;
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
