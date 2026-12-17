using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Wayfarer.View
{
    /// The look of the game's screens: Valheim's way of laying things out (framed panels, tabs, a
    /// grid of slots, a detail pane), in the colours of our own places. Every sprite is drawn in
    /// code, so there are no image files to keep.
    public static class UiKit
    {
        // the palette, taken from the world
        public static readonly Color Pine = new(0.09f, 0.15f, 0.11f, 0.94f);      // panels: deep forest
        public static readonly Color PineLight = new(0.13f, 0.21f, 0.15f, 0.96f);
        public static readonly Color Moss = new(0.05f, 0.09f, 0.07f, 0.92f);      // slots
        public static readonly Color Wood = new(0.55f, 0.40f, 0.25f);             // frames: the fences
        public static readonly Color WoodLight = new(0.74f, 0.56f, 0.35f);
        public static readonly Color Cream = new(0.93f, 0.88f, 0.76f);            // text: the house walls
        public static readonly Color Gold = new(1f, 0.82f, 0.30f);                // headings, selection: the star
        public static readonly Color Terracotta = new(0.72f, 0.30f, 0.20f);       // buttons, what matters: the roofs
        public static readonly Color Stone = new(0.58f, 0.58f, 0.56f);            // done, unavailable
        public static readonly Color Grass = new(0.47f, 0.70f, 0.33f);            // health

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // The sprites are drawn once and kept; a second Play without a domain reload keeps these
        // fields but Unity has destroyed their textures (a destroyed object only == null by Unity's
        // own check, which ??= skips), so a sprite is drawn again if it or its texture is gone.
        static bool Alive(Sprite s) => s != null && s.texture != null;

        static Sprite panel, slot, slotLit, button, tab, tabLit, dot, disc;

        /// A gold dot with a dark ring: "you are here".
        public static Sprite Dot => Alive(dot) ? dot : dot = MakeDot(32);
        /// As Dot, but white inside a dark ring: tinted by the Image's colour.
        public static Sprite Disc => Alive(disc) ? disc : disc = MakeDot(32, Color.white);

        static Sprite MakeDot(int size, Color? fill = null)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;   // 0 centre, 1 edge
                var inner = fill ?? Gold;
                var col = d < 0.62f ? Color.Lerp(Color.Lerp(inner, Color.white, 0.35f), inner, d / 0.62f) : new Color(0.08f, 0.10f, 0.07f);
                col.a = Mathf.Clamp01((1f - d) * size * 0.5f);
                px[y * size + x] = col;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        public static Sprite Panel => Alive(panel) ? panel : panel = Frame(64, Pine, Wood, WoodLight, 6, rivets: true);
        public static Sprite Slot => Alive(slot) ? slot : slot = Frame(48, Moss, new Color(0.03f, 0.05f, 0.04f), Wood * 0.8f, 3, inset: true);
        public static Sprite SlotLit => Alive(slotLit) ? slotLit : slotLit = Frame(48, new Color(0.12f, 0.16f, 0.09f, 0.95f), Gold * 0.8f, Gold, 3, inset: true);
        public static Sprite Button => Alive(button) ? button : button = Frame(48, Terracotta, Terracotta * 0.6f, Gold * 0.9f, 3);
        public static Sprite Tab => Alive(tab) ? tab : tab = Frame(48, PineLight, Wood * 0.7f, Wood, 3);
        public static Sprite TabLit => Alive(tabLit) ? tabLit : tabLit = Frame(48, new Color(0.20f, 0.27f, 0.17f, 0.98f), Gold * 0.7f, Gold, 3);

        /// A 9-sliced frame: fill, a border (dark outside, light inner line), optionally brass rivets
        /// in the corners or a sunken look (darker top edge).
        static Sprite Frame(int size, Color fill, Color edge, Color line, int border, bool rivets = false, bool inset = false)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            var rng = new System.Random(size * 31 + border);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));   // distance from the edge
                Color c;
                if (d < border - 1) c = Color.Lerp(edge, edge * 1.25f, (float)rng.NextDouble() * 0.5f);   // grain in the wood
                else if (d == border - 1) c = line;
                else
                {
                    c = fill;
                    if (inset && y > size - border - 6) c = Color.Lerp(fill * 0.6f, fill, (size - border - y) / 6f);   // shadow under the top edge
                    c *= 0.97f + 0.06f * (float)rng.NextDouble();
                    c.a = fill.a;
                }
                // rounded corners
                int cx = Mathf.Min(x, size - 1 - x), cy = Mathf.Min(y, size - 1 - y);
                if (cx + cy < 3) c.a = 0f;
                px[y * size + x] = c;
            }
            if (rivets)
                foreach (var (rx, ry) in new[] { (border + 3, border + 3), (size - border - 4, border + 3), (border + 3, size - border - 4), (size - border - 4, size - border - 4) })
                    for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        if (dx * dx + dy * dy <= 4)
                            px[(ry + dy) * size + rx + dx] = Color.Lerp(Gold, Color.white, dx + dy < -1 ? 0.4f : 0f) * (dx + dy > 1 ? 0.7f : 1f);
            tex.SetPixels(px);
            tex.Apply(false, true);
            int b = border + (rivets ? 8 : 3);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                 new Vector4(b, b, b, b));
        }

        // ---------- building blocks ----------

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                         Vector2 size, Vector2 offset)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
            return rt;
        }

        public static Image Box(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 size, Vector2 offset, Vector2? pivot = null)
        {
            var rt = Rect(parent, name, anchor, anchor, pivot ?? anchor, size, offset);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        /// Fill the parent, inset by `pad` (left, bottom, right, top).
        public static RectTransform Fill(RectTransform rt, Vector4 pad)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad.x, pad.y);
            rt.offsetMax = new Vector2(-pad.z, -pad.w);
            return rt;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, float size, Color color,
                                           TextAlignmentOptions align = TextAlignmentOptions.TopLeft, bool bold = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.richText = true;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            if (bold) t.fontStyle = FontStyles.Bold;
            t.outlineWidth = 0.12f;
            t.outlineColor = new Color32(10, 16, 12, 200);
            return t;
        }

        public static Button Clickable(Image img, UnityAction onClick)
        {
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.12f, 1.08f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            b.colors = colors;
            // no keyboard focus: else Enter or Space would press the last clicked button again
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() =>
            {
                if (UnityEngine.EventSystems.EventSystem.current != null)
                    UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                onClick();
            });
            return b;
        }

        public static Image Icon(Transform parent, Sprite sprite, Vector4 pad)
        {
            var go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Fill((RectTransform)go.transform, pad);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.enabled = sprite != null;
            return img;
        }
    }
}
