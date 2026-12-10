using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wayfarer.View;

namespace Wayfarer.Battle
{
    /// The battle's screen in our own style (UiKit), laid out around the arena rather than over
    /// it: a strip at the top (who fights whom, the round, whose turn; the turn order; the log
    /// button), a column on the left (a live battle: the hero's turn, HeroControls; a
    /// recorded one: playback), the course of the battle in a column on the right that can be
    /// folded away. The 3D view is drawn only in what is left (ArenaViewport). 1920x1080 reference.
    sealed class BattleHud
    {
        const float TitleW = 760f, LogButtonW = 250f, SlotW = 78f, SlotStep = 86f, FaceH = 64f;
        public const float TopH = 118f, LeftW = 330f, RightW = 430f, Gap = 10f;
        const int LogLines = 22;
        const string LogPref = "wayfarer.battle.log";
        static readonly Regex Numbers = new(@"([−-]\d+)");

        readonly BattleView view;
        readonly RectTransform canvasRt, arena, right;
        readonly TextMeshProUGUI title, status, logText, logLabel;
        readonly RectTransform queueRow;
        readonly List<QueueSlot> queueSlots = new();
        readonly TextMeshProUGUI playLabel, speedLabel;   // recorded battles only
        bool logOn;

        /// The left column's inside, for HeroControls.
        public RectTransform ActionsColumn { get; }

        public BattleHud(Transform parent, BattleView view)
        {
            this.view = view;
            try { logOn = PlayerPrefs.GetInt(LogPref, 1) == 1; } catch (Exception) { logOn = true; }
            var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(parent, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRt = (RectTransform)canvasGo.transform;
            var c = canvasGo.transform;

            arena = UiKit.Rect(c, "Arena", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // top: who fights whom, the round and whose turn; buttons on the right
            var top = Strip(c, "Top", new Vector4(Gap, 0, Gap, Gap), TopH, true);
            title = UiKit.Text(top, "Title", 32, UiKit.Gold, TextAlignmentOptions.TopLeft, bold: true);
            LeftBlock(title.rectTransform, 60, 16);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.overflowMode = TextOverflowModes.Truncate;
            status = UiKit.Text(top, "Status", 26, UiKit.Cream, TextAlignmentOptions.BottomLeft);
            LeftBlock(status.rectTransform, 16, 60);
            status.textWrappingMode = TextWrappingModes.NoWrap;
            status.overflowMode = TextOverflowModes.Truncate;
            logLabel = Button(top, "LogToggle", Lang.T("battle.log"), ToggleLog, new Vector2(1, 0.5f), new Vector2(LogButtonW, 64), new Vector2(-20, 0));

            // between them: who acts now and after, left to right
            queueRow = UiKit.Rect(top, "Queue", Vector2.zero, Vector2.one, new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            queueRow.offsetMin = new Vector2(28 + TitleW + 20, 6);
            queueRow.offsetMax = new Vector2(-(20 + LogButtonW + 24), -6);

            // left: actions (live) or playback (recorded)
            var left = Column(c, "Left", true, LeftW);
            ActionsColumn = UiKit.Rect(left, "Inside", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.Fill(ActionsColumn, new Vector4(20, 20, 20, 20));
            if (!view.Live)
            {
                var head = UiKit.Text(ActionsColumn, "Heading", 26, UiKit.Gold, TextAlignmentOptions.TopLeft, bold: true);
                UiKit.Fill(head.rectTransform, new Vector4(4, 0, 0, 0));
                head.text = Lang.T("battle.replay");
                var labels = new[] { Lang.T("battle.play"), Lang.T("battle.stepForward"), Lang.T("battle.stepBack"), Lang.T("battle.next"),
                                     Lang.T("battle.prev"), Lang.T("battle.speed", "x1") };
                var actions = new Action[] { view.TogglePlay, view.StepForward, view.StepBack, () => view.NextBattle(1), () => view.NextBattle(-1), view.CycleSpeed };
                for (int i = 0; i < labels.Length; i++)
                {
                    var t = Button(ActionsColumn, labels[i], labels[i], actions[i], new Vector2(0.5f, 1), new Vector2(LeftW - 40, 60),
                                   new Vector2(0, -56 - i * 68), new Vector2(0.5f, 1));
                    if (i == 0) playLabel = t;
                    if (i == 5) speedLabel = t;
                }
            }

            // right: the course of the battle
            right = Column(c, "Log", false, RightW);
            var heading = UiKit.Text(right, "Heading", 26, UiKit.Gold, TextAlignmentOptions.TopLeft, bold: true);
            var hr = heading.rectTransform;
            hr.anchorMin = new Vector2(0, 1);
            hr.anchorMax = new Vector2(1, 1);
            hr.pivot = new Vector2(0.5f, 1);
            hr.sizeDelta = new Vector2(-48, 44);
            hr.anchoredPosition = new Vector2(0, -20);
            heading.text = Lang.T("battle.log");
            var lines = UiKit.Box(right, "Lines", UiKit.Slot, Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Fill(lines.rectTransform, new Vector4(14, 14, 14, 72));
            logText = UiKit.Text(lines.transform, "Text", 21, UiKit.Cream, TextAlignmentOptions.BottomLeft);
            UiKit.Fill(logText.rectTransform, new Vector4(14, 10, 12, 10));
            logText.overflowMode = TextOverflowModes.Truncate;

            Layout();
        }

        /// The left part of the top strip, TitleW wide, `bottom` and `top` in from its edges.
        static void LeftBlock(RectTransform rt, float bottom, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 0.5f);
            rt.offsetMin = new Vector2(28, bottom);
            rt.offsetMax = new Vector2(28 + TitleW, -top);
        }

        /// A panel across the top (or bottom) `height` tall, inset by `pad` (left, bottom, right, top).
        static RectTransform Strip(Transform parent, string name, Vector4 pad, float height, bool topSide)
        {
            var img = UiKit.Box(parent, name, UiKit.Panel, Vector2.zero, Vector2.zero, Vector2.zero);
            var rt = img.rectTransform;
            float y = topSide ? 1f : 0f;
            rt.anchorMin = new Vector2(0, y);
            rt.anchorMax = new Vector2(1, y);
            rt.pivot = new Vector2(0.5f, y);
            rt.sizeDelta = new Vector2(-(pad.x + pad.z), height);
            rt.anchoredPosition = new Vector2((pad.x - pad.z) / 2f, topSide ? -pad.w : pad.y);
            return rt;
        }

        /// A full-height column under the top strip, on the left or the right.
        static RectTransform Column(Transform parent, string name, bool leftSide, float width)
        {
            var img = UiKit.Box(parent, name, UiKit.Panel, Vector2.zero, Vector2.zero, Vector2.zero);
            var rt = img.rectTransform;
            float x = leftSide ? 0f : 1f;
            rt.anchorMin = new Vector2(x, 0);
            rt.anchorMax = new Vector2(x, 1);
            rt.pivot = new Vector2(x, 0.5f);
            rt.sizeDelta = new Vector2(width, -(TopH + 3 * Gap));
            rt.anchoredPosition = new Vector2(leftSide ? Gap : -Gap, -(TopH + Gap) / 2f + Gap / 2f);
            return rt;
        }

        public void ToggleLog()
        {
            logOn = !logOn;
            try { PlayerPrefs.SetInt(LogPref, logOn ? 1 : 0); } catch (Exception) { }
            Layout();
            view.ArenaChanged();
        }

        void Layout()
        {
            right.gameObject.SetActive(logOn);
            logLabel.text = Lang.T(logOn ? "battle.logHide" : "battle.log");
            float l = LeftW + 2 * Gap, r = logOn ? RightW + 2 * Gap : Gap;
            arena.offsetMin = new Vector2(l, Gap);
            arena.offsetMax = new Vector2(-r, -(TopH + 2 * Gap));
        }

        /// Where the 3D arena is drawn, as a camera viewport (0..1 of the screen).
        /// Worked out from the screen size the way the CanvasScaler scales (1920x1080, match 0.5), so
        /// it is right on the first frame too, before the canvas has laid itself out.
        public Rect ArenaViewport()
        {
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            float k = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(w / 1920f, 2f), Mathf.Log(h / 1080f, 2f), 0.5f));
            float l = (LeftW + 2 * Gap) * k, r = (logOn ? RightW + 2 * Gap : Gap) * k;
            float b = Gap * k, t = (TopH + 2 * Gap) * k;
            var rect = Rect.MinMaxRect(l / w, b / h, 1f - r / w, 1f - t / h);
            return rect.width > 0.05f && rect.height > 0.05f ? rect : new Rect(0, 0, 1, 1);
        }

        public void Say(string message)
        {
            status.text = message;
            title.text = "";
            ShowQueue(null, null);
            logText.text = "";
        }

        /// The last lines, the newest bright and the older ones fading; damage stands out.
        public void SetLog(List<string> lines)
        {
            int from = Mathf.Max(0, lines.Count - LogLines);
            var shown = lines.GetRange(from, lines.Count - from);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < shown.Count; i++)
            {
                float age = (shown.Count - 1 - i) / (float)LogLines;   // 0 newest
                var col = i == shown.Count - 1 ? UiKit.Cream : Color.Lerp(UiKit.Cream * 0.92f, UiKit.Stone * 0.8f, age);
                var text = Numbers.Replace(shown[i], $"<color=#{UiKit.Hex(Color.Lerp(UiKit.Terracotta, Color.white, 0.25f))}><b>$1</b></color>");
                sb.Append($"<color=#{UiKit.Hex(col)}>{text}</color>");
                if (i < shown.Count - 1) sb.Append('\n');
            }
            logText.text = sb.ToString();
        }

        public void Refresh()
        {
            var r = view.Record;
            if (playLabel != null) playLabel.text = Lang.T(view.Playing ? "battle.pause" : "battle.play");
            if (speedLabel != null) speedLabel.text = Lang.T("battle.speed", view.SpeedLabel);
            if (r == null) { ShowQueue(null, null); return; }
            string Side(int side) => string.Join(", ", r.Units.Where(u => u.side == side).Select(u => BattleText.Name(r, u.id)));
            title.text = $"{Side(0)}  <color=#{UiKit.Hex(UiKit.Cream)}>{Lang.T("battle.versus")}</color>  {Side(1)}";
            var s = r.Frame(view.CurrentFrame);
            string Dim(string t) => $"<color=#{UiKit.Hex(UiKit.Stone)}>{t}</color>";
            var line = $"{Dim(Lang.T("battle.round"))} {s.round}";
            if (!view.Live) line += $"    {Dim(Lang.T("battle.step"))} {view.CurrentFrame}/{r.Frames - 1}";
            if (s.winner >= 0) line += $"    <color=#{UiKit.Hex(UiKit.Gold)}><b>{BattleText.Winner(s.winner)}</b></color>";
            else if (s.active >= 0) line += $"    {Dim(Lang.T("battle.acts"))} <color=#{UiKit.Hex(UiKit.Gold)}>{BattleText.Name(r, s.active)}</color>";
            string where = view.Live ? r.Doc.source : $"{view.BattleIndex + 1}/{view.BattleCount}  {r.Doc.source}";
            status.text = line + $"    <size=17>{Dim(where)}</size>";
            ShowQueue(r, s);
        }

        // ---------- the turn order ----------

        sealed class QueueSlot
        {
            public GameObject Root;
            public Image Frame, Face, Side;
            public TextMeshProUGUI Hp, Spirit, Initials;
        }

        /// Who acts, left to right: the active unit, the rest of this round, then the next round
        /// (Python's `queue` and `next`). As many as there are living units, fewer if the strip is
        /// narrow; a unit may stand twice (Rhen waits to the end of this round and leads the next)
        /// and then the one at the end drops out.
        void ShowQueue(BattleRecord r, StateJson s)
        {
            var order = new List<int>();
            if (r != null && s != null && s.winner < 0)
            {
                var alive = new HashSet<int>(s.units.Where(u => u.alive).Select(u => u.id));
                if (s.queue != null) order.AddRange(s.queue.Where(alive.Contains));
                else if (s.active >= 0) order.Add(s.active);   // an older file: only who acts now
                if (s.next != null) order.AddRange(s.next.Where(alive.Contains));
                float width = queueRow.rect.width > 1f ? queueRow.rect.width
                    : canvasRt.rect.width - (28 + TitleW + 20) - (20 + LogButtonW + 24) - 2 * Gap;
                int fits = Mathf.Max(1, Mathf.FloorToInt((width - SlotW) / SlotStep) + 1);
                int count = Mathf.Min(order.Count, Mathf.Min(alive.Count, fits));
                order.RemoveRange(count, order.Count - count);
            }
            while (queueSlots.Count < order.Count) queueSlots.Add(NewSlot(queueSlots.Count));
            for (int i = 0; i < queueSlots.Count; i++)
            {
                var slot = queueSlots[i];
                slot.Root.SetActive(i < order.Count);
                if (i >= order.Count) continue;
                var info = r.Unit(order[i]);
                var now = Array.Find(s.units, u => u.id == order[i]);
                slot.Frame.sprite = i == 0 ? UiKit.SlotLit : UiKit.Slot;
                var face = view.PortraitOf(info?.kind);
                slot.Face.sprite = face;
                slot.Face.enabled = face != null;
                slot.Initials.text = face == null && info != null ? BattleText.Name(r, info.id) : "";
                slot.Side.color = info != null && info.side == 0 ? new Color(0.40f, 0.85f, 0.45f) : new Color(0.95f, 0.32f, 0.26f);
                slot.Hp.text = now != null ? Mathf.Max(0, now.hp).ToString() : "";
                slot.Spirit.text = now != null && info != null && info.fear > 0f ? now.spirit.ToString("0") : "";
            }
        }

        QueueSlot NewSlot(int i)
        {
            var frame = UiKit.Box(queueRow, $"Slot {i}", UiKit.Slot, new Vector2(0, 1), new Vector2(SlotW, FaceH), new Vector2(i * SlotStep, 0), new Vector2(0, 1));
            frame.raycastTarget = false;
            var face = UiKit.Icon(frame.transform, null, new Vector4(4, 4, 4, 4));
            var initials = UiKit.Text(frame.transform, "Name", 14, UiKit.Cream, TextAlignmentOptions.Center);
            UiKit.Fill(initials.rectTransform, new Vector4(4, 4, 4, 4));
            var side = UiKit.Box(frame.transform, "Side", null, new Vector2(0.5f, 0), new Vector2(SlotW - 16, 4), new Vector2(0, 2), new Vector2(0.5f, 0));
            side.raycastTarget = false;
            var hp = UiKit.Text(frame.transform, "HP", 19, UiKit.Grass, TextAlignmentOptions.TopLeft, bold: true);
            var hr = hp.rectTransform;
            hr.anchorMin = new Vector2(0, 0); hr.anchorMax = new Vector2(0.5f, 0); hr.pivot = new Vector2(0, 1);
            hr.sizeDelta = new Vector2(0, 24); hr.anchoredPosition = new Vector2(2, -2);
            var spirit = UiKit.Text(frame.transform, "Spirit", 19, new Color(0.85f, 0.75f, 1f), TextAlignmentOptions.TopRight, bold: true);
            var sr = spirit.rectTransform;
            sr.anchorMin = new Vector2(0.5f, 0); sr.anchorMax = new Vector2(1, 0); sr.pivot = new Vector2(1, 1);
            sr.sizeDelta = new Vector2(0, 24); sr.anchoredPosition = new Vector2(-2, -2);
            return new QueueSlot { Root = frame.gameObject, Frame = frame, Face = face, Side = side, Hp = hp, Spirit = spirit, Initials = initials };
        }

        static TextMeshProUGUI Button(Transform parent, string name, string label, Action onClick, Vector2 anchor, Vector2 size,
                                      Vector2 offset, Vector2? pivot = null)
        {
            var img = UiKit.Box(parent, name, UiKit.Tab, anchor, size, offset, pivot);
            UiKit.Clickable(img, () => onClick());
            var t = UiKit.Text(img.transform, "Label", 24, UiKit.Cream, TextAlignmentOptions.Center, bold: true);
            UiKit.Fill(t.rectTransform, new Vector4(6, 0, 6, 0));
            t.text = label;
            return t;
        }
    }
}
