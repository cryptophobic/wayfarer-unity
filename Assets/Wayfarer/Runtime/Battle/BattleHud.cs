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
    /// it: a strip at the top (who fights whom, the round, whose turn; the camera, the screen and
    /// the log buttons), a column on the left (a live battle: the hero's turn, HeroControls; a
    /// recorded one: playback), the course of the battle in a column on the right that can be
    /// folded away. The 3D view is drawn only in what is left (ArenaViewport). 1920x1080 reference.
    sealed class BattleHud
    {
        public const float TopH = 118f, LeftW = 330f, RightW = 430f, Gap = 10f;
        const int LogLines = 22;
        const string LogPref = "wayfarer.battle.log";
        static readonly Regex Numbers = new(@"([−-]\d+)");

        readonly BattleView view;
        readonly RectTransform canvasRt, arena, right;
        readonly TextMeshProUGUI title, source, status, logText, logLabel, cameraLabel;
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
            UiKit.Fill(title.rectTransform, new Vector4(28, 60, 820, 16));
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.overflowMode = TextOverflowModes.Truncate;
            status = UiKit.Text(top, "Status", 26, UiKit.Cream, TextAlignmentOptions.BottomLeft);
            UiKit.Fill(status.rectTransform, new Vector4(28, 16, 820, 60));
            source = UiKit.Text(top, "Source", 17, UiKit.Stone, TextAlignmentOptions.BottomRight);
            UiKit.Fill(source.rectTransform, new Vector4(0, 14, 800, 60));
            float x = -20f;
            if (View.ScreenMode.CanToggle) { Button(top, "FullScreen", "Повний екран", view.ToggleFullScreen, new Vector2(1, 0.5f), new Vector2(230, 64), new Vector2(x, 0)); x -= 240f; }
            cameraLabel = Button(top, "Camera", "Камера: карта", view.ToggleFreeCamera, new Vector2(1, 0.5f), new Vector2(250, 64), new Vector2(x, 0));
            x -= 260f;
            logLabel = Button(top, "LogToggle", "Перебіг бою", ToggleLog, new Vector2(1, 0.5f), new Vector2(250, 64), new Vector2(x, 0));

            // left: actions (live) or playback (recorded)
            var left = Column(c, "Left", true, LeftW);
            ActionsColumn = UiKit.Rect(left, "Inside", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.Fill(ActionsColumn, new Vector4(20, 20, 20, 20));
            if (!view.Live)
            {
                var head = UiKit.Text(ActionsColumn, "Heading", 26, UiKit.Gold, TextAlignmentOptions.TopLeft, bold: true);
                UiKit.Fill(head.rectTransform, new Vector4(4, 0, 0, 0));
                head.text = "Запис бою";
                var labels = new[] { "Пуск", "Крок уперед  >", "<  Крок назад", "Наступний бій  >|", "|<  Попередній бій", "Швидкість x1" };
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
            heading.text = "Перебіг бою";
            var lines = UiKit.Box(right, "Lines", UiKit.Slot, Vector2.zero, Vector2.zero, Vector2.zero);
            UiKit.Fill(lines.rectTransform, new Vector4(14, 14, 14, 72));
            logText = UiKit.Text(lines.transform, "Text", 21, UiKit.Cream, TextAlignmentOptions.BottomLeft);
            UiKit.Fill(logText.rectTransform, new Vector4(14, 10, 12, 10));
            logText.overflowMode = TextOverflowModes.Truncate;

            Layout();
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
            logLabel.text = logOn ? "Сховати перебіг" : "Перебіг бою";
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
            source.text = "";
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
            if (playLabel != null) playLabel.text = view.Playing ? "Пауза" : "Пуск";
            if (speedLabel != null) speedLabel.text = "Швидкість " + view.SpeedLabel;
            cameraLabel.text = view.FreeCameraOn ? "Камера: вільна" : "Камера: карта";
            if (r == null) return;
            string Side(int side) => string.Join(", ", r.Units.Where(u => u.side == side).Select(u => u.label));
            title.text = $"{Side(0)}  <color=#{UiKit.Hex(UiKit.Cream)}>проти</color>  {Side(1)}";
            source.text = view.Live ? r.Doc.source : $"{view.BattleIndex + 1}/{view.BattleCount}  {r.Doc.source}";
            var s = r.Frame(view.CurrentFrame);
            string Dim(string t) => $"<color=#{UiKit.Hex(UiKit.Stone)}>{t}</color>";
            var line = $"{Dim("раунд")} {s.round}";
            if (!view.Live) line += $"    {Dim("крок")} {view.CurrentFrame}/{r.Frames - 1}";
            if (s.winner >= 0) line += $"    <color=#{UiKit.Hex(UiKit.Gold)}><b>{BattleText.Winner(s.winner)}</b></color>";
            else if (s.active >= 0) line += $"    {Dim("ходить:")} <color=#{UiKit.Hex(UiKit.Gold)}>{BattleText.Name(r, s.active)}</color>";
            status.text = line;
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
