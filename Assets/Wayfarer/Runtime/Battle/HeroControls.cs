using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wayfarer.View;

namespace Wayfarer.Battle
{
    /// A hero's turn in a live battle, in our own style (UiKit): who moves and how far it can go,
    /// a button per ability (lit when it can be used now), a dash, the end of the turn. What can
    /// be done comes from Python's `legal`; this only shows it and tells BattleView what was chosen.
    sealed class HeroControls
    {
        readonly GameObject panel;
        readonly TextMeshProUGUI title, hint;
        readonly RectTransform row;

        public HeroControls(Transform parent)
        {
            var canvasGo = new GameObject("Hero Controls", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(parent, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // bottom right, above the playback buttons and clear of the log on the left
            var box = UiKit.Box(canvasGo.transform, "Turn", UiKit.Panel, new Vector2(1, 0), new Vector2(1290, 190), new Vector2(-20, 152));
            title = UiKit.Text(box.transform, "Who", 30, UiKit.Gold, TextAlignmentOptions.TopLeft, bold: true);
            UiKit.Fill(title.rectTransform, new Vector4(28, 130, 28, 16));
            hint = UiKit.Text(box.transform, "Hint", 21, UiKit.Cream * 0.9f, TextAlignmentOptions.TopRight);
            UiKit.Fill(hint.rectTransform, new Vector4(420, 130, 28, 20));
            row = UiKit.Rect(box.transform, "Buttons", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.Fill(row, new Vector4(24, 22, 24, 72));
            panel = box.gameObject;
            panel.SetActive(false);
        }

        public bool Shown => panel.activeSelf;

        public void Hide() => panel.SetActive(false);

        public struct Choice
        {
            public string Label;
            public bool Enabled, Lit;
            public Action OnClick;
        }

        public void Show(string who, string hintText, IReadOnlyList<Choice> choices)
        {
            panel.SetActive(true);
            title.text = who;
            hint.text = hintText;
            for (int i = row.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(row.GetChild(i).gameObject);
            const float gap = 10f;
            float w = Mathf.Min(220f, (1242f - gap * (choices.Count - 1)) / Mathf.Max(1, choices.Count));
            for (int i = 0; i < choices.Count; i++)
            {
                var c = choices[i];
                var sprite = !c.Enabled ? UiKit.Tab : c.Lit ? UiKit.TabLit : i == choices.Count - 1 ? UiKit.Button : UiKit.Tab;
                var b = UiKit.Box(row, c.Label, sprite, new Vector2(0, 0.5f), new Vector2(w, 72), new Vector2(i * (w + gap), 0));
                var t = UiKit.Text(b.transform, "L", 24, !c.Enabled ? UiKit.Stone * 0.8f : c.Lit ? UiKit.Gold : UiKit.Cream,
                                   TextAlignmentOptions.Center, bold: true);
                UiKit.Fill(t.rectTransform, new Vector4(8, 0, 8, 0));
                t.text = c.Label;
                if (c.Enabled)
                {
                    var click = c.OnClick;
                    UiKit.Clickable(b, () => click());
                }
            }
        }
    }
}
