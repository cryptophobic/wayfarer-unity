using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wayfarer.View;

namespace Wayfarer.Battle
{
    /// A hero's turn in a live battle, in the HUD's left column (UiKit): who moves, a hint, a
    /// button per ability one under another (lit when it can be used now), a dash, and the end of
    /// the turn at the bottom. Between the heroes' turns it says whose turn it is. What can be
    /// done comes from Python's `legal`; this only shows it and tells BattleView what was chosen.
    sealed class HeroControls
    {
        const float ButtonH = 62f, Spacing = 8f;
        const float CardH = 214f;
        readonly TextMeshProUGUI title, stats, hint;
        readonly Image face;
        readonly RectTransform list, endSlot;

        /// Who moves: a portrait, the name, the numbers (rich text).
        public struct Card
        {
            public string Name, Stats;
            public Sprite Portrait;
        }

        public HeroControls(RectTransform column)
        {
            // the card: a portrait in a slot, the name beside it, the numbers under both
            var slot = UiKit.Box(column, "Portrait", UiKit.Slot, new Vector2(0, 1), new Vector2(108, 108), new Vector2(0, 0));
            face = UiKit.Icon(slot.transform, null, new Vector4(4, 4, 4, 4));
            title = UiKit.Text(column, "Who", 28, UiKit.Gold, TextAlignmentOptions.MidlineLeft, bold: true);
            Top(title.rectTransform, 0, 108);
            title.rectTransform.offsetMin = new Vector2(122, title.rectTransform.offsetMin.y);
            stats = UiKit.Text(column, "Stats", 21, UiKit.Cream, TextAlignmentOptions.TopLeft);
            Top(stats.rectTransform, 118, CardH - 118);
            stats.lineSpacing = 6f;
            hint = UiKit.Text(column, "Hint", 19, UiKit.Cream * 0.8f, TextAlignmentOptions.TopLeft);
            Top(hint.rectTransform, CardH + 6, 54);
            list = UiKit.Rect(column, "Buttons", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.Fill(list, new Vector4(0, ButtonH + 20, 0, CardH + 70));
            endSlot = UiKit.Rect(column, "End", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, ButtonH + 6), Vector2.zero);
            Idle(default, "");
        }

        void SetCard(Card c)
        {
            title.text = c.Name ?? "";
            stats.text = c.Stats ?? "";
            face.sprite = c.Portrait;
            face.enabled = c.Portrait != null;
        }

        static void Top(RectTransform rt, float from, float height)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(-8, height);
            rt.anchoredPosition = new Vector2(4, -from);
        }

        /// Whether the hero's buttons are up (its turn).
        public bool Shown { get; private set; }

        public struct Choice
        {
            public string Label;
            public bool Enabled, Lit;
            public Action OnClick;
        }

        Card lastCard;
        string lastHint = "";
        IReadOnlyList<Choice> lastChoices = Array.Empty<Choice>();
        int focus = -1;   // the button the d-pad is on; -1: none (the mouse or the board has it)

        /// The d-pad is on a button (the gamepad's cross presses it).
        public bool PadFocus => focus >= 0 && focus < lastChoices.Count;

        /// The battle is over and its one button waits (the cross presses it).
        public bool Finishing { get; private set; }

        /// Up / down on the d-pad: the next button that can be pressed now.
        public void PadMove(int step)
        {
            int n = lastChoices.Count;
            if (n == 0) return;
            int i = focus < 0 ? (step > 0 ? -1 : n) : focus;
            for (int k = 0; k < n; k++)
            {
                i = (i + step + n) % n;
                if (lastChoices[i].Enabled) { focus = i; Render(); return; }
            }
        }

        public void PadPress()
        {
            if (!PadFocus && Finishing) PadMove(1);
            if (PadFocus && lastChoices[focus].Enabled) lastChoices[focus].OnClick?.Invoke();
        }

        /// The board has the gamepad's attention again: no button lit by the d-pad.
        public void DropFocus()
        {
            if (focus < 0) return;
            focus = -1;
            Render();
        }

        /// Not a hero's turn: no buttons; the card of whoever moves, and a line.
        public void Idle(Card who, string line)
        {
            Shown = false;
            Finishing = false;
            lastChoices = Array.Empty<Choice>();
            focus = -1;
            Clear();
            SetCard(who);
            hint.text = line;
        }

        public void Hide() => Idle(default, "");

        /// The battle is over: the card, a line, and one button at the bottom.
        public void Finish(Card who, string line, string label, Action onClick)
        {
            Idle(who, line);
            Show(who, line, new[] { new Choice { Label = label, Enabled = true, OnClick = onClick } });
            Shown = false;
            Finishing = true;
        }

        /// The last choice goes to the bottom (the end of the turn); the rest stack from the top.
        public void Show(Card who, string hintText, IReadOnlyList<Choice> choices, int padFocus = -2)
        {
            Shown = true;
            Finishing = false;
            lastCard = who;
            lastHint = hintText;
            lastChoices = choices;
            if (padFocus != -2) focus = padFocus;
            if (focus >= choices.Count || focus >= 0 && !choices[focus].Enabled) focus = -1;
            Render();
        }

        void Render()
        {
            var choices = lastChoices;
            Clear();
            SetCard(lastCard);
            hint.text = lastHint;
            for (int i = 0; i < choices.Count; i++)
            {
                bool last = i == choices.Count - 1;
                var c = choices[i];
                if (i == focus) c.Lit = true;   // the d-pad is here
                var sprite = !c.Enabled ? UiKit.Tab : c.Lit ? UiKit.TabLit : last ? UiKit.Button : UiKit.Tab;
                var parent = last ? endSlot : list;
                var b = UiKit.Box(parent, c.Label, sprite, new Vector2(0.5f, 1), new Vector2(0, ButtonH), Vector2.zero, new Vector2(0.5f, 1));
                var rt = b.rectTransform;
                rt.anchorMin = new Vector2(0, 1);
                rt.anchorMax = new Vector2(1, 1);
                rt.sizeDelta = new Vector2(0, ButtonH);
                rt.anchoredPosition = new Vector2(0, last ? 0 : -i * (ButtonH + Spacing));
                var t = UiKit.Text(b.transform, "L", 24, !c.Enabled ? UiKit.Stone * 0.8f : c.Lit ? UiKit.Gold : UiKit.Cream,
                                   TextAlignmentOptions.Center, bold: true);
                UiKit.Fill(t.rectTransform, new Vector4(10, 0, 10, 0));
                t.text = c.Label;
                if (c.Enabled)
                {
                    var click = c.OnClick;
                    UiKit.Clickable(b, () => click());
                }
            }
        }

        void Clear()
        {
            foreach (var p in new[] { list, endSlot })
                for (int i = p.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(p.GetChild(i).gameObject);
        }
    }
}
