using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Wayfarer.World
{
    /// The game's rules for walking a world, a port of the Python game/state.py, played from what
    /// the exporter wrote (rules.json, dialogue.json): no rule and no sentence is made up here.
    /// Pure logic, no scene: the Explorer and its HUD call it, tests play whole worlds through it.
    ///
    /// Verbs return the line the player reads, in the chosen language ("uk" or "en").
    /// Tools are never used up; ingredients are. A shortcut opens only from its opensFrom side.
    public sealed class GameState
    {
        public readonly WorldData W;
        /// "uk", "en" or "ru"; the menu may change it while playing.
        public string Lang;

        public readonly List<string> Inventory = new();            // in pickup order
        public readonly HashSet<int> Opened = new();               // door ids: cleared obstacles, unbarred shortcuts
        public readonly HashSet<int> Searched = new();             // spot indices
        public readonly HashSet<string> Made = new();              // items crafted
        public readonly HashSet<int> Visited = new();              // regions set foot in
        public readonly HashSet<int> Heard = new();                // regions someone named
        public readonly List<(int npc, int fact)> Journal = new(); // in the order heard
        public bool Won { get; private set; }

        readonly HashSet<(int npc, string topic)> asked = new();
        readonly Dictionary<string, RuleItemJson> items = new();
        readonly Dictionary<int, LockJson> locks = new();
        readonly Dictionary<int, Door> doors = new();
        readonly Dictionary<string, string> taken = new();         // item -> where it went (nothing: still lying there)

        public GameState(WorldData w, string lang = "uk")
        {
            if (w.Rules == null || w.Dialogue == null)
                throw new InvalidOperationException("this world has no rules.json / dialogue.json: re-export it from Python");
            W = w;
            Lang = lang;
            foreach (var it in w.Rules.items) items[it.name] = it;
            foreach (var l in w.Rules.locks) locks[l.door] = l;
            foreach (var d in w.Doors) doors[d.Id] = d;
            Visited.Add(w.StartRegion);
        }

        string T(string en, string uk, string ru = null) => global::Wayfarer.Lang.Pick(Lang, uk, en, ru);

        /// A copy of where the game stands (the autosave).
        public GameState Copy()
        {
            var g = new GameState(W, Lang);
            g.RestoreFrom(this);
            return g;
        }

        /// Back to a saved point: every list and set as it was there.
        public void RestoreFrom(GameState s)
        {
            Inventory.Clear(); Inventory.AddRange(s.Inventory);
            Opened.Clear(); Opened.UnionWith(s.Opened);
            Searched.Clear(); Searched.UnionWith(s.Searched);
            Made.Clear(); Made.UnionWith(s.Made);
            Visited.Clear(); Visited.UnionWith(s.Visited);
            Heard.Clear(); Heard.UnionWith(s.Heard);
            Journal.Clear(); Journal.AddRange(s.Journal);
            asked.Clear(); asked.UnionWith(s.asked);
            taken.Clear(); foreach (var kv in s.taken) taken[kv.Key] = kv.Value;
            Won = s.Won;
        }

        /// A fixed line by key: intro, won, searchedAlready, nothingToUseOn, gateThisSide,
        /// gateOtherSide, gateOpened, nothingToCraft, topicWho, topicWay, topicBye.
        public string Line(string key)
        {
            var l = Array.Find(W.Dialogue.lines, x => x.key == key);
            return l == null ? key : T(l.en, l.uk, l.ru);
        }

        public string ItemName(string item) => items.TryGetValue(item, out var it) ? T(it.nameEn, it.nameUk, it.nameRu) : item;

        public string NpcName(int npc) => T(W.Dialogue.npcs[npc].nameEn, W.Dialogue.npcs[npc].nameUk, W.Dialogue.npcs[npc].nameRu);

        public string RegionName(int region)
        {
            var r = W.Regions.Find(x => x.Id == region);
            return r == null ? "" : T(r.NameEn, r.NameUk, r.NameRu);
        }

        string Biome(int region) => W.Regions.Find(x => x.Id == region)?.Biome ?? "";

        // ---------- the map ----------

        public Door DoorAt(int x, int y)
        {
            foreach (var d in W.Doors)
                if (x >= d.Tile.x && x < d.Tile.x + 2 && y >= d.Tile.y && y < d.Tile.y + 2) return d;
            return null;
        }

        /// Closed: an obstacle not cleared yet, or a shortcut not opened yet.
        public bool Barred(Door d) => !Opened.Contains(d.Id) && (d.HasObstacle || d.Kind == "shortcut");

        public int NpcAt(int x, int y) =>
            W.Npcs.FindIndex(n => x >= n.Tile.x && x < n.Tile.x + 2 && y >= n.Tile.y && y < n.Tile.y + 2);

        /// Whether the player cannot stand on tile (x, y): not walkable, a person, or a barred door.
        /// Closed to the hero. `people`: whether people stand in the way (the grid game: yes; the 3D
        /// walk lets you pass them, so nobody blocks a narrow way).
        public bool Solid(int x, int y, bool people = true)
        {
            if (!W.InBounds(x, y) || !W.IsWalkable(x, y) || people && NpcAt(x, y) >= 0) return true;
            var d = DoorAt(x, y);
            return d != null && Barred(d);
        }

        /// Step into a region. True the first time.
        public bool Visit(int region) => region != WorldData.Wall && Visited.Add(region);

        /// Reaching the goal tile wins.
        public string Arrive(int x, int y)
        {
            if (Won || x != W.Goal.x || y != W.Goal.y) return null;
            Won = true;
            return Line("won");
        }

        // ---------- verbs ----------

        /// Whether an item still lies where the world put it (in the open or in a spot).
        public bool Lying(string item) => !taken.ContainsKey(item) && W.Items.Exists(i => i.Name == item);

        /// Where an item came from, for the menu: "у човні, Тихі поля", "Тихі поля", or null if it
        /// was made (or never found).
        public string FoundWhere(string item)
        {
            if (!taken.TryGetValue(item, out var how)) return null;
            if (how == "searched")
            {
                var s = W.Spots.Find(x => x.Item == item);
                return s == null ? null : $"{T(s.WhereEn, s.WhereUk, s.WhereRu)}, {RegionName(s.Region)}";
            }
            var it = W.Items.Find(i => i.Name == item);
            return it == null ? null : RegionName(it.Region);
        }

        /// Pick up an item lying in the open (not hidden in a spot). Returns the line, or null.
        public string PickUp(string item)
        {
            var it = W.Items.Find(i => i.Name == item);
            if (it == null || !string.IsNullOrEmpty(it.Spot) || !Lying(item)) return null;
            taken[item] = "picked";
            Inventory.Add(item);
            return T(items[item].foundEn, items[item].foundUk, items[item].foundRu);
        }

        /// Search a find-spot: take what is hidden there.
        public string Search(int spot)
        {
            var s = W.Spots[spot];
            var lines = W.Dialogue.spots[spot];
            if (!Searched.Add(spot)) return Line("searchedAlready");
            if (string.IsNullOrEmpty(s.Item) || !Lying(s.Item)) return T(lines.emptyEn, lines.emptyUk, lines.emptyRu);
            taken[s.Item] = "searched";
            Inventory.Add(s.Item);
            return T(lines.foundEn, lines.foundUk, lines.foundRu);
        }

        /// What bumping into a barred door says.
        public string Blocks(Door d, int region)
        {
            if (!Barred(d)) return null;
            if (!d.HasObstacle) return Line(d.OpensFrom == region ? "gateThisSide" : "gateOtherSide");
            var l = locks[d.Id];
            return Inventory.Count > 0 ? T(l.blocksEn, l.blocksUk, l.blocksRu) : T(l.blocksEmptyEn, l.blocksEmptyUk, l.blocksEmptyRu);
        }

        /// Use an inventory item on the obstacle in a door.
        public (bool cleared, string text) Use(string item, Door d)
        {
            if (!d.HasObstacle || Opened.Contains(d.Id) || !locks.TryGetValue(d.Id, out var l))
                return (false, Line("nothingToUseOn"));
            var emits = items.TryGetValue(item, out var it) ? it.emits : Array.Empty<string>();
            foreach (var r in l.reactions)
                if (r.messages.Intersect(emits).Any())
                {
                    Opened.Add(d.Id);
                    return (true, T(r.en, r.uk, r.ru));
                }
            var no = Array.Find(W.Rules.noEffect, n => n.item == item && n.door == d.Id);
            return (false, no != null ? T(no.en, no.uk, no.ru) : Line("nothingToUseOn"));
        }

        /// A shortcut is barred from one side: it opens only from opensFrom.
        public (bool opened, string text) OpenShortcut(Door d, int region)
        {
            if (Opened.Contains(d.Id) || d.Kind != "shortcut" || d.HasObstacle) return (false, "");
            if (region != d.OpensFrom) return (false, Line("gateOtherSide"));
            Opened.Add(d.Id);
            return (true, Line("gateOpened"));
        }

        /// What an item can do: "спалити", "освітити".
        public string[] Uses(string item) =>
            items.TryGetValue(item, out var it) ? (Lang == "en" ? it.usesEn : Lang == "ru" && it.usesRu != null && it.usesRu.Length > 0 ? it.usesRu : it.usesUk) ?? Array.Empty<string>() : Array.Empty<string>();

        public RecipeJson RecipeFor(string item) => Array.Find(W.Rules.recipes, r => r.item == item);

        /// The recipes worth showing: not made yet, and either someone told you or you carry a part of it.
        public List<RecipeJson> KnownRecipes() =>
            W.Rules.recipes.Where(r => !Made.Contains(r.item) && !Inventory.Contains(r.item) &&
                                       (r.ingredients.Any(Inventory.Contains) || HeardOfRecipe(r.item))).ToList();

        bool HeardOfRecipe(string item) =>
            Journal.Any(e => { var f = W.Dialogue.npcs[e.npc].facts[e.fact]; return f.kind == "recipe" && f.item == item; });

        /// Whether this recipe can be made here and now.
        public bool CanCraft(RecipeJson r, int region) =>
            !Inventory.Contains(r.item) && r.ingredients.All(Inventory.Contains) &&
            (string.IsNullOrEmpty(r.station) || region != WorldData.Wall && r.stationBiomes.Contains(Biome(region)));

        /// Make this one (the menu's button). Returns (made?, the line).
        public (bool made, string text) Craft(RecipeJson r, int region)
        {
            if (!r.ingredients.All(Inventory.Contains)) return (false, Line("nothingToCraft"));
            if (!CanCraft(r, region)) return (false, T(r.needStationEn, r.needStationUk, r.needStationRu));
            foreach (var i in r.ingredients) Inventory.Remove(i);
            Inventory.Add(r.item);
            Made.Add(r.item);
            return (true, T(r.madeEn, r.madeUk, r.madeRu));
        }

        /// Recipes whose ingredients you carry.
        public List<RecipeJson> Craftable() =>
            W.Rules.recipes.Where(r => !Inventory.Contains(r.item) && r.ingredients.All(Inventory.Contains)).ToList();

        /// Make the first thing you can here. Returns (the item made or null, the line).
        public (string made, string text) Craft(int region)
        {
            var options = Craftable();
            if (options.Count == 0) return (null, Line("nothingToCraft"));
            foreach (var r in options)
            {
                if (!string.IsNullOrEmpty(r.station) && (region == WorldData.Wall || !r.stationBiomes.Contains(Biome(region))))
                    continue;
                foreach (var i in r.ingredients) Inventory.Remove(i);
                Inventory.Add(r.item);
                Made.Add(r.item);
                return (r.item, T(r.madeEn, r.madeUk, r.madeRu));
            }
            var first = options[0];
            return (null, T(first.needStationEn, first.needStationUk, first.needStationRu));
        }

        // ---------- talking ----------

        public readonly struct Topic
        {
            public readonly string Key;     // "who", "way", "bye", or "fact:<index>"
            public readonly string Label;
            public readonly bool Asked;
            public Topic(string key, string label, bool asked) { Key = key; Label = label; Asked = asked; }
        }

        /// What you can ask this person now: who, the way, every obstacle they know, and the items
        /// and recipes for it once you've asked about an obstacle; then goodbye.
        public List<Topic> Topics(int npc)
        {
            var talk = W.Dialogue.npcs[npc];
            bool heardObstacle = Enumerable.Range(0, talk.facts.Length)
                .Any(k => talk.facts[k].kind == "obstacle" && asked.Contains((npc, "fact:" + k)));
            var keys = new List<(string key, string label)> { ("who", Line("topicWho")), ("way", Line("topicWay")) };
            for (int k = 0; k < talk.facts.Length; k++)
                if (talk.facts[k].kind == "obstacle" || heardObstacle)
                    keys.Add(("fact:" + k, T(talk.facts[k].topicEn, talk.facts[k].topicUk, talk.facts[k].topicRu)));
            keys.Add(("bye", Line("topicBye")));
            return keys.Select(t => new Topic(t.key, t.label, asked.Contains((npc, t.key)))).ToList();
        }

        public string Greeting(int npc) => T(W.Dialogue.npcs[npc].greetingEn, W.Dialogue.npcs[npc].greetingUk, W.Dialogue.npcs[npc].greetingRu);

        /// The answer to a topic (null for goodbye). Facts go to the journal; answers name regions.
        public string Ask(int npc, string key)
        {
            asked.Add((npc, key));
            var talk = W.Dialogue.npcs[npc];
            if (key == "who") return T(talk.whoEn, talk.whoUk, talk.whoRu);
            if (key == "way")
            {
                Heard.Add(W.FinishRegion);
                if (talk.wayNext >= 0) Heard.Add(talk.wayNext);
                return T(talk.wayEn, talk.wayUk, talk.wayRu);
            }
            if (!key.StartsWith("fact:")) return null;
            int k = int.Parse(key.Substring(5));
            var f = talk.facts[k];
            foreach (var r in new[] { f.near, f.far, f.region }) if (r >= 0) Heard.Add(r);
            if (!Journal.Contains((npc, k))) Journal.Add((npc, k));
            return T(f.textEn, f.textUk, f.textRu);
        }

        /// [(who told you, what they said, done?)]: done once the obstacle is cleared, the item
        /// found, or the thing made.
        public List<(string who, string text, bool done)> JournalEntries() =>
            Journal.Select(e =>
            {
                var f = W.Dialogue.npcs[e.npc].facts[e.fact];
                return (NpcName(e.npc), T(f.textEn, f.textUk, f.textRu), FactDone(f));
            }).ToList();

        public bool FactDone(FactJson f) => f.kind switch
        {
            "obstacle" => Opened.Contains(f.door),
            "item" => !Lying(f.item),
            _ => Made.Contains(f.item),
        };
    }
}
