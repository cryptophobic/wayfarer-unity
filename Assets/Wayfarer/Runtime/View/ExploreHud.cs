using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Wayfarer.World;

namespace Wayfarer.View
{
    /// The explorer's screens in our own style (UiKit): a hotbar of the first eight items at the
    /// top left, a message box, the talk window, and the menu with its tabs (items with what
    /// they do and what can be made, the party, the journal, the map, the settings). Every line
    /// comes from GameState, party.json or the phrase table (Lang); the pictures from our own models
    /// (IconFactory). A change of language puts every word anew.
    sealed class ExploreHud
    {
        public enum Page { Items, Party, Journal, Map, Settings }
        const int Pages = 5;

        readonly GameState state;
        readonly Func<string, Sprite> itemIcon;
        readonly Func<string, Sprite> portrait;
        readonly PartyJson party;
        readonly Func<int> region;
        readonly Func<Vector3> heroAt;     // the hero's position, for the map
        Texture2D mapTexture;
        /// In the editor: the map shows the whole world and a click on it takes the hero there
        /// (true when he could go). Null in the game.
        public Func<Vector2Int, bool> Travel;
        /// ... and to a region picked from the list beside the map.
        public Func<int, bool> TravelRegion;
        RectTransform mapImage, heroMark;

        readonly RectTransform canvas;
        readonly Image handSlot, handIcon;
        readonly TextMeshProUGUI handName, handCount;
        readonly GameObject messagePanel, talkPanel, menuPanel;
        readonly TextMeshProUGUI message, talkTitle, talkBody;
        readonly RectTransform talkTopics, talkLine, menuBody;
        readonly Image[] tabs = new Image[Pages];
        readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[Pages];
        static readonly string[] TabKeys = { "tab.items", "tab.party", "tab.journal", "tab.map", "tab.settings" };
        float messageTime = -1f;

        public int Selected;
        public int Talking { get; private set; } = -1;
        public bool MenuOpen => menuPanel.activeSelf;
        public bool Busy => Talking >= 0 || MenuOpen;
        Page page;
        int topic, hero, ability;
        readonly GameObject keysPlate;
        List<GameState.Topic> topics = new();
        string inspected;   // the item shown in the menu's detail pane

        public ExploreHud(Transform parent, GameState state, Func<string, Sprite> itemIcon, Func<string, Sprite> portrait,
                          PartyJson party, Func<int> region, Func<Vector3> heroAt)
        {
            this.heroAt = heroAt;
            this.state = state;
            this.itemIcon = itemIcon;
            this.portrait = portrait;
            this.party = party;
            this.region = region;
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasGo = new GameObject("Explore HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(parent, false);
            var c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvas = (RectTransform)canvasGo.transform;

            // in hand: one slot with the item, its name beside it, and which of how many
            var bar = UiKit.Box(canvas, "In hand", UiKit.Panel, new Vector2(0, 1), new Vector2(420, 120), new Vector2(24, -24));
            handSlot = UiKit.Box(bar.transform, "Slot", UiKit.SlotLit, new Vector2(0, 1), new Vector2(84, 84), new Vector2(18, -18));
            UiKit.Clickable(handSlot, () => Next(1));
            handIcon = UiKit.Icon(handSlot.transform, null, new Vector4(8, 8, 8, 8));
            handName = UiKit.Text(bar.transform, "Name", 26, UiKit.Gold, TextAlignmentOptions.MidlineLeft, bold: true);
            UiKit.Fill(handName.rectTransform, new Vector4(118, 44, 18, 18));
            handName.textWrappingMode = TextWrappingModes.NoWrap;
            handName.overflowMode = TextOverflowModes.Truncate;
            handCount = UiKit.Text(bar.transform, "Count", 19, UiKit.Stone, TextAlignmentOptions.MidlineLeft);
            UiKit.Fill(handCount.rectTransform, new Vector4(118, 16, 18, 66));
            var keys = UiKit.Box(canvas, "Keys", UiKit.Tab, new Vector2(0, 1), new Vector2(1180, 46), new Vector2(24, -150));
            keysPlate = keys.gameObject;
            keysPlate.SetActive(false);   // no key help on the screen while exploring
            var hint = UiKit.Text(keys.transform, "Text", 21, UiKit.Cream, TextAlignmentOptions.MidlineLeft);
            UiKit.Fill(hint.rectTransform, new Vector4(18, 0, 12, 0));
            keysText = hint;

            // a message, bottom middle
            var msg = UiKit.Box(canvas, "Message", UiKit.Panel, new Vector2(0.5f, 0), new Vector2(1240, 130), new Vector2(0, 40));
            message = UiKit.Text(msg.transform, "Text", 30, UiKit.Cream, TextAlignmentOptions.Center);
            UiKit.Fill(message.rectTransform, new Vector4(36, 18, 36, 18));
            messagePanel = msg.gameObject;
            messagePanel.SetActive(false);

            // talking, bottom middle above the message line
            // its height follows what is said and how many topics there are (FitTalk)
            var talk = UiKit.Box(canvas, "Talk", UiKit.Panel, new Vector2(0.5f, 0), new Vector2(1300, 400), new Vector2(0, 40));
            talkTitle = UiKit.Text(talk.transform, "Who", 36, UiKit.Gold, TextAlignmentOptions.TopLeft, bold: true);
            Strip(talkTitle.rectTransform, true, 30, 50);
            talkBody = UiKit.Text(talk.transform, "Says", 30, UiKit.Cream);
            Strip(talkBody.rectTransform, true, 88, 80);
            talkLine = UiKit.Box(talk.transform, "Line", UiKit.Tab, new Vector2(0.5f, 0), new Vector2(1200, 6), Vector2.zero).rectTransform;
            talkLine.GetComponent<Image>().color = UiKit.Wood;
            talkTopics = UiKit.Rect(talk.transform, "Topics", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Strip(talkTopics, false, 24, 100);
            talkPanel = talk.gameObject;
            talkPanel.SetActive(false);

            // the menu: tabs on top, a page below
            var menu = UiKit.Box(canvas, "Menu", UiKit.Panel, new Vector2(0.5f, 0.5f), new Vector2(1500, 820), new Vector2(0, -20));
            for (int i = 0; i < Pages; i++)
            {
                tabs[i] = UiKit.Box(menu.transform, $"Tab {i}", UiKit.Tab, new Vector2(0, 1), new Vector2(240, 64), new Vector2(40 + i * 252, -28));
                var t = UiKit.Text(tabs[i].transform, "Label", 28, UiKit.Cream, TextAlignmentOptions.Center, bold: true);
                UiKit.Fill(t.rectTransform, new Vector4(6, 0, 6, 0));
                t.enableAutoSizing = true;   // "Налаштування" is long
                t.fontSizeMin = 18;
                t.fontSizeMax = 28;
                tabLabels[i] = t;
                var p = (Page)i;
                UiKit.Clickable(tabs[i], () => ShowPage(p));
            }
            var close = UiKit.Box(menu.transform, "Close", UiKit.Button, new Vector2(1, 1), new Vector2(56, 56), new Vector2(-32, -32));
            var x = UiKit.Text(close.transform, "X", 30, UiKit.Cream, TextAlignmentOptions.Center, bold: true);
            UiKit.Fill(x.rectTransform, Vector4.zero);
            x.text = "×";
            UiKit.Clickable(close, CloseMenu);
            menuBody = UiKit.Rect(menu.transform, "Page", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.Fill(menuBody, new Vector4(40, 36, 40, 112));
            menuPanel = menu.gameObject;
            menuPanel.SetActive(false);

            Words();
            Lang.Changed += OnLanguage;
            Refresh();
        }

        /// The words that stay on the screen: the key help and the tab names.
        void Words()
        {
            keyboardKeys = Lang.T("hud.keys");
            keysText.text = padKeys ? Lang.T("hud.padKeys") : keyboardKeys;
            for (int i = 0; i < Pages; i++) tabLabels[i].text = Lang.T(TabKeys[i]);
        }

        void OnLanguage()
        {
            if (canvas == null) { Lang.Changed -= OnLanguage; return; }   // this screen is gone
            state.Lang = Lang.Current;
            Words();
            if (Talking >= 0) OpenTalk(Talking);
            Refresh();
        }

        // ---------- messages and the hotbar ----------

        public void Say(string text, float seconds = 5f)
        {
            if (string.IsNullOrEmpty(text) || Talking >= 0) return;
            message.text = text;
            messagePanel.SetActive(true);
            messageTime = seconds;
        }

        public void Tick(float dt)
        {
            if (MenuOpen && page == Page.Map) PlaceHero();
            if (messageTime < 0f) return;
            messageTime -= dt;
            if (messageTime < 0f) messagePanel.SetActive(false);
        }

        public void Refresh()
        {
            var inv = state.Inventory;
            Selected = inv.Count == 0 ? 0 : Mathf.Clamp(Selected, 0, inv.Count - 1);
            bool has = inv.Count > 0;
            handSlot.sprite = has ? UiKit.SlotLit : UiKit.Slot;
            handIcon.sprite = has ? itemIcon(inv[Selected]) : null;
            handIcon.enabled = handIcon.sprite != null;
            handName.text = has ? Capital(state.ItemName(inv[Selected])) : Lang.T("hud.emptyHanded");
            handCount.text = inv.Count > 1 ? $"{Selected + 1} / {inv.Count}" : "";
            if (MenuOpen) ShowPage(page);
        }

        public string SelectedItem => state.Inventory.Count > 0 ? state.Inventory[Mathf.Clamp(Selected, 0, state.Inventory.Count - 1)] : null;

        public void Next(int step)
        {
            if (state.Inventory.Count == 0) return;
            Selected = (Selected + step + state.Inventory.Count) % state.Inventory.Count;
            Refresh();
        }

        // ---------- talking ----------

        public void OpenTalk(int npc)
        {
            Talking = npc;
            topic = 0;
            messagePanel.SetActive(false);
            talkTitle.text = state.NpcName(npc);
            talkBody.text = state.Greeting(npc);
            talkPanel.SetActive(true);
            ShowTopics();
        }

        void ShowTopics()
        {
            topics = state.Topics(Talking);
            topic = Mathf.Clamp(topic, 0, topics.Count - 1);
            Clear(talkTopics);
            FitTalk();
            for (int i = 0; i < topics.Count; i++)
            {
                var t = topics[i];
                var row = UiKit.Box(talkTopics, $"Topic {i}", i == topic ? UiKit.TabLit : UiKit.Tab, new Vector2(0, 1),
                                    new Vector2(1180, 50), new Vector2(0, -i * 56));
                var label = UiKit.Text(row.transform, "Label", 26, i == topic ? UiKit.Gold : t.Asked && t.Key != "bye" ? UiKit.Stone : UiKit.Cream,
                                       TextAlignmentOptions.MidlineLeft);
                UiKit.Fill(label.rectTransform, new Vector4(22, 0, 16, 0));
                label.text = (i == topic ? "♦  " : "◊  ") + t.Label;
                int index = i;
                UiKit.Clickable(row, () => { topic = index; TalkKey(0, true, false); });
            }
        }

        /// The talk window as tall as it needs: the name, what was said, a line, every topic.
        void FitTalk()
        {
            float bodyH = Mathf.Max(80f, talkBody.GetPreferredValues(talkBody.text, 1300f - 88f, 0f).y + 8f);
            float topicsH = topics.Count * 56f;
            Strip(talkBody.rectTransform, true, 88, bodyH);
            Strip(talkTopics, false, 24, topicsH);
            talkLine.anchoredPosition = new Vector2(0, 24 + topicsH + 14);
            var panel = (RectTransform)talkPanel.transform;
            panel.sizeDelta = new Vector2(1300, 88 + bodyH + 24 + 6 + 14 + topicsH + 24);
        }

        /// Stretch across the parent (44 in from each side), `height` tall, `from` the top or the bottom.
        static void Strip(RectTransform rt, bool top, float from, float height)
        {
            float y = top ? 1f : 0f;
            rt.anchorMin = new Vector2(0, y);
            rt.anchorMax = new Vector2(1, y);
            rt.pivot = new Vector2(0.5f, y);
            rt.sizeDelta = new Vector2(-88, height);
            rt.anchoredPosition = new Vector2(0, top ? -from : from);
        }

        /// Up / down through the topics, ask, leave. Returns true when the window closed.
        public bool TalkKey(int move, bool ask, bool leave)
        {
            if (leave) { CloseTalk(); return true; }
            if (move != 0) { topic = (topic + move + topics.Count) % topics.Count; ShowTopics(); }
            if (!ask) return false;
            var answer = state.Ask(Talking, topics[topic].Key);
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

        // ---------- the menu ----------

        public void OpenMenu(Page p)
        {
            CloseTalk();
            menuPanel.SetActive(true);
            keysPlate.SetActive(false);
            messagePanel.SetActive(false);
            inspected = SelectedItem;
            ShowPage(p);
        }

        public void CloseMenu()
        {
            menuPanel.SetActive(false);
        }

        public void ToggleMenu(Page p)
        {
            if (MenuOpen && page == p) CloseMenu();
            else OpenMenu(p);
        }

        public Page CurrentPage => page;

        /// The d-pad on the party page: up / down another hero, left / right another ability.
        public void PadParty(int dx, int dy)
        {
            if (page != Page.Party || party?.heroes == null || party.heroes.Length == 0) return;
            if (dy != 0) { hero = (hero + dy + party.heroes.Length) % party.heroes.Length; ability = 0; }
            if (dx != 0)
            {
                int n = party.heroes[Mathf.Clamp(hero, 0, party.heroes.Length - 1)].abilities.Length;
                if (n > 0) ability = (ability + dx + n) % n;
            }
            ShowPage(Page.Party);
        }

        /// The d-pad on the items page: the highlight over the bag (six to a row).
        public void PadMove(int dx, int dy)
        {
            var inv = state.Inventory;
            if (page != Page.Items || inv.Count == 0) return;
            int i = Mathf.Max(0, inv.IndexOf(inspected ?? SelectedItem));
            int j = i + dx + dy * 6;
            if (j < 0 || j >= inv.Count) { if (dy != 0) return; j = Mathf.Clamp(j, 0, inv.Count - 1); }
            inspected = inv[j];
            Selected = j;
            Refresh();
        }

        /// The item the menu looks at (the cross uses it).
        public string Inspected => page == Page.Items && inspected != null && state.Inventory.Contains(inspected) ? inspected : null;

        /// The square on the items page: make what the looked-at item goes into, else anything that
        /// can be made here and now.
        public void PadCraft()
        {
            var known = state.KnownRecipes();
            var r = known.FirstOrDefault(x => inspected != null && x.ingredients.Contains(inspected) && state.CanCraft(x, region()))
                    ?? known.FirstOrDefault(x => state.CanCraft(x, region()));
            if (r == null)
            {
                var (made, text) = state.Craft(region());
                if (made != null) { inspected = made; Selected = state.Inventory.IndexOf(made); }
                Refresh();
                Flash(text);
                return;
            }
            var (ok, line) = state.Craft(r, region());
            if (ok) { inspected = r.item; Selected = state.Inventory.IndexOf(r.item); }
            Refresh();
            Flash(line);
        }

        /// The line of keys at the top: the keyboard's or the gamepad's.
        public void ShowPadKeys(bool pad)
        {
            if (pad == padKeys) return;
            padKeys = pad;
            keysText.text = pad ? Lang.T("hud.padKeys") : keyboardKeys;
        }

        bool padKeys;
        string keyboardKeys;
        TextMeshProUGUI keysText;

        public void NextTab(int step) => ShowPage((Page)(((int)page + step + Pages) % Pages));

        void ShowPage(Page p)
        {
            page = p;
            for (int i = 0; i < Pages; i++) tabs[i].sprite = i == (int)p ? UiKit.TabLit : UiKit.Tab;
            Clear(menuBody);
            if (p == Page.Items) ItemsPage();
            else if (p == Page.Party) PartyPage();
            else if (p == Page.Journal) JournalPage();
            else if (p == Page.Map) MapPage();
            else SettingsPage();
        }

        void ItemsPage()
        {
            var inv = state.Inventory;
            // the bag: a grid of slots
            const int cols = 6, rows = 4;
            var bag = UiKit.Rect(menuBody, "Bag", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(cols * 106, rows * 106), new Vector2(0, -4));
            for (int i = 0; i < cols * rows; i++)
            {
                bool has = i < inv.Count;
                var s = UiKit.Box(bag, $"Slot {i}", has && inv[i] == inspected ? UiKit.SlotLit : UiKit.Slot, new Vector2(0, 1),
                                  new Vector2(98, 98), new Vector2(i % cols * 106, -(i / cols) * 106));
                if (!has) continue;
                UiKit.Icon(s.transform, itemIcon(inv[i]), new Vector4(9, 9, 9, 9));
                var item = inv[i];
                int index = i;
                UiKit.Clickable(s, () => { inspected = item; Selected = index; Refresh(); });
            }

            // what can be made: under the bag
            var known = state.KnownRecipes();
            var makeTitle = UiKit.Text(menuBody, "Make", 28, UiKit.Gold, bold: true);
            Place(makeTitle.rectTransform, new Vector2(0, -rows * 106 - 14), new Vector2(640, 40));
            makeTitle.text = Lang.T("items.make");
            if (known.Count == 0)
            {
                var none = UiKit.Text(menuBody, "None", 22, UiKit.Stone);
                Place(none.rectTransform, new Vector2(0, -rows * 106 - 58), new Vector2(640, 60));
                none.text = Lang.T("items.noRecipes");
            }
            for (int i = 0; i < known.Count && i < 3; i++)
            {
                var r = known[i];
                var row = UiKit.Box(menuBody, $"Recipe {r.item}", UiKit.Tab, new Vector2(0, 1), new Vector2(640, 66),
                                    new Vector2(0, -rows * 106 - 60 - i * 72));
                UiKit.Icon(UiKit.Rect(row.transform, "I", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                                      new Vector2(56, 56), new Vector2(6, 0)), itemIcon(r.item), Vector4.zero);
                var label = UiKit.Text(row.transform, "Label", 22, UiKit.Cream, TextAlignmentOptions.MidlineLeft);
                UiKit.Fill(label.rectTransform, new Vector4(70, 4, 170, 4));
                var parts = string.Join(" + ", r.ingredients.Select(x => (state.Inventory.Contains(x) ? "" : $"<color=#{UiKit.Hex(UiKit.Stone)}>")
                                                                         + state.ItemName(x) + (state.Inventory.Contains(x) ? "" : "</color>")));
                label.text = $"<color=#{UiKit.Hex(UiKit.Gold)}>{state.ItemName(r.item)}</color>  ←  {parts}";
                bool can = state.CanCraft(r, region());
                var btn = UiKit.Box(row.transform, "Make", can ? UiKit.Button : UiKit.Tab, new Vector2(1, 0.5f), new Vector2(150, 50), new Vector2(-8, 0));
                var bl = UiKit.Text(btn.transform, "L", 22, can ? UiKit.Cream : UiKit.Stone, TextAlignmentOptions.Center, bold: true);
                UiKit.Fill(bl.rectTransform, Vector4.zero);
                bl.text = Lang.T("items.makeButton");
                var recipe = r;
                UiKit.Clickable(btn, () =>
                {
                    var (made, text) = state.Craft(recipe, region());
                    if (made) { inspected = recipe.item; Selected = state.Inventory.IndexOf(recipe.item); }
                    Refresh();
                    Flash(text);
                });
            }

            // the detail pane: the item looked at
            var pane = UiKit.Box(menuBody, "Detail", UiKit.Slot, new Vector2(1, 1), new Vector2(720, 680), new Vector2(0, -4));
            if (inv.Count == 0)   // an empty bag: say where things are found, in the empty pane
            {
                var empty = UiKit.Text(pane.transform, "Empty", 26, UiKit.Stone, TextAlignmentOptions.Center);
                UiKit.Fill(empty.rectTransform, new Vector4(60, 0, 60, 0));
                empty.text = Lang.T("items.empty");
            }
            if (inspected == null || !inv.Contains(inspected)) inspected = SelectedItem;
            if (inspected == null) return;
            var big = UiKit.Rect(pane.transform, "Picture", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(220, 220), new Vector2(24, -24));
            UiKit.Icon(big, itemIcon(inspected), Vector4.zero);
            var name = UiKit.Text(pane.transform, "Name", 40, UiKit.Gold, bold: true);
            Place(name.rectTransform, new Vector2(264, -40), new Vector2(420, 60));
            name.text = Capital(state.ItemName(inspected));
            var uses = state.Uses(inspected);
            var sb = new StringBuilder();
            var where = state.FoundWhere(inspected);
            if (where != null)
                sb.Append($"<color=#{UiKit.Hex(UiKit.Stone)}>{Lang.T("items.found")}:</color> {where}\n\n");
            if (uses.Length > 0)
                sb.Append($"<color=#{UiKit.Hex(UiKit.Stone)}>{Lang.T("items.can")}:</color> {string.Join(", ", uses)}\n\n");
            var recipeOf = state.RecipeFor(inspected);
            if (recipeOf != null)
                sb.Append($"<color=#{UiKit.Hex(UiKit.Stone)}>{Lang.T("items.madeFrom")}:</color> {string.Join(" + ", recipeOf.ingredients.Select(state.ItemName))}\n\n");
            bool part = state.W.Rules.recipes.Any(r => r.ingredients.Contains(inspected));
            if (part)
                sb.Append($"<color=#B8C2A8>{Lang.T("items.part")}</color>");
            var about = UiKit.Text(pane.transform, "About", 26, UiKit.Cream);
            Place(about.rectTransform, new Vector2(264, -110), new Vector2(420, 400));
            about.text = sb.ToString();
            var useHint = UiKit.Text(pane.transform, "Use", 22, UiKit.Stone, TextAlignmentOptions.BottomLeft);
            UiKit.Fill(useHint.rectTransform, new Vector4(28, 24, 28, 520));
            useHint.text = Lang.T("items.useHint");
        }

        void PartyPage()
        {
            if (party == null || party.heroes == null || party.heroes.Length == 0)
            {
                var none = UiKit.Text(menuBody, "None", 26, UiKit.Stone, TextAlignmentOptions.Center);
                UiKit.Fill(none.rectTransform, Vector4.zero);
                none.text = Lang.T("party.none");
                return;
            }
            hero = Mathf.Clamp(hero, 0, party.heroes.Length - 1);
            for (int i = 0; i < party.heroes.Length; i++)
            {
                var h = party.heroes[i];
                var card = UiKit.Box(menuBody, $"Hero {h.kind}", i == hero ? UiKit.SlotLit : UiKit.Slot, new Vector2(0, 1),
                                     new Vector2(360, 150), new Vector2(0, -i * 162));
                UiKit.Icon(UiKit.Rect(card.transform, "Face", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                                      new Vector2(130, 130), new Vector2(10, 0)), portrait(h.kind), Vector4.zero);
                var n = UiKit.Text(card.transform, "Name", 32, i == hero ? UiKit.Gold : UiKit.Cream, bold: true);
                UiKit.Fill(n.rectTransform, new Vector4(150, 70, 10, 20));
                n.text = Lang.Pick(h.nameUk, h.nameEn, h.nameRu);
                var hp = UiKit.Text(card.transform, "HP", 22, UiKit.Grass);
                UiKit.Fill(hp.rectTransform, new Vector4(150, 20, 10, 80));
                hp.text = Lang.T("stat.health") + " " + new string('■', Mathf.Clamp(h.hp / 10, 1, 12));
                int index = i;
                UiKit.Clickable(card, () => { if (hero != index) ability = 0; hero = index; ShowPage(Page.Party); });
            }

            var me = party.heroes[hero];
            var pane = UiKit.Box(menuBody, "Detail", UiKit.Slot, new Vector2(1, 1), new Vector2(1010, 680), new Vector2(0, -4));
            UiKit.Icon(UiKit.Rect(pane.transform, "Portrait", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                                  new Vector2(250, 250), new Vector2(20, -20)), portrait(me.kind), Vector4.zero);
            var name = UiKit.Text(pane.transform, "Name", 44, UiKit.Gold, bold: true);
            Place(name.rectTransform, new Vector2(290, -30), new Vector2(700, 60));
            name.text = Lang.Pick(me.nameUk, me.nameEn, me.nameRu);
            var role = UiKit.Text(pane.transform, "Role", 24, UiKit.Cream);
            Place(role.rectTransform, new Vector2(290, -94), new Vector2(690, 108));
            role.enableAutoSizing = true;   // a long role shrinks rather than run into the numbers
            role.fontSizeMin = 15;
            role.fontSizeMax = 24;
            role.text = Lang.Pick(me.roleUk, string.IsNullOrEmpty(me.roleEn) ? me.aboutEn : me.roleEn, me.roleRu);
            var stats = UiKit.Text(pane.transform, "Numbers", 24, UiKit.Cream);
            Place(stats.rectTransform, new Vector2(290, -206), new Vector2(690, 60));
            string Stat(string key, int v, Color c) => $"<color=#{UiKit.Hex(UiKit.Stone)}>{Lang.T(key)}</color> <color=#{UiKit.Hex(c)}><b>{v}</b></color>     ";
            stats.text = Stat("stat.health", me.hp, UiKit.Grass) + Stat("stat.move", me.move, UiKit.Cream)
                       + Stat("stat.initiative", me.initiative, UiKit.Cream)
                       + (me.shield > 0 ? Stat("stat.shield", me.shield, new Color(0.55f, 0.78f, 1f)) : "");

            // the abilities: one button each, the chosen one told in full below (no scrolling)
            ability = Mathf.Clamp(ability, 0, me.abilities.Length - 1);
            float w = Mathf.Min(220f, (960f - 10f * (me.abilities.Length - 1)) / me.abilities.Length);
            for (int i = 0; i < me.abilities.Length; i++)
            {
                var ab = me.abilities[i];
                var b = UiKit.Box(pane.transform, $"Ability {ab.key}", i == ability ? UiKit.TabLit : UiKit.Tab, new Vector2(0, 1),
                                  new Vector2(w, 50), new Vector2(24 + i * (w + 10), -290));
                var l = UiKit.Text(b.transform, "L", 22, i == ability ? UiKit.Gold : UiKit.Cream, TextAlignmentOptions.Center, bold: true);
                UiKit.Fill(l.rectTransform, new Vector4(6, 0, 6, 0));
                l.text = Capital(Lang.Pick(ab.nameUk, ab.nameEn, ab.nameRu));
                int index = i;
                UiKit.Clickable(b, () => { ability = index; ShowPage(Page.Party); });
            }
            var a = me.abilities[ability];
            var numbers = new List<string>();
            if (a.damage > 0) numbers.Add(Lang.T("party.damage") + " " + a.damage + (a.hits > 1 ? " ×" + a.hits : ""));
            if (a.range > 1) numbers.Add(Lang.T("party.range") + " " + a.range);
            if (a.area > 0) numbers.Add(Lang.T("party.area") + " " + (a.area * 2 + 1) + "×" + (a.area * 2 + 1));
            var sb = new StringBuilder();
            if (numbers.Count > 0) sb.Append($"<color=#{UiKit.Hex(UiKit.Gold)}>{string.Join(", ", numbers)}</color>\n\n");
            sb.Append(Lang.Pick(a.whatUk, string.IsNullOrEmpty(a.whatEn) ? a.aboutEn : a.whatEn, a.whatRu)).Append("\n\n");
            var when = Lang.Pick(a.whenUk, a.whenEn, a.whenRu);
            if (!string.IsNullOrEmpty(when)) sb.Append($"<color=#{UiKit.Hex(UiKit.Stone)}><i>{Lang.T("party.when", when)}</i></color>");
            var text = UiKit.Text(pane.transform, "Ability", 24, UiKit.Cream);
            UiKit.Fill(text.rectTransform, new Vector4(28, 20, 28, 360));
            text.enableAutoSizing = true;   // a long one shrinks a little rather than spill
            text.fontSizeMin = 18;
            text.fontSizeMax = 24;
            text.text = sb.ToString();
        }

        void JournalPage()
        {
            var entries = state.JournalEntries();
            var sb = new StringBuilder();
            if (entries.Count == 0)
                sb.Append($"<color=#{UiKit.Hex(UiKit.Stone)}>{Lang.T("journal.empty")}</color>");
            foreach (var group in entries.GroupBy(e => e.who))
            {
                sb.Append($"<color=#{UiKit.Hex(UiKit.Gold)}><b>{group.Key}</b></color>\n");
                foreach (var (_, text, done) in group)
                    sb.Append(done ? $"<color=#{UiKit.Hex(UiKit.Stone)}><s>{text}</s></color>\n" : $"♦ {text}\n");
                sb.Append('\n');
            }
            var page = UiKit.Box(menuBody, "Pages", UiKit.Slot, new Vector2(0.5f, 0.5f), new Vector2(1420, 670), Vector2.zero);
            var list = Scroll(page.transform, new Vector4(30, 24, 30, 24));
            var t = UiKit.Text(list, "Entries", 26, UiKit.Cream);
            Grow(t, sb.ToString());
        }

        /// The map: where you have been in full, next door faded, the region names, you.
        void MapPage()
        {
            var w = state.W;
            int Known(int r)
            {
                if (Travel != null || state.Visited.Contains(r)) return 2;
                foreach (var d in w.Doors)
                    if (d.A == r && state.Visited.Contains(d.B) || d.B == r && state.Visited.Contains(d.A)) return 1;
                return 0;
            }
            if (mapTexture != null) UnityEngine.Object.Destroy(mapTexture);
            mapTexture = WorldMap.Paint(w, Known);

            // as big as the page allows, the world's shape kept
            const float pageW = 1420f, pageH = 672f, pad = 14f;
            float scale = Mathf.Min((pageW - 2 * pad) / w.Width, (pageH - 2 * pad) / w.Height);
            var size = new Vector2(w.Width * scale, w.Height * scale);
            var frame = UiKit.Box(menuBody, "Map", UiKit.Slot, new Vector2(0.5f, 0.5f), size + Vector2.one * 2 * pad, Vector2.zero);
            mapImage = UiKit.Rect(frame.transform, "World", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), size, Vector2.zero);
            var raw = mapImage.gameObject.AddComponent<RawImage>();
            raw.texture = mapTexture;
            raw.raycastTarget = Travel != null;
            if (Travel != null)
                mapImage.gameObject.AddComponent<MapClick>().Picked = local =>
                {
                    // local: from the map's bottom-left, in its own units; tile y runs from the top
                    var s = mapImage.sizeDelta;
                    var tile = new Vector2Int(Mathf.FloorToInt(local.x / s.x * w.Width), Mathf.FloorToInt((1f - local.y / s.y) * w.Height));
                    if (Travel(tile)) CloseMenu();
                };

            foreach (var r in w.Regions)
            {
                int k = Known(r.Id);
                if (k == 0) continue;
                var label = UiKit.Text(mapImage, $"Name {r.Id}", Travel != null ? 15 : k == 2 ? 22 : 18, k == 2 ? UiKit.Cream : UiKit.Stone,
                                       TextAlignmentOptions.Center, bold: k == 2);
                var rt = label.rectTransform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(260, 40);
                rt.anchoredPosition = new Vector2((r.Center.x + 0.5f) * scale, (w.Height - r.Center.y - 0.5f) * scale);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.outlineWidth = 0.25f;
                label.text = k == 2 ? state.RegionName(r.Id) : state.RegionName(r.Id) + "?";
                label.raycastTarget = false;
                if (Travel != null) rt.sizeDelta = new Vector2(200, 30);
            }

            // the ways still shut, where the hero knows both sides and has been on one: a cross on red
            // for a thing in the way (rubble, a locked gate), a bar on grey for a gate barred from
            // the other side (a short way back, opened from there)
            foreach (var d in w.Doors)
            {
                if (!state.Barred(d)) continue;
                int ka = Known(d.A), kb = Known(d.B);
                if (Mathf.Max(ka, kb) < 2 || Mathf.Min(ka, kb) < 1) continue;
                BarredMark(mapImage, d, new Vector2((d.Tile.x + 1f) * scale, (w.Height - d.Tile.y - 1f) * scale));
            }

            if (Travel != null)   // the people too, so one can find them
                for (int i = 0; i < w.Npcs.Count; i++)
                {
                    var n = w.Npcs[i];
                    var dot = UiKit.Box(mapImage, $"Npc {i}", UiKit.Dot, Vector2.zero, new Vector2(12, 12), Vector2.zero, new Vector2(0.5f, 0.5f));
                    dot.type = Image.Type.Simple;
                    dot.color = UiKit.Gold;
                    dot.raycastTarget = false;
                    var at = new Vector2((n.Tile.x + 1f) * scale, (w.Height - n.Tile.y - 1f) * scale);
                    dot.rectTransform.anchoredPosition = at;
                    var name = UiKit.Text(mapImage, $"Npc name {i}", 15, UiKit.Gold, TextAlignmentOptions.Center);
                    var nr = name.rectTransform;
                    nr.anchorMin = nr.anchorMax = Vector2.zero;
                    nr.pivot = new Vector2(0.5f, 1f);
                    nr.sizeDelta = new Vector2(220, 24);
                    nr.anchoredPosition = at - new Vector2(0, 7);
                    name.textWrappingMode = TextWrappingModes.NoWrap;
                    name.outlineWidth = 0.25f;
                    name.raycastTarget = false;
                    name.text = state.NpcName(i);
                }

            if (TravelRegion != null) PlaceList(size.x + 2 * pad, pageW);

            var mark = UiKit.Box(mapImage, "You", UiKit.Dot, Vector2.zero, new Vector2(22, 22), Vector2.zero, new Vector2(0.5f, 0.5f));
            mark.type = Image.Type.Simple;
            heroMark = mark.rectTransform;
            PlaceHero();

            var legend = UiKit.Text(menuBody, "Hint", 20, UiKit.Stone, TextAlignmentOptions.BottomRight);
            UiKit.Fill(legend.rectTransform, new Vector4(0, 0, 8, 0));
            var shut = UiKit.Text(menuBody, "Barred hint", 20, UiKit.Stone, TextAlignmentOptions.BottomLeft);
            UiKit.Fill(shut.rectTransform, new Vector4(8, 0, 0, 0));
            shut.text = Lang.T("map.barred", UiKit.Hex(UiKit.Terracotta), UiKit.Hex(UiKit.Stone));
            legend.text = Lang.T("map.legend", UiKit.Hex(UiKit.Gold)) +
                          (Travel == null ? "" : Lang.Current == "en" ? "   ·   click: go there (editor)" : "   ·   клик: перенестись туда (редактор)");
        }

        /// A shut way on the map: a round badge, a white cross on it for a thing in the way, a white
        /// bar for a gate barred from the other side.
        static void BarredMark(RectTransform map, Door d, Vector2 at)
        {
            bool shortcut = !d.HasObstacle;
            var badge = UiKit.Box(map, $"Barred {d.Id}", UiKit.Disc, Vector2.zero, new Vector2(26, 26), Vector2.zero, new Vector2(0.5f, 0.5f));
            badge.type = Image.Type.Simple;
            badge.color = shortcut ? UiKit.Stone : UiKit.Terracotta;
            badge.raycastTarget = false;
            badge.rectTransform.anchoredPosition = at;
            foreach (float turn in shortcut ? new[] { 0f } : new[] { 45f, -45f })
            {
                var bar = UiKit.Rect(badge.transform, "Bar", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                     new Vector2(shortcut ? 14f : 15f, 3.6f), Vector2.zero);
                bar.localRotation = Quaternion.Euler(0f, 0f, turn);
                var img = bar.gameObject.AddComponent<Image>();
                img.color = UiKit.Cream;
                img.raycastTarget = false;
            }
        }

        void PlaceHero()
        {
            if (heroMark == null || mapImage == null) return;
            var w = state.W;
            var p = heroAt();
            var size = mapImage.sizeDelta;
            // world x = tile x, world z = Height - tile y: the map's bottom-left is (0, 0)
            heroMark.anchoredPosition = new Vector2(p.x / w.Width * size.x, p.z / w.Height * size.y);
            float pulse = 1f + 0.18f * Mathf.Sin(Time.unscaledTime * 5f);
            heroMark.localScale = Vector3.one * pulse;
        }

        /// The settings: for now the language, one row each, the one in use lit.
        void SettingsPage()
        {
            var title = UiKit.Text(menuBody, "Language", 32, UiKit.Gold, bold: true);
            Place(title.rectTransform, new Vector2(0, -8), new Vector2(640, 48));
            title.text = Lang.T("settings.language");
            for (int i = 0; i < Lang.Codes.Length; i++)
            {
                bool on = Lang.Codes[i] == Lang.Current;
                var row = UiKit.Box(menuBody, $"Lang {Lang.Codes[i]}", on ? UiKit.TabLit : UiKit.Tab, new Vector2(0, 1),
                                    new Vector2(520, 60), new Vector2(0, -70 - i * 70));
                var label = UiKit.Text(row.transform, "Label", 28, on ? UiKit.Gold : UiKit.Cream, TextAlignmentOptions.MidlineLeft, bold: on);
                UiKit.Fill(label.rectTransform, new Vector4(24, 0, 16, 0));
                label.text = (on ? "♦  " : "◊  ") + Lang.Names[i];
                var code = Lang.Codes[i];
                UiKit.Clickable(row, () => Lang.Set(code));
            }
            var hint = UiKit.Text(menuBody, "Hint", 22, UiKit.Stone);
            Place(hint.rectTransform, new Vector2(0, -70 - Lang.Codes.Length * 70 - 16), new Vector2(900, 40));
            hint.text = Lang.T("settings.hint");
        }

        /// Up / down on the settings page: the language before or after.
        public void PadSettings(int dy)
        {
            if (page != Page.Settings || dy == 0) return;
            int i = Array.IndexOf(Lang.Codes, Lang.Current);
            Lang.Set(Lang.Codes[(i + dy + Lang.Codes.Length) % Lang.Codes.Length]);
        }

        // ---------- small helpers ----------

        void Flash(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            messageTime = 4f;
            message.text = text;
            messagePanel.SetActive(true);
            messagePanel.transform.SetAsLastSibling();
        }

        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        static void Place(RectTransform rt, Vector2 topLeft, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = size;
            rt.anchoredPosition = topLeft;
        }

        /// A scrolling area inside `parent` (inset by pad); returns the content to fill.
        static RectTransform Scroll(Transform parent, Vector4 pad)
        {
            var view = UiKit.Rect(parent, "Scroll", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.Fill(view, pad);
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);   // catches the wheel
            var content = UiKit.Rect(view, "Content", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            return content;
        }

        static void Grow(TextMeshProUGUI t, string text)
        {
            t.text = text;
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.anchoredPosition = Vector2.zero;
            var content = (RectTransform)rt.parent;
            float h = t.GetPreferredValues(text, content.rect.width > 0 ? content.rect.width : 1300f, 0f).y + 20f;
            rt.sizeDelta = new Vector2(0, h);
            content.sizeDelta = new Vector2(0, h);
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        /// Beside the map (editor): every place by its kind, a click takes the hero there.
        void PlaceList(float mapWidth, float pageWidth)
        {
            var w = state.W;
            string[] order = { "village", "meadow", "forest", "swamp", "lake", "hills", "ruins", "tower" };
            var lines = new List<(string text, int region, bool head, string biome)>();
            foreach (var b in order.Concat(w.Regions.Select(r => r.Biome).Distinct().Where(b => !order.Contains(b))))
            {
                var of = w.Regions.Where(r => r.Biome == b).OrderBy(r => state.RegionName(r.Id)).ToList();
                if (of.Count == 0) continue;
                lines.Add((BiomeName(b), -1, true, b));
                foreach (var r in of) lines.Add((state.RegionName(r.Id), r.Id, false, b));
            }
            // two columns, split between kinds, as even as can be
            int half = lines.Count / 2, split = 0;
            for (int i = 0, best = int.MaxValue; i < lines.Count; i++)
                if (lines[i].head && Math.Abs(i - half) < best) { best = Math.Abs(i - half); split = i; }
            float colW = (pageWidth - mapWidth) / 2f - 20f, rowH = 21f;
            for (int c = 0; c < 2; c++)
            {
                var col = UiKit.Rect(menuBody, c == 0 ? "Places left" : "Places right", new Vector2(c, 1), new Vector2(c, 1), new Vector2(c, 1),
                                     new Vector2(colW, 660), new Vector2(c == 0 ? 8 : -8, -6));
                int from = c == 0 ? 0 : split, to = c == 0 ? split : lines.Count;
                for (int i = from; i < to; i++)
                {
                    var (text, region, head, biome) = lines[i];
                    float y = -(i - from) * rowH - (head && i > from ? 6 : 0) - CountHeads(lines, from, i) * 6;
                    var row = UiKit.Box(col, head ? $"Kind {text}" : $"Place {region}", null, new Vector2(0, 1), new Vector2(colW, rowH), new Vector2(0, y), new Vector2(0, 1));
                    row.color = new Color(1f, 1f, 1f, 0f);
                    var t = UiKit.Text(row.transform, "Label", head ? 17 : 16,
                                       head ? UiKit.Gold : biome == "swamp" ? new Color(0.6f, 0.88f, 0.78f) : UiKit.Cream,
                                       TextAlignmentOptions.MidlineLeft, bold: head);
                    UiKit.Fill(t.rectTransform, new Vector4(head ? 0 : 14, 0, 0, 0));
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.overflowMode = TextOverflowModes.Ellipsis;
                    t.text = head ? text.ToUpper() : text;
                    if (head) continue;
                    int id = region;
                    UiKit.Clickable(row, () => { if (TravelRegion(id)) CloseMenu(); });
                }
            }
        }

        static int CountHeads(List<(string text, int region, bool head, string biome)> lines, int from, int to)
        {
            int n = 0;
            for (int i = from + 1; i < to; i++) if (lines[i].head) n++;
            return n;
        }

        // the land's kinds on the map, for work on the look (Russian and English)
        static string BiomeName(string biome)
        {
            bool en = Lang.Current == "en";
            return biome switch
            {
                "village" => en ? "village" : "деревня",
                "meadow" => en ? "meadow" : "луг",
                "forest" => en ? "forest" : "лес",
                "swamp" => en ? "swamp" : "болото",
                "lake" => en ? "lake" : "озеро",
                "hills" => en ? "hills" : "холмы",
                "ruins" => en ? "ruins" : "руины",
                "tower" => en ? "tower" : "башня",
                _ => biome,
            };
        }
    }

    /// A click on the map: where on it, from its bottom-left corner.
    sealed class MapClick : MonoBehaviour, IPointerClickHandler
    {
        public Action<Vector2> Picked;

        public void OnPointerClick(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local)) return;
            Picked?.Invoke(local + rt.rect.size * rt.pivot);
        }
    }
}
