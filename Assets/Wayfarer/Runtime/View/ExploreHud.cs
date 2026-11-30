using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// The explorer's screen, plain and working (the looks come later, our own style): a message
    /// box, the inventory along the bottom with the keys, a talk window with topics, the journal.
    /// Built in code like the battle HUD; every line it shows comes from GameState.
    sealed class ExploreHud
    {
        readonly GameState state;
        readonly TextMeshProUGUI message, inventory, keys, talkTitle, talkBody, talkTopics, journal;
        readonly GameObject messagePanel, talkPanel, journalPanel;
        float messageTime = -1f;

        public int Selected;                 // index into the inventory
        public int Talking { get; private set; } = -1;   // npc index, -1 = not talking
        public bool JournalOpen => journalPanel.activeSelf;
        public bool Busy => Talking >= 0 || JournalOpen;
        int topic;
        List<GameState.Topic> topics = new();

        static readonly Color Panel = new(0.07f, 0.08f, 0.11f, 0.82f);
        static readonly Color Gold = new(1f, 0.86f, 0.5f);

        public ExploreHud(Transform parent, GameState state)
        {
            this.state = state;
            var canvasGo = new GameObject("Explore Game HUD", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(parent, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var c = canvasGo.transform;

            // the inventory and the keys along the bottom
            var bottom = Box(c, "Inventory", new Vector2(0.5f, 0f), new Vector2(1500, 110), new Vector2(0, 14));
            inventory = Text(bottom, 30, TextAlignmentOptions.TopLeft, new Vector2(24, 44), new Vector2(-24, -12));
            keys = Text(bottom, 22, TextAlignmentOptions.BottomLeft, new Vector2(24, 10), new Vector2(-24, -66));
            keys.color = new Color(0.8f, 0.82f, 0.86f);
            keys.text = state.Lang == "en"
                ? "Space: search / talk / use     Tab: next item     C: make     J: journal     Q/E: turn the view"
                : "Space — обшукати / говорити / застосувати     Tab — інший предмет     C — зробити     J — щоденник     Q/E — повернути огляд";

            // a message over it
            messagePanel = Box(c, "Message", new Vector2(0.5f, 0f), new Vector2(1300, 120), new Vector2(0, 140)).gameObject;
            message = Text(messagePanel.transform, 30, TextAlignmentOptions.Center, new Vector2(28, 12), new Vector2(-28, -12));
            messagePanel.SetActive(false);

            // talking
            talkPanel = Box(c, "Talk", new Vector2(0.5f, 0.5f), new Vector2(1200, 640), new Vector2(0, 60)).gameObject;
            talkTitle = Text(talkPanel.transform, 34, TextAlignmentOptions.TopLeft, new Vector2(36, 560), new Vector2(-36, -24));
            talkTitle.color = Gold;
            talkBody = Text(talkPanel.transform, 30, TextAlignmentOptions.TopLeft, new Vector2(36, 300), new Vector2(-36, -90));
            talkTopics = Text(talkPanel.transform, 28, TextAlignmentOptions.TopLeft, new Vector2(36, 24), new Vector2(-36, -350));
            talkTopics.richText = true;
            talkPanel.SetActive(false);

            // the journal
            journalPanel = Box(c, "Journal", new Vector2(0.5f, 0.5f), new Vector2(1300, 760), new Vector2(0, 40)).gameObject;
            journal = Text(journalPanel.transform, 26, TextAlignmentOptions.TopLeft, new Vector2(36, 24), new Vector2(-36, -24));
            journal.richText = true;
            journalPanel.SetActive(false);

            Refresh();
        }

        // ---------- what the explorer calls ----------

        public void Say(string text, float seconds = 5f)
        {
            if (string.IsNullOrEmpty(text)) return;
            message.text = text;
            messagePanel.SetActive(true);
            messageTime = seconds;
        }

        public void Tick(float dt)
        {
            if (messageTime < 0f) return;
            messageTime -= dt;
            if (messageTime < 0f) messagePanel.SetActive(false);
        }

        public void Refresh()
        {
            var inv = state.Inventory;
            if (inv.Count == 0) Selected = 0;
            else Selected = (Selected % inv.Count + inv.Count) % inv.Count;
            var sb = new StringBuilder(state.Lang == "en" ? "Items: " : "Предмети: ");
            if (inv.Count == 0) sb.Append(state.Lang == "en" ? "nothing yet" : "поки нічого");
            for (int i = 0; i < inv.Count; i++)
            {
                if (i > 0) sb.Append("   ");
                var name = state.ItemName(inv[i]);
                sb.Append(i == Selected ? $"<color=#FFDB80>[{name}]</color>" : name);
            }
            inventory.richText = true;
            inventory.text = sb.ToString();
        }

        public string SelectedItem => state.Inventory.Count > 0 ? state.Inventory[Selected % state.Inventory.Count] : null;

        public void Next(int step)
        {
            Selected += step;
            Refresh();
        }

        // ---------- talking ----------

        public void OpenTalk(int npc)
        {
            Talking = npc;
            topic = 0;
            talkTitle.text = state.NpcName(npc);
            talkBody.text = state.Greeting(npc);
            talkPanel.SetActive(true);
            messagePanel.SetActive(false);
            ShowTopics();
        }

        void ShowTopics()
        {
            topics = state.Topics(Talking);
            topic = Mathf.Clamp(topic, 0, topics.Count - 1);
            var sb = new StringBuilder();
            for (int i = 0; i < topics.Count; i++)
            {
                var t = topics[i];
                var label = t.Asked && t.Key != "bye" ? $"<color=#9AA0A8>{t.Label}</color>" : t.Label;
                sb.AppendLine(i == topic ? $"<color=#FFDB80>> {t.Label}</color>" : "   " + label);
            }
            talkTopics.text = sb.ToString();
        }

        /// Up / down through the topics, Enter to ask, Esc to leave. Returns true when it closed.
        public bool TalkKey(int move, bool ask, bool leave)
        {
            if (leave) { CloseTalk(); return true; }
            if (move != 0) { topic = (topic + move + topics.Count) % topics.Count; ShowTopics(); }
            if (!ask) return false;
            var key = topics[topic].Key;
            var answer = state.Ask(Talking, key);
            if (answer == null) { CloseTalk(); return true; }
            talkBody.text = answer;
            ShowTopics();
            return false;
        }

        void CloseTalk()
        {
            Talking = -1;
            talkPanel.SetActive(false);
        }

        // ---------- the journal ----------

        public void ToggleJournal()
        {
            if (JournalOpen) { journalPanel.SetActive(false); return; }
            var sb = new StringBuilder(state.Lang == "en" ? "<color=#FFDB80>Journal</color>\n\n" : "<color=#FFDB80>Щоденник</color>\n\n");
            var entries = state.JournalEntries();
            if (entries.Count == 0) sb.Append(state.Lang == "en" ? "Nothing written yet. Talk to people!" : "Поки нічого не записано. Поговоріть з людьми!");
            foreach (var (who, text, done) in entries)
                sb.AppendLine(done ? $"<color=#80868E><s>{who}: {text}</s></color>\n" : $"<color=#FFDB80>{who}:</color> {text}\n");
            journal.text = sb.ToString();
            journalPanel.SetActive(true);
        }

        // ---------- building blocks ----------

        static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 size, Vector2 offset)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, anchor.y);
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
            var img = go.GetComponent<Image>();
            img.color = Panel;
            img.raycastTarget = false;
            return rt;
        }

        static TextMeshProUGUI Text(Transform parent, float size, TextAlignmentOptions align, Vector2 min, Vector2 max)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = min;
            rt.offsetMax = max;
            var t = go.GetComponent<TextMeshProUGUI>();
            t.fontSize = size;
            t.alignment = align;
            t.richText = false;
            t.raycastTarget = false;
            t.color = Color.white;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }
    }
}
