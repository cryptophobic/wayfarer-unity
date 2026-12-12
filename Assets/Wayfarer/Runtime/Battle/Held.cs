using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.Battle
{
    public enum HeldHand { Right, Left }

    /// How a thing is held: a shaft through the fist (a sword, an axe), lying on the open palm
    /// (a book), or strapped to the back of the forearm (a shield).
    public enum HeldWay { Grip, Palm, Forearm }

    /// A model in a person's hand (Quaternius people: their hand and finger bones).
    [Serializable]
    public sealed class Held
    {
        [Tooltip("Что держит (модель)")] public GameObject model;
        [Tooltip("В какой руке")] public HeldHand hand;
        [Tooltip("Как держит: в кулаке (меч, топор), на ладони (книга), на предплечье (щит)")]
        public HeldWay way;
        [Tooltip("Размер (1 — как в паке)")] [Range(0.2f, 2f)] public float scale = 1f;
        [Tooltip("Точка модели, которая ложится в руку (в единицах модели)")] public Vector3 grip;
        [Tooltip("Ось модели вдоль кулака (клинок, древко); на ладони и на руке — та, что смотрит от руки")]
        public Vector3 along = Vector3.up;
        [Tooltip("Ось модели, которая смотрит вперёд, куда пальцы (лезвие)")] public Vector3 front = Vector3.right;
        [Tooltip("Доповорот на глаз, в градусах")] public Vector3 turn;

        public Held() { }
        public Held(GameObject model, HeldHand hand, HeldWay way, float scale, Vector3 grip, Vector3 along, Vector3 front)
        {
            this.model = model; this.hand = hand; this.way = way; this.scale = scale;
            this.grip = grip; this.along = along; this.front = front;
        }
    }

    /// Puts held things into the hands of a dressed model. The place and the turn come from the
    /// hand's own bones (wrist, knuckles, the line from little finger to index), so they hold in any
    /// pose; the thing then hangs on the hand bone and moves with it.
    public static class HeldItems
    {
        public static void Hold(Transform model, Held h)
        {
            if (h == null || h.model == null) return;
            var s = h.hand == HeldHand.Left ? "_l" : "_r";
            var bones = model.GetComponentsInChildren<Transform>(true);
            Transform Bone(string name)
            {
                foreach (var t in bones) if (t.name == name) return t;
                return null;
            }
            Transform hand = Bone("hand" + s), index = Bone("index_01" + s), middle = Bone("middle_01" + s),
                      pinky = Bone("pinky_01" + s), arm = Bone("lowerarm" + s);
            if (hand == null || index == null || middle == null || pinky == null) return;   // not a Quaternius person

            var fingers = middle.position - hand.position;
            float palmLength = fingers.magnitude;
            if (palmLength < 1e-5f) return;
            fingers /= palmLength;
            var across = Vector3.ProjectOnPlane(index.position - pinky.position, fingers).normalized;   // toward the thumb
            var palm = Vector3.Cross(fingers, across).normalized * (h.hand == HeldHand.Left ? -1f : 1f);

            Vector3 at, up, forward;
            switch (h.way)
            {
                case HeldWay.Palm:
                    at = Vector3.Lerp(hand.position, middle.position, 0.7f) + palm * palmLength * 0.2f;
                    up = palm;
                    forward = fingers;
                    break;
                case HeldWay.Forearm:
                    if (arm == null) return;
                    at = Vector3.Lerp(arm.position, hand.position, 0.55f) - palm * palmLength * 0.45f;
                    up = -palm;   // the face looks out of the back of the arm
                    forward = (hand.position - arm.position).normalized;
                    break;
                default:
                    at = middle.position + fingers * palmLength * 0.3f + palm * palmLength * 0.3f;
                    up = across;
                    forward = fingers;
                    break;
            }
            var world = Look(forward, up) * Quaternion.Inverse(Look(h.front, h.along)) * Quaternion.Euler(h.turn);
            float scale = model.lossyScale.x * h.scale;

            // a holder carries the place and size; the model inside keeps its own turn and scale
            // (the kit's files are in centimetres with a x100 on the model)
            var holder = new GameObject(h.model.name).transform;
            holder.SetPositionAndRotation(at - world * (h.grip * scale), world);
            holder.localScale = Vector3.one * scale;
            var item = UnityEngine.Object.Instantiate(h.model, holder, false);
            item.name = h.model.name;
            holder.SetParent(hand, true);
            foreach (var t in holder.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = model.gameObject.layer;
            Tint(item);
        }

        /// A rotation whose forward is `forward` (made square to `up`) and whose up is `up`.
        static Quaternion Look(Vector3 forward, Vector3 up)
        {
            forward = Vector3.ProjectOnPlane(forward, up);
            if (forward.sqrMagnitude < 1e-8f) forward = Vector3.ProjectOnPlane(Vector3.forward, up);
            if (forward.sqrMagnitude < 1e-8f) forward = Vector3.ProjectOnPlane(Vector3.right, up);
            return Quaternion.LookRotation(forward.normalized, up.normalized);
        }

        // ---------- colours ----------
        // The props kit paints its metal, wood and cloth by the colours of the corners ("_Vertex" and
        // banner materials: a grey trim texture times the corner colour, in the author's own shader).
        // Plain Lit ignores those, so each colour becomes a part of its own with a tinted copy of the
        // material (white corners leave a part as it is).

        sealed class Split
        {
            public Mesh mesh;
            public int[] source;     // per new part: the part of the source it came from
            public Color[] tint;     // per new part: its colour (alpha 0: keep the material as it is)
        }

        static readonly Dictionary<Mesh, Split> splits = new();
        static readonly Dictionary<(Material, Color32), Material> tinted = new();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static void Tint(GameObject item)
        {
            foreach (var mf in item.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                var src = mf.sharedMesh;
                if (r == null || src == null) continue;
                var mats = r.sharedMaterials;
                if (!src.isReadable) continue;
                if (!splits.ContainsKey(src) && !Coloured(src)) { splits[src] = null; continue; }
                if (splits.TryGetValue(src, out var none) && none == null) continue;   // known to have none
                if (!splits.TryGetValue(src, out var split) || split == null || split.mesh == null) splits[src] = split = SplitByColour(src, mats);
                mf.sharedMesh = split.mesh;
                var list = new Material[split.source.Length];
                for (int i = 0; i < list.Length; i++)
                {
                    var m = split.source[i] < mats.Length ? mats[split.source[i]] : null;
                    list[i] = m == null || split.tint[i].a <= 0f ? m : Tinted(m, split.tint[i]);
                }
                r.sharedMaterials = list;
            }
        }

        /// Any corner not white?
        static bool Coloured(Mesh m)
        {
            foreach (var c in m.colors32) if (c.r < 250 || c.g < 250 || c.b < 250) return true;
            return false;
        }

        static Split SplitByColour(Mesh src, Material[] mats)
        {
            var colours = src.colors32;
            var source = new List<int>();
            var tint = new List<Color>();
            var parts = new List<List<int>>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tris = src.GetTriangles(s);
                bool byColour = s < mats.Length && mats[s] != null && colours.Length == src.vertexCount;
                if (!byColour)
                {
                    source.Add(s); tint.Add(Color.clear); parts.Add(new List<int>(tris));
                    continue;
                }
                var groups = new Dictionary<Color32, List<int>>();
                var order = new List<Color32>();
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    var c = colours[tris[i]];
                    c.a = 255;
                    if (c.r >= 250 && c.g >= 250 && c.b >= 250) c = new Color32(255, 255, 255, 0);   // white: as it is
                    if (!groups.TryGetValue(c, out var g)) { groups[c] = g = new List<int>(); order.Add(c); }
                    g.Add(tris[i]); g.Add(tris[i + 1]); g.Add(tris[i + 2]);
                }
                foreach (var c in order) { source.Add(s); tint.Add(c.a == 0 ? Color.clear : (Color)c); parts.Add(groups[c]); }
            }
            var mesh = UnityEngine.Object.Instantiate(src);
            mesh.name = src.name + " (tinted)";
            mesh.hideFlags = HideFlags.DontSave;
            mesh.subMeshCount = parts.Count;
            for (int i = 0; i < parts.Count; i++) mesh.SetTriangles(parts[i], i);
            return new Split { mesh = mesh, source = source.ToArray(), tint = tint.ToArray() };
        }

        static Material Tinted(Material m, Color32 c)
        {
            if (tinted.TryGetValue((m, c), out var done) && done != null) return done;
            var copy = new Material(m) { name = $"{m.name} {ColorUtility.ToHtmlStringRGB(c)}", hideFlags = HideFlags.DontSave };
            if (copy.HasProperty(BaseColorId)) copy.SetColor(BaseColorId, m.GetColor(BaseColorId) * (Color)c);
            return tinted[(m, c)] = copy;
        }
    }
}
