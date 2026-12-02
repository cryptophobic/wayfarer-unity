using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.Battle
{
    /// Doll-like (slimmer, longer-limbed) KayKit people. Squeezing a bone in the usual hierarchy
    /// would shear everything hanging from it (narrow the chest and the arms skew), so the meshes
    /// are moved onto a second, flat skeleton: the animation still plays on the original bones, and
    /// after it, every frame, each copy takes its bone's turn and its own length and thickness;
    /// the bones below follow the stretched ones, and the whole body is lifted so the lower foot
    /// stands where it stood. Things held or worn on a bone (swords, hats) move to its copy.
    /// Only on models with the KayKit skeleton; UnitModels.Dress adds it. The shape is read live
    /// from the UnitModels asset ("Пропорции людей"), so it can be tuned in Play and it stays.
    [DisallowMultipleComponent]
    public sealed class Proportions : MonoBehaviour
    {
        enum Part { None, Torso, Head, Arm, Hand, Leg, Foot }

        sealed class Bone
        {
            public Transform orig, copy;
            public int parent = -1;
            public Part part;
            public int along = 1;   // which local axis runs along the bone (0 x, 1 y, 2 z)
        }

        readonly List<Bone> bones = new();
        readonly HashSet<Transform> skeleton = new();
        int footL = -1, footR = -1, head = -1;
        Vector3[] pos;
        float extra;

        /// Add to a KayKit model (null for any other); call right after instantiating, in its rest pose.
        public static Proportions Fit(Transform model)
        {
            if (Find(model, "upperleg.l") == null || Find(model, "head") == null || Find(model, "hips") == null) return null;
            if (!model.TryGetComponent<Proportions>(out var p)) p = model.gameObject.AddComponent<Proportions>();
            return p;
        }

        /// How much taller the shape makes it, in the model's own units (times its scale for the world).
        public float ExtraHeight => extra;

        void Awake()
        {
            var hips = Find(transform, "hips");
            var top = hips.parent != null && hips.parent != transform ? hips.parent : hips;   // the "root" bone
            Collect(top, -1);
            foreach (var b in bones) skeleton.Add(b.orig);

            // the copies hang straight under the model, so a squeeze never reaches another bone
            var byOrig = new Dictionary<Transform, Transform>();
            foreach (var b in bones)
            {
                b.copy = new GameObject(b.orig.name + " (doll)").transform;
                b.copy.SetParent(transform, false);
                byOrig[b.orig] = b.copy;
            }
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var list = smr.bones;
                for (int i = 0; i < list.Length; i++)
                    if (list[i] != null && byOrig.TryGetValue(list[i], out var c)) list[i] = c;
                smr.bones = list;
                smr.updateWhenOffscreen = true;   // its bounds follow the copies
            }
            pos = new Vector3[bones.Count];

            // in the rest pose: how much taller (for the label above the head)
            Apply();
            if (head >= 0)
                extra = transform.InverseTransformPoint(bones[head].copy.position).y - transform.InverseTransformPoint(bones[head].orig.position).y;
        }

        void Collect(Transform t, int parent)
        {
            if (t.GetComponent<Renderer>() != null) return;   // a held thing, not a bone
            var b = new Bone { orig = t, parent = parent, part = PartOf(t.name) };
            int index = bones.Count;
            bones.Add(b);
            if (t.name == "foot.l") footL = index;
            if (t.name == "foot.r") footR = index;
            if (t.name == "head") head = index;
            Transform next = null;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.GetComponent<Renderer>() != null) continue;
                if (next == null) next = c;
                Collect(c, index);
            }
            if (next != null)
            {
                var d = Quaternion.Inverse(t.rotation) * (next.position - t.position);
                var a = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z));
                b.along = a.x > a.y && a.x > a.z ? 0 : a.z > a.y ? 2 : 1;
            }
        }

        static Part PartOf(string n)
        {
            if (n == "hips" || n == "spine" || n == "chest") return Part.Torso;
            if (n == "head") return Part.Head;
            if (n.StartsWith("upperarm") || n.StartsWith("lowerarm")) return Part.Arm;
            if (n.StartsWith("wrist") || n.StartsWith("hand") && !n.StartsWith("handslot")) return Part.Hand;
            if (n.StartsWith("upperleg") || n.StartsWith("lowerleg")) return Part.Leg;
            if (n.StartsWith("foot") || n.StartsWith("toes")) return Part.Foot;
            return Part.None;
        }

        Vector3 ShapeOf(Bone b, UnitModels.DollShape s)
        {
            if (!s.on) return Vector3.one;
            float len, thick;
            switch (b.part)
            {
                case Part.Torso: len = s.torsoLength; thick = s.torsoThickness; break;
                case Part.Head: return Vector3.one * s.head;
                case Part.Arm: len = s.armLength; thick = s.armThickness; break;
                case Part.Hand: return Vector3.one * s.hands;
                case Part.Leg: len = s.legLength; thick = s.legThickness; break;
                case Part.Foot: return Vector3.one * s.feet;
                default: return Vector3.one;
            }
            var v = Vector3.one * thick;
            v[b.along] = len;
            return v;
        }

        void LateUpdate() => Apply();

        void Apply()
        {
            var s = UnitModels.Doll;
            float own = Mathf.Max(1e-5f, transform.lossyScale.x);
            for (int i = 0; i < bones.Count; i++)
            {
                var b = bones[i];
                if (b.parent < 0) { pos[i] = b.orig.position; continue; }
                var p = bones[b.parent];
                var offset = Quaternion.Inverse(p.orig.rotation) * (b.orig.position - p.orig.position);
                pos[i] = pos[b.parent] + p.orig.rotation * Vector3.Scale(ShapeOf(p, s), offset);
            }

            // stand the lower foot where the animation put it
            var up = transform.up;
            var lift = Vector3.zero;
            if (footL >= 0 && footR >= 0)
            {
                float was = Mathf.Min(Vector3.Dot(bones[footL].orig.position, up), Vector3.Dot(bones[footR].orig.position, up));
                float now = Mathf.Min(Vector3.Dot(pos[footL], up), Vector3.Dot(pos[footR], up));
                lift = up * (was - now);
            }

            for (int i = 0; i < bones.Count; i++)
            {
                var b = bones[i];
                b.copy.SetPositionAndRotation(pos[i] + lift, b.orig.rotation);
                b.copy.localScale = ShapeOf(b, s) * (b.orig.lossyScale.x / own);
                // something newly held or worn on the bone (a sword, a hat) goes to its copy
                for (int c = b.orig.childCount - 1; c >= 0; c--)
                {
                    var child = b.orig.GetChild(c);
                    if (!skeleton.Contains(child)) child.SetParent(b.copy, false);
                }
            }
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = Find(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
