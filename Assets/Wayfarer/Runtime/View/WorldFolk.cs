using System.Collections.Generic;
using UnityEngine;

namespace Wayfarer.View
{
    /// Who is who among the people: every trade its own look (hair, beard, the colours of shirt,
    /// waistcoat and breeches or skirt, a hat or a kerchief) over the two peasant models, and the
    /// work of their hands (WorkPose). Only looks: who stands where comes from the world file.
    public sealed partial class WorldView
    {
        /// How one trade looks. Where there are several of a trade, `hair`, `shirts` and `hats` are
        /// gone through in turn, so no two neighbours are alike.
        sealed class Look
        {
            public bool woman;
            public string[] hair = { "Hair_SimpleParted" };   // "+" joins: "Hair_Buzzed+Hair_Beard"
            public Color[] hairs = { Brown };
            public Color[] shirts = { Linen };
            public Color vest = new(0.33f, 0.27f, 0.17f), lower = new(0.30f, 0.21f, 0.15f);
            public Color[] vests;                              // in turn too, when given
            public string[] hats = { "" };                     // straw, cap, felt, kerchief, coif, veil
            public Color[] hatColors = { new(0.82f, 0.68f, 0.38f) };
            public float size = 0.8f;
            public string[] carries = System.Array.Empty<string>();   // Accessorize
            public string work = "";                           // WorkPose
        }

        static readonly Color Brown = new(0.30f, 0.19f, 0.11f), Dark = new(0.13f, 0.10f, 0.09f), Flaxen = new(0.78f, 0.60f, 0.33f),
                              Red = new(0.55f, 0.24f, 0.10f), Grey = new(0.62f, 0.60f, 0.57f), White = new(0.86f, 0.85f, 0.82f), Chestnut = new(0.42f, 0.25f, 0.13f);
        static readonly Color Linen = new(0.80f, 0.75f, 0.63f), Bleached = new(0.90f, 0.88f, 0.81f), Straw_ = new(0.84f, 0.70f, 0.40f);
        // dyes a village had: woad blue, madder red, weld yellow, walnut brown, and their mixtures
        static readonly Color Woad = new(0.30f, 0.42f, 0.56f), Madder = new(0.62f, 0.25f, 0.19f), Weld = new(0.76f, 0.60f, 0.25f),
                              Moss = new(0.36f, 0.43f, 0.24f), Walnut = new(0.38f, 0.26f, 0.17f), Slate = new(0.36f, 0.38f, 0.41f), Plum = new(0.43f, 0.25f, 0.34f);

        static readonly Dictionary<string, Look> Looks = new()
        {
            // the village
            ["miller"] = new() { hair = new[] { "Hair_Buzzed+Hair_Beard" }, hairs = new[] { Grey }, shirts = new[] { Bleached }, vest = new(0.72f, 0.69f, 0.62f), lower = new(0.55f, 0.52f, 0.46f), hats = new[] { "cap" }, hatColors = new[] { new Color(0.88f, 0.85f, 0.78f) }, size = 0.86f },
            ["smith"] = new() { hair = new[] { "Hair_Buzzed+Hair_Beard" }, hairs = new[] { Dark }, shirts = new[] { new Color(0.45f, 0.40f, 0.35f) }, vest = new(0.28f, 0.17f, 0.10f), lower = new(0.18f, 0.16f, 0.15f), size = 0.9f, work = "hammer" },
            ["innkeeper"] = new() { hair = new[] { "Hair_SimpleParted+Hair_Beard" }, hairs = new[] { Red }, shirts = new[] { Bleached }, vest = Madder, lower = Walnut, size = 0.86f },
            ["stallholder"] = new() { hair = new[] { "Hair_SimpleParted", "Hair_Buzzed+Hair_Beard", "Hair_Long" }, hairs = new[] { Dark, Flaxen, Chestnut }, shirts = new[] { Linen, Weld, Bleached }, vests = new[] { Woad, Moss, Plum }, vest = Woad, hats = new[] { "", "cap", "felt" }, hatColors = new[] { Walnut, Madder, Slate } },
            ["stallholder's wife"] = new() { woman = true, hair = new[] { "Hair_Long" }, hairs = new[] { Chestnut }, shirts = new[] { Bleached }, vest = Madder, lower = Woad, hats = new[] { "kerchief" }, hatColors = new[] { Weld } },
            ["buyer"] = new() { hair = new[] { "Hair_Long" }, hairs = new[] { Dark }, shirts = new[] { Woad }, vest = Walnut, hats = new[] { "felt" }, hatColors = new[] { Moss } },
            ["buyer woman"] = new() { woman = true, hair = new[] { "Hair_Buns" }, hairs = new[] { Red }, shirts = new[] { Bleached }, vest = Moss, lower = Plum, carries = new[] { "basket" }, work = "carry" },
            ["woman at the well"] = new() { woman = true, hair = new[] { "Hair_Long" }, hairs = new[] { Dark }, shirts = new[] { Linen }, vest = Woad, lower = Slate, hats = new[] { "kerchief" }, hatColors = new[] { Bleached } },
            ["girl with a bucket"] = new() { woman = true, hair = new[] { "Hair_Buns" }, hairs = new[] { Flaxen }, shirts = new[] { Bleached }, vest = Madder, lower = Weld, size = 0.72f },
            ["grandmother"] = new() { woman = true, hair = new[] { "Hair_Long" }, hairs = new[] { White }, shirts = new[] { Linen }, vest = Slate, lower = new(0.24f, 0.22f, 0.24f), hats = new[] { "kerchief" }, hatColors = new[] { new Color(0.52f, 0.50f, 0.54f) }, size = 0.74f },
            ["grandfather"] = new() { hair = new[] { "Hair_Long+Hair_Beard" }, hairs = new[] { White }, shirts = new[] { Linen }, vest = Walnut, lower = Slate, size = 0.76f, carries = new[] { "staff" } },
            ["housewife"] = new() { woman = true, hair = new[] { "Hair_Buns" }, hairs = new[] { Chestnut }, shirts = new[] { Bleached }, vest = Plum, lower = Moss, hats = new[] { "coif" }, hatColors = new[] { Bleached } },
            // gardens and fields
            ["gardener"] = new() { hair = new[] { "Hair_Buzzed" }, hairs = new[] { Chestnut }, shirts = new[] { Moss }, vest = Walnut, hats = new[] { "straw" }, hatColors = new[] { Straw_ }, work = "hoe" },
            ["gardener's wife"] = new() { woman = true, hair = new[] { "Hair_Long" }, hairs = new[] { Flaxen }, shirts = new[] { Bleached }, vest = Woad, lower = Walnut, hats = new[] { "kerchief" }, hatColors = new[] { Madder }, work = "hoe" },
            ["old woman weeding"] = new() { woman = true, hair = new[] { "Hair_Long" }, hairs = new[] { Grey }, shirts = new[] { Linen }, vest = Walnut, lower = Slate, hats = new[] { "kerchief" }, hatColors = new[] { Woad }, size = 0.75f, work = "weed" },
            ["ploughman"] = new() { hair = new[] { "Hair_SimpleParted+Hair_Beard" }, hairs = new[] { Brown }, shirts = new[] { Linen }, vest = Moss, lower = Walnut, hats = new[] { "felt" }, hatColors = new[] { Walnut }, size = 0.85f, work = "hoe" },
            ["reaper"] = new() { hair = new[] { "Hair_Buzzed", "Hair_Buzzed+Hair_Beard" }, hairs = new[] { Flaxen, Dark }, shirts = new[] { Bleached, Woad }, vests = new[] { Madder, Walnut }, hats = new[] { "straw", "coif" }, hatColors = new[] { Straw_, Bleached }, work = "reap" },
            // the meadow
            ["mower"] = new() { hair = new[] { "Hair_Buzzed+Hair_Beard", "Hair_Long", "Hair_Buzzed" }, hairs = new[] { Dark, Flaxen, Red }, shirts = new[] { Bleached, Madder, Woad }, vests = new[] { Walnut, Slate, Moss }, hats = new[] { "straw", "", "felt" }, hatColors = new[] { Straw_, Straw_, Walnut }, size = 0.83f, work = "mow" },
            ["stacker"] = new() { hair = new[] { "Hair_SimpleParted+Hair_Beard", "Hair_Buzzed" }, hairs = new[] { Red, Brown }, shirts = new[] { Weld, Linen }, vests = new[] { Walnut, Woad }, hats = new[] { "coif", "straw" }, hatColors = new[] { Bleached, Straw_ }, size = 0.85f, work = "fork" },
            ["haymaker"] = new() { woman = true, hair = new[] { "Hair_Long", "Hair_Buns" }, hairs = new[] { Chestnut, Flaxen }, shirts = new[] { Bleached, Linen }, vests = new[] { Madder, Woad }, vest = Madder, lower = Moss, hats = new[] { "kerchief", "straw" }, hatColors = new[] { Bleached, Straw_ }, work = "rake" },
            ["beekeeper"] = new() { hair = new[] { "Hair_Buzzed+Hair_Beard" }, hairs = new[] { Grey }, shirts = new[] { Bleached }, vest = new(0.74f, 0.69f, 0.56f), lower = new(0.60f, 0.54f, 0.42f), hats = new[] { "veil" }, hatColors = new[] { Straw_ }, work = "smoke" },
            // herds
            ["shepherd"] = new() { hair = new[] { "Hair_Long+Hair_Beard", "Hair_SimpleParted" }, hairs = new[] { Grey, Flaxen }, shirts = new[] { Linen, Moss }, vests = new[] { new Color(0.72f, 0.66f, 0.54f), Walnut }, hats = new[] { "felt", "straw" }, hatColors = new[] { new Color(0.46f, 0.40f, 0.31f), Straw_ }, carries = new[] { "crook" } },
            ["cowherd"] = new() { hair = new[] { "Hair_Buzzed+Hair_Beard" }, hairs = new[] { Red }, shirts = new[] { Madder }, vest = Walnut, lower = Slate, hats = new[] { "cap" }, hatColors = new[] { Moss }, size = 0.87f, carries = new[] { "staff" } },
            ["swineherd"] = new() { hair = new[] { "Hair_Long" }, hairs = new[] { Dark }, shirts = new[] { new Color(0.50f, 0.42f, 0.30f) }, vest = new(0.26f, 0.23f, 0.17f), lower = new(0.24f, 0.18f, 0.13f), hats = new[] { "coif" }, hatColors = new[] { new Color(0.47f, 0.38f, 0.26f) }, size = 0.77f, carries = new[] { "staff" } },
            ["goatherd"] = new() { hair = new[] { "Hair_SimpleParted" }, hairs = new[] { Chestnut }, shirts = new[] { Weld }, vest = Slate, hats = new[] { "felt" }, hatColors = new[] { Walnut }, size = 0.78f, carries = new[] { "crook" } },
            // the wood and the water
            ["woodcutter"] = new() { hair = new[] { "Hair_SimpleParted+Hair_Beard" }, hairs = new[] { Red }, shirts = new[] { Madder }, vest = new(0.24f, 0.20f, 0.15f), lower = Slate, size = 0.9f, work = "chop" },
            ["charcoal burner"] = new() { hair = new[] { "Hair_Buzzed+Hair_Beard" }, hairs = new[] { Dark }, shirts = new[] { new Color(0.29f, 0.27f, 0.25f) }, vest = new(0.16f, 0.15f, 0.14f), lower = new(0.15f, 0.14f, 0.13f), hats = new[] { "coif" }, hatColors = new[] { new Color(0.24f, 0.22f, 0.21f) }, carries = new[] { "staff" } },
            ["fisherman"] = new() { hair = new[] { "Hair_Buzzed+Hair_Beard" }, hairs = new[] { White }, shirts = new[] { Woad }, vest = new(0.30f, 0.31f, 0.28f), lower = new(0.35f, 0.30f, 0.23f), hats = new[] { "felt" }, hatColors = new[] { Slate } },
            ["fisher"] = new() { hair = new[] { "Hair_Long+Hair_Beard" }, hairs = new[] { Brown }, shirts = new[] { Linen }, vest = Woad, lower = Slate, hats = new[] { "cap" }, hatColors = new[] { Madder }, carries = new[] { "net" } },
            ["boatman"] = new() { hair = new[] { "Hair_Buzzed", "Hair_Long+Hair_Beard" }, hairs = new[] { Flaxen, Dark }, shirts = new[] { Linen, Moss }, vests = new[] { Madder, Slate }, hats = new[] { "straw", "cap" }, hatColors = new[] { Straw_, Woad } },
            // those one talks to
            ["herb witch"] = new() { woman = true, hair = new[] { "Hair_Long" }, hairs = new[] { Grey }, shirts = new[] { new Color(0.49f, 0.52f, 0.36f) }, vest = new(0.23f, 0.31f, 0.21f), lower = new(0.29f, 0.22f, 0.29f), hats = new[] { "kerchief" }, hatColors = new[] { new Color(0.34f, 0.40f, 0.25f) }, size = 0.78f, carries = new[] { "basket" }, work = "carry" },
            ["farmer"] = new() { woman = true, hair = new[] { "Hair_Long" }, hairs = new[] { Chestnut }, shirts = new[] { Linen }, vest = Moss, lower = Madder, hats = new[] { "kerchief" }, hatColors = new[] { Bleached }, work = "rake" },
        };

        readonly Dictionary<string, int> looked = new();          // how many of a trade are dressed already
        readonly Dictionary<(Color, Color, Color, bool), Texture2D> cloths = new();
        [System.NonSerialized] Color32[] clothSource;   // (Unity would bring it back empty after a reload)
        const int ClothSize = 512;

        /// The entry a person of this trade is made from; null: the trade has no look of its own.
        Battle.UnitModels.Entry FolkEntry(string role, out Look look, out int nth)
        {
            nth = 0;
            if (role == null || !Looks.TryGetValue(role, out look) || people == null) { look = null; return null; }
            var body = people.For(look.woman ? "new villager f" : "new villager");
            if (body == null) { look = null; return null; }
            looked.TryGetValue(role, out nth);
            looked[role] = nth + 1;
            var parts = new List<GameObject>();
            foreach (var a in body.attachments) if (a != null && !a.name.StartsWith("Hair")) parts.Add(a);   // the head
            foreach (var name in look.hair[nth % look.hair.Length].Split('+'))
                if (HairPart(name) is { } h) parts.Add(h);
            return new Battle.UnitModels.Entry
            {
                kind = role, model = body.model, controller = body.controller, props = body.props, yaw = body.yaw,
                scale = look.size, height = body.height * look.size / Mathf.Max(0.01f, body.scale),
                attachments = parts.ToArray(), hairColor = look.hairs[nth % look.hairs.Length],
                accessories = look.carries,
            };
        }

        GameObject HairPart(string name)
        {
            foreach (var e in people.entries)
                foreach (var a in e.attachments)
                    if (a != null && a.name == name) return a;
            return null;
        }

        /// Colours on the clothes, the hat on the head; `facing`: the way they look.
        void DressFolk(Transform person, Look look, int nth, Vector3 facing)
        {
            var shirt = look.shirts[nth % look.shirts.Length];
            var vest = look.vests != null ? look.vests[nth % look.vests.Length] : look.vest;
            var block = new MaterialPropertyBlock();
            foreach (var r in person.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                {
                    var m = r.sharedMaterials[i];
                    if (m == null || m.name != "MI_Peasant" || r.name.Contains("Feet")) continue;   // boots stay leather
                    var tex = Cloth(m.GetTexture(BaseMapId), shirt, vest, look.lower, r.name.Contains("Legs"));
                    if (tex == null) continue;
                    r.GetPropertyBlock(block, i);
                    block.SetTexture(BaseMapId, tex);
                    r.SetPropertyBlock(block, i);
                }
            var hat = look.hats[nth % look.hats.Length];
            if (look.woman) Skirt(person, look.lower, nth % 2 == 0 ? shirt : look.lower * 0.7f, facing);
            if (hat != "") Hat(person, hat, look.hatColors[nth % look.hatColors.Length], facing);
        }

        /// The peasants' clothes in these colours. Their texture holds a pale shirt, an olive
        /// waistcoat and dark brown breeches: each tone is redyed, its folds and shading kept; the
        /// tan leather (shoes, patches) stays. `legs`: everything dark there is breeches or skirt.
        Texture2D Cloth(Texture source, Color shirt, Color vest, Color lower, bool legs)
        {
            if (source == null) return null;
            if (cloths.TryGetValue((shirt, vest, lower, legs), out var done) && done != null) return done;
            if (clothSource == null || clothSource.Length == 0)
            {
                var rt = RenderTexture.GetTemporary(ClothSize, ClothSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(source, rt);
                var was = RenderTexture.active;
                RenderTexture.active = rt;
                var copy = new Texture2D(ClothSize, ClothSize, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, ClothSize, ClothSize), 0, 0);
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
                clothSource = copy.GetPixels32();
                Destroy(copy);
            }
            var px = new Color32[clothSource.Length];
            for (int i = 0; i < px.Length; i++)
            {
                Color c = clothSource[i];
                Color.RGBToHSV(c, out float h, out float s, out float v);
                h *= 360f;
                Color dyed;
                if (s < 0.42f && v > 0.4f) dyed = shirt * Mathf.Clamp(v / 0.62f, 0.6f, 1.15f);
                else if (s > 0.55f && v > 0.36f && h < 48f) dyed = c;   // leather
                else
                {
                    float olive = legs ? 0f : Mathf.SmoothStep(0f, 1f, (h - 29f) / 7f);
                    float shade = Mathf.Clamp(v / Mathf.Lerp(0.17f, 0.22f, olive), 0.5f, 1.45f);
                    dyed = Color.Lerp(lower, vest, olive) * (0.35f + 0.6f * shade);
                }
                dyed.a = 1f;
                px[i] = dyed;
            }
            var tex = Own(new Texture2D(ClothSize, ClothSize, TextureFormat.RGBA32, true) { name = "Folk cloth" });
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return cloths[(shirt, vest, lower, legs)] = tex;
        }

        /// A long skirt over the model's breeches, in soft folds, and an apron before it: hung on the
        /// hips (they stand or walk gently, so it need not bend with the knees).
        void Skirt(Transform person, Color color, Color apron, Vector3 facing)
        {
            Transform hips = null;
            foreach (var t in person.GetComponentsInChildren<Transform>()) if (t.name == "pelvis") hips = t;
            if (hips == null) return;
            var fwd = new Vector3(facing.x, 0f, facing.z).normalized;
            float waist = hips.position.y - person.position.y + 0.07f * person.lossyScale.y, hem = 0.12f;
            var m = new SwampMeshes();
            var p = m.For(-1);
            const int sides = 28, rows = 5;
            Vector3 P(int k, int row, float off)
            {
                float f = (float)row / rows, a = Mathf.PI * 2f * k / sides;
                float fold = (k % 2 == 0 ? 1f : -1f) * 0.016f * f;
                float r = Mathf.Lerp(0.135f, 0.34f, Mathf.Pow(f, 0.72f)) + fold + off;
                return new Vector3(Mathf.Sin(a) * r, Mathf.Lerp(waist, hem, f), Mathf.Cos(a) * r * Mathf.Lerp(0.86f, 0.95f, f));
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, bool both)
            {
                var uv = m.UV(col);
                for (int pass = 0; pass < (both ? 2 : 1); pass++)
                {
                    int i = p.v.Count;
                    p.v.Add(a); p.v.Add(b); p.v.Add(c); p.v.Add(d);
                    for (int u = 0; u < 4; u++) p.uv.Add(uv);
                    p.t.AddRange(pass == 0 ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                }
            }
            for (int k = 0; k < sides; k++)
                for (int row = 0; row < rows; row++)
                    Quad(P(k, row, 0f), P(k + 1, row, 0f), P(k + 1, row + 1, 0f), P(k, row + 1, 0f),
                         color * (k % 2 == 0 ? 1.05f : 0.9f) * (row == rows - 1 ? 0.9f : 1f), true);
            for (int k = -3; k < 3; k++)
                for (int row = 0; row < rows - 1; row++)
                    Quad(P(k, row, 0.012f), P(k + 1, row, 0.012f), P(k + 1, row + 1, 0.012f), P(k, row + 1, 0.012f), apron * (k % 2 == 0 ? 1f : 0.94f), true);
            var go = new GameObject("Skirt").transform;
            var at = hips.position;
            go.position = new Vector3(at.x, person.position.y, at.z);
            go.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            EmitModel(m, p, go, "Skirt");
            go.SetParent(person, true);
            foreach (var r in person.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name.Contains("Legs")) r.enabled = false;
        }

        /// Something on the head, hung on its bone: sizes are in heights of the head's bone.
        void Hat(Transform person, string kind, Color color, Vector3 facing)
        {
            Transform head = null;
            foreach (var t in person.GetComponentsInChildren<Transform>()) if (t.name == "Head") head = t;
            if (head == null) return;
            float tall = Mathf.Max(0.5f, head.position.y - person.position.y);
            var fwd = new Vector3(facing.x, 0f, facing.z).normalized;
            var m = new SwampMeshes();
            var p = m.For(-1);
            // built about the crown's middle, +z the way the face looks, in units of `tall`
            float U(float k) => k * tall;
            void Ring(float y0, float r0, float y1, float r1, Color c, float squash = 1.12f, int from = 0, int to = 16)
            {
                var uv = m.UV(c);
                for (int k = from; k < to; k++)
                {
                    float a = Mathf.PI * 2f * k / 16f, b = Mathf.PI * 2f * (k + 1) / 16f;
                    Vector3 P(float ang, float r, float y) => new(Mathf.Sin(ang) * U(r), U(y), Mathf.Cos(ang) * U(r) * squash);
                    foreach (bool inside in new[] { false, true })
                    {
                        int i = p.v.Count;
                        p.v.Add(P(a, r0, y0)); p.v.Add(P(b, r0, y0)); p.v.Add(P(b, r1, y1)); p.v.Add(P(a, r1, y1));
                        for (int u = 0; u < 4; u++) p.uv.Add(uv);
                        p.t.AddRange(inside ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                    }
                }
            }
            var dim = color * 0.82f;
            float tilt = -6f;
            switch (kind)
            {
                case "straw":
                case "veil":
                    Ring(-0.004f, 0.082f, -0.022f, 0.17f, color);        // the brim, a little down at its edge
                    Ring(-0.004f, 0.082f, 0.052f, 0.072f, color * 0.96f);
                    Ring(0.052f, 0.072f, 0.068f, 0f, color * 1.04f);
                    Ring(0.0f, 0.0835f, 0.016f, 0.081f, new Color(0.36f, 0.22f, 0.14f));   // the band
                    if (kind == "veil")                                    // netting from the brim down, open before the face
                        Ring(-0.02f, 0.135f, -0.15f, 0.125f, new Color(0.83f, 0.79f, 0.66f), 1.05f, 2, 14);
                    break;
                case "felt":
                    Ring(0f, 0.08f, -0.012f, 0.122f, dim);
                    Ring(0f, 0.08f, 0.045f, 0.066f, color);
                    Ring(0.045f, 0.066f, 0.066f, 0f, color * 1.06f);
                    Ring(0.003f, 0.0815f, 0.014f, 0.079f, color * 0.6f);
                    break;
                case "cap":
                    Ring(-0.004f, 0.079f, 0.018f, 0.083f, dim);
                    Ring(0.018f, 0.083f, 0.04f, 0.095f, color);
                    Ring(0.04f, 0.095f, 0.062f, 0.07f, color);
                    Ring(0.062f, 0.07f, 0.069f, 0f, color * 1.05f);
                    tilt = -10f;
                    break;
                case "coif":    // a close linen cap, over the ears and the nape
                case "kerchief":
                {
                    const int steps = 5;   // a round crown close to the skull
                    for (int k = 0; k < steps; k++)
                    {
                        float a = Mathf.PI / 2f * k / steps, b = Mathf.PI / 2f * (k + 1) / steps;
                        Ring(0.058f * Mathf.Sin(a), 0.0785f * Mathf.Cos(a), 0.058f * Mathf.Sin(b), 0.0785f * Mathf.Cos(b), color * (0.97f + 0.015f * k));
                    }
                    Ring(-0.045f, 0.0795f, 0f, 0.0785f, color * 0.96f, 1.12f, 3, 13);   // its sides and back, the face free
                    Ring(-0.085f, 0.064f, -0.045f, 0.0795f, color * 0.93f, 1.12f, 4, 12);
                    Ring(-0.006f, 0.0795f, 0.006f, 0.079f, dim);
                    if (kind == "kerchief")   // tied behind, the corner hanging to the shoulders
                    {
                        Ring(-0.14f, 0.052f, -0.07f, 0.074f, color * 0.9f, 1.25f, 6, 10);
                        m.Egg(p, new Vector3(0f, U(-0.075f), U(-0.088f)), Vector3.one * U(0.013f), dim);
                    }
                    tilt = -9f;
                    break;
                }
            }
            var go = new GameObject("Hat").transform;
            go.position = head.position + Vector3.up * U(0.098f) - fwd * U(0.006f);
            go.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(tilt, 0f, 0f);
            EmitModel(m, p, go, "Hat");
            go.SetParent(head, true);
        }

        // ---------- their work ----------

        /// The tool of a trade in both hands and the work it does (WorkPose).
        Vector3? anvilFace;   // the top of the village's anvil (its smith stands after it in the world file)

        void PutToWork(Transform person, string work, Vector3 look, int seed)
        {
            if (string.IsNullOrEmpty(work)) return;
            var m = new SwampMeshes();
            var p = m.For(-1);
            var wood = new Color(0.58f, 0.45f, 0.29f);
            var steel = new Color(0.62f, 0.64f, 0.66f);
            float length = work switch { "mow" => 1.36f, "rake" => 1.42f, "fork" => 1.36f, "hoe" => 1.3f, "chop" => 0.85f, "hammer" => 0.42f, "reap" => 0.16f, "punt" => 2.6f, _ => 0f };
            Transform tool = null, head = null, load = null;
            if (length > 0f)
            {
                // the shaft lies along +y from the working end (0) up to its butt
                tool = new GameObject($"Tool ({work})").transform;
                tool.SetParent(person.parent, false);
                m.Log(p, Vector3.zero, Vector3.up * length, work is "hammer" or "reap" ? 0.018f : 0.021f, wood, wood * 1.1f);
                if (work == "mow")   // the two nibs the hands hold
                    foreach (float at in new[] { 0.84f, 1.28f })
                        m.Log(p, Vector3.up * at, new Vector3(0f, at + 0.02f, 0.12f), 0.016f, wood, wood);
                EmitModel(m, p, tool, "Shaft");
                head = new GameObject("Head").transform;
                head.SetParent(tool, false);
                var hm = new SwampMeshes();
                var hp = hm.For(-1);
                switch (work)
                {
                    case "mow":     // local +z along the blade to its tip, flat, the edge toward +x
                        for (int k = 0; k < 7; k++)
                        {
                            float a = k / 7f, b = (k + 1) / 7f;
                            var pa = new Vector3(0.17f * a * a, 0f, 0.82f * a);
                            var pb = new Vector3(0.17f * b * b, 0f, 0.82f * b);
                            float width = 0.085f * (1f - a * 0.7f);
                            hm.Box(hp, (pa + pb) / 2f + Vector3.right * width * 0.5f, new Vector3(width * 0.5f, 0.005f, (pb - pa).magnitude * 0.55f),
                                   Quaternion.LookRotation(pb - pa), steel * (k % 2 == 0 ? 1f : 0.95f));
                        }
                        break;
                    case "rake":    // the head across (local x), teeth down
                        hm.Log(hp, new Vector3(-0.3f, 0.02f, 0f), new Vector3(0.3f, 0.02f, 0f), 0.02f, wood * 0.9f, wood);
                        for (int k = 0; k < 9; k++)
                            hm.Log(hp, new Vector3(-0.26f + k * 0.065f, 0.02f, 0f), new Vector3(-0.26f + k * 0.065f, -0.07f, 0.01f), 0.008f, wood * 1.05f, wood);
                        break;
                    case "fork":    // two wooden tines on (local +z), a little curved
                        foreach (float side in new[] { -1f, 1f })
                        {
                            hm.Log(hp, Vector3.zero, new Vector3(side * 0.085f, 0f, 0.12f), 0.014f, wood, wood);
                            hm.Log(hp, new Vector3(side * 0.085f, 0f, 0.12f), new Vector3(side * 0.09f, 0.04f, 0.42f), 0.012f, wood * 1.05f, wood);
                        }
                        break;
                    case "hoe":     // the blade square to the shaft, down and back toward the man
                        hm.Box(hp, new Vector3(0f, -0.02f, -0.07f), new Vector3(0.075f, 0.006f, 0.09f), Quaternion.Euler(-12f, 0f, 0f), steel * 0.85f);
                        break;
                    case "chop":    // an axe: the blade forward (local +z) of the shaft's end
                        hm.Box(hp, new Vector3(0f, 0.06f, 0.0f), new Vector3(0.028f, 0.05f, 0.05f), Quaternion.identity, steel * 0.7f);
                        hm.Box(hp, new Vector3(0f, 0.06f, 0.09f), new Vector3(0.014f, 0.065f, 0.05f), Quaternion.identity, steel * 0.85f);
                        hm.Box(hp, new Vector3(0f, 0.06f, 0.145f), new Vector3(0.006f, 0.085f, 0.015f), Quaternion.identity, steel * 1.1f);
                        break;
                    case "hammer":
                        hm.Box(hp, new Vector3(0f, 0.02f, 0f), new Vector3(0.035f, 0.035f, 0.085f), Quaternion.identity, steel * 0.6f);
                        break;
                    case "reap":    // a sickle: a hook from the handle's end
                        for (int k = 0; k < 9; k++)
                        {
                            float a = Mathf.PI * 1.15f * k / 9f, b = Mathf.PI * 1.15f * (k + 1) / 9f;
                            Vector3 S(float ang) => new(0f, -0.16f * Mathf.Sin(ang), 0.16f - 0.16f * Mathf.Cos(ang));
                            var d = S(b) - S(a);
                            hm.Box(hp, (S(a) + S(b)) / 2f, new Vector3(0.004f, 0.014f * (1.3f - k * 0.1f), d.magnitude * 0.55f), Quaternion.LookRotation(d, Vector3.right) * Quaternion.Euler(0f, 0f, 90f), steel);
                        }
                        break;
                }
                EmitModel(hm, hp, head, "Head");
                if (work == "fork")   // a forkful of hay, there while it goes up
                {
                    load = new GameObject("Hay").transform;
                    load.SetParent(head, false);
                    var ym = new SwampMeshes();
                    var yp = ym.For(-1);
                    var rng = new System.Random(seed);
                    var hay = new Color(0.74f, 0.66f, 0.38f);
                    ym.Egg(yp, new Vector3(0f, 0.09f, 0.26f), new Vector3(0.2f, 0.12f, 0.2f), hay);
                    for (int k = 0; k < 26; k++)
                    {
                        float a = (float)rng.NextDouble() * Mathf.PI * 2f, u = (float)rng.NextDouble();
                        var from = new Vector3(Mathf.Cos(a) * 0.15f, 0.04f + 0.12f * u, 0.26f + Mathf.Sin(a) * 0.15f);
                        ym.Log(yp, from, from + new Vector3(Mathf.Cos(a) * 0.14f, -0.06f + 0.08f * u, Mathf.Sin(a) * 0.14f), 0.006f, hay * (0.85f + 0.3f * u), hay);
                    }
                    EmitModel(ym, yp, load, "Hay");
                }
            }
            if (work == "smoke")   // a clay pot of smouldering rag, its smoke calms the bees
            {
                tool = new GameObject("Smoke pot").transform;
                tool.SetParent(person.parent, false);
                var clay = new Color(0.55f, 0.33f, 0.22f);
                m.Egg(p, new Vector3(0f, -0.03f, 0f), new Vector3(0.075f, 0.08f, 0.075f), clay);
                m.Log(p, new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0.065f, 0f), 0.042f, clay * 0.85f, new Color(0.1f, 0.08f, 0.07f));
                m.Log(p, new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0.04f, 0.15f), 0.016f, clay * 0.9f, new Color(0.1f, 0.08f, 0.07f));   // the spout
                EmitModel(m, p, tool, "Pot");
                tool.position = person.position + Vector3.up + look * 0.4f;
                Air(tool, "Smoke", tool.position + Vector3.up * 0.25f + look * 0.12f, new Vector3(0.1f, 0.12f, 0.1f), Own(SoftDot()), false,
                    max: 14, size: (0.14f, 0.34f), life: (1.4f, 2.6f), color: new Color(0.86f, 0.86f, 0.84f, 0.35f), speed: 0.16f, noise: 0.12f);
            }
            if (person.TryGetComponent<Animator>(out var animator)) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // the pose is laid over the clip's each frame
            Vector3? aim = null;
            Transform tongs = null;
            if (work == "hammer" && anvilFace is { } face)
            {
                aim = face;
                // up to the anvil, as near as one works at it
                var gap = Vector3.ProjectOnPlane(face - person.position, Vector3.up);
                if (gap.magnitude is > 0.74f and < 1.6f) person.position += gap.normalized * (gap.magnitude - 0.74f);
                tongs = new GameObject("Tongs").transform;   // local +z from the hand to the iron
                tongs.SetParent(person.parent, false);
                var tm = new SwampMeshes();
                var tp = tm.For(-1);
                foreach (float s in new[] { -1f, 1f })
                {
                    tm.Log(tp, new Vector3(s * 0.022f, 0f, -0.1f), new Vector3(s * 0.006f, 0f, 0.22f), 0.008f, steel * 0.5f, steel * 0.5f);
                    tm.Log(tp, new Vector3(s * 0.006f, 0f, 0.22f), new Vector3(s * 0.016f, 0f, 0.31f), 0.008f, steel * 0.5f, steel * 0.5f);
                }
                tm.Box(tp, new Vector3(0f, 0f, 0.37f), new Vector3(0.016f, 0.014f, 0.1f), Quaternion.identity, new Color(1f, 0.42f, 0.1f));   // the iron, hot from the forge
                EmitModel(tm, tp, tongs, "Tongs");
            }
            person.gameObject.AddComponent<WorkPose>().Begin(person, look, work, tool, head, load, length, seed, aim, tongs);
        }
    }
}
