using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Wayfarer.Battle
{
    /// The replay HUD, built in code for the prototype: title and status at the top, the battle
    /// log on the left, playback buttons along the bottom. Landscape phone layout (1920x1080 reference).
    sealed class BattleHud
    {
        const int LogLines = 10;
        static int ScreenModeButtons => View.ScreenMode.CanToggle ? 2 : 1;

        readonly BattleView view;
        readonly TextMeshProUGUI title, status, logText, playLabel, speedLabel, cameraLabel;

        public BattleHud(Transform parent, BattleView view)
        {
            this.view = view;
            var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(parent, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var c = canvasGo.transform;

            // top: title and status
            var top = Panel(c, "Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, 130), Vector2.zero);
            title = Text(top, "Title", 38, TextAlignmentOptions.TopLeft);
            Stretch(title.rectTransform, new Vector2(30, 60), new Vector2(-30, -12));
            status = Text(top, "Status", 30, TextAlignmentOptions.BottomLeft);
            status.color = new Color(1f, 0.92f, 0.6f);
            Stretch(status.rectTransform, new Vector2(30, 12), new Vector2(-30, -70));

            // top right: camera and screen
            var corner = new GameObject("View", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            corner.SetParent(top, false);
            corner.anchorMin = corner.anchorMax = corner.pivot = new Vector2(1, 0.5f);
            corner.sizeDelta = new Vector2(ScreenModeButtons * 250, 100);
            corner.anchoredPosition = new Vector2(-16, 0);
            var cornerRow = corner.GetComponent<HorizontalLayoutGroup>();
            cornerRow.spacing = 12;
            cornerRow.childControlWidth = cornerRow.childControlHeight = true;
            cornerRow.childForceExpandWidth = cornerRow.childForceExpandHeight = true;
            cameraLabel = Button(corner, "Camera", "Камера: карта", view.ToggleFreeCamera, 30);
            if (View.ScreenMode.CanToggle) Button(corner, "FullScreen", "Повний екран", view.ToggleFullScreen, 30);

            // left: the log
            var logPanel = Panel(c, "Log", Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(560, 330), new Vector2(0, 150));
            logText = Text(logPanel, "Lines", 24, TextAlignmentOptions.BottomLeft);
            logText.overflowMode = TextOverflowModes.Truncate;
            Stretch(logText.rectTransform, new Vector2(20, 14), new Vector2(-14, -14));

            // bottom: buttons
            var bar = Panel(c, "Controls", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(1180, 130), new Vector2(0, 10));
            var row = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(14, 14, 14, 14);
            row.spacing = 14;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = true;
            Button(bar, "PrevBattle", "|<", () => view.NextBattle(-1));
            Button(bar, "StepBack", "<", view.StepBack);
            playLabel = Button(bar, "Play", "Пуск", view.TogglePlay);
            Button(bar, "StepForward", ">", view.StepForward);
            Button(bar, "NextBattle", ">|", () => view.NextBattle(1));
            speedLabel = Button(bar, "Speed", "x1", view.CycleSpeed);
        }

        public void Say(string message)
        {
            status.text = message;
            title.text = "";
            logText.text = "";
        }

        public void SetLog(List<string> lines)
        {
            int from = Mathf.Max(0, lines.Count - LogLines);
            logText.text = string.Join("\n", lines.GetRange(from, lines.Count - from));
        }

        public void Refresh()
        {
            var r = view.Record;
            playLabel.text = view.Playing ? "Пауза" : "Пуск";
            speedLabel.text = view.SpeedLabel;
            cameraLabel.text = view.FreeCameraOn ? "Камера: вільна" : "Камера: карта";
            if (r == null) return;
            title.text = view.Live ? r.Doc.source : $"{view.BattleIndex + 1}/{view.BattleCount}   {r.Doc.source}";
            var s = r.Frame(view.CurrentFrame);
            var line = $"раунд {s.round}   крок {view.CurrentFrame}/{r.Frames - 1}";
            if (s.winner >= 0) line += $"   {BattleText.Winner(s.winner)}";
            else if (s.active >= 0) line += $"   ходить: {BattleText.Name(r, s.active)}";
            status.text = line;
        }

        // ---------- building blocks ----------

        static RectTransform Panel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
                                   Vector2 size, Vector2 offset)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = new Color(0.06f, 0.07f, 0.09f, 0.72f);
            img.raycastTarget = false;
            return rt;
        }

        static TextMeshProUGUI Text(Transform parent, string name, float size, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.alignment = align;
            t.richText = false;
            t.raycastTarget = false;
            t.color = Color.white;
            return t;
        }

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = min;
            rt.offsetMax = max;
        }

        static TextMeshProUGUI Button(Transform parent, string name, string label, Action onClick, float size = 40)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = new Color(0.2f, 0.22f, 0.27f, 0.95f);
            var button = go.GetComponent<UnityEngine.UI.Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick());
            var t = Text(go.transform, "Label", size, TextAlignmentOptions.Center);
            Stretch(t.rectTransform, Vector2.zero, Vector2.zero);
            t.text = label;
            return t;
        }
    }
}
