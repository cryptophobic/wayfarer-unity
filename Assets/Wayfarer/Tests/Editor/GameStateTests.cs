using System.Linq;
using NUnit.Framework;
using Wayfarer.World;

namespace Wayfarer.Tests
{
    // GameState plays a world by what the exporter wrote. The Python checker's walkthrough
    // (rules.json) must work here step by step: if the C# port and the Python rules ever
    // disagree, this fails.
    public class GameStateTests
    {
        static readonly string[] Worlds = { "Assets/Wayfarer/Worlds/world_42", "Assets/Wayfarer/Worlds/world_42_360x264",
                                                   "Assets/Wayfarer/Worlds/world_3_fat",
                                                   // the six lands, each with its dungeons (tools/export.py --land ... --dungeons)
                                                   "Assets/Wayfarer/Worlds/land_1_lowlands", "Assets/Wayfarer/Worlds/land_2_kingless",
                                                   "Assets/Wayfarer/Worlds/land_3_marshes", "Assets/Wayfarer/Worlds/land_4_borderland",
                                                   "Assets/Wayfarer/Worlds/land_5_orepass", "Assets/Wayfarer/Worlds/land_6_highlands" };

        [TestCaseSource(nameof(Worlds))]
        public void PlaysTheCheckersWalkthrough(string folder)
        {
            var w = WorldLoader.LoadFolder(folder);
            var g = new GameState(w);
            foreach (var step in w.Rules.walkthrough)
            {
                switch (step.kind)
                {
                    case "get":
                        int spot = w.Spots.FindIndex(s => s.Item == step.item);
                        var line = spot >= 0 ? g.Search(spot) : g.PickUp(step.item);
                        Assert.IsFalse(string.IsNullOrEmpty(line), step.item);
                        Assert.Contains(step.item, g.Inventory, step.item);
                        break;
                    case "craft":
                        var recipe = w.Rules.recipes.First(r => r.item == step.item);
                        int where = string.IsNullOrEmpty(recipe.station)
                            ? w.StartRegion
                            : w.Regions.First(r => recipe.stationBiomes.Contains(r.Biome)).Id;
                        for (int i = 0; i < 5 && !g.Inventory.Contains(step.item); i++) g.Craft(where);
                        Assert.Contains(step.item, g.Inventory, "craft " + step.item);
                        break;
                    default:
                        var door = w.Doors.First(d => d.Id == step.door);
                        var item = step.items.First(g.Inventory.Contains);
                        var (cleared, text) = g.Use(item, door);
                        Assert.IsTrue(cleared, $"{item} on {door.Obstacle}: {text}");
                        Assert.IsFalse(g.Barred(door));
                        break;
                }
            }
        }

        [TestCaseSource(nameof(Worlds))]
        public void WrongItemsDoNothingAndSayWhy(string folder)
        {
            var w = WorldLoader.LoadFolder(folder);
            foreach (var l in w.Rules.locks)
            {
                var door = w.Doors.First(d => d.Id == l.door);
                foreach (var it in w.Rules.items)
                {
                    var g = new GameState(w);
                    var (cleared, text) = g.Use(it.name, door);
                    bool fits = l.reactions.Any(r => r.messages.Intersect(it.emits).Any());
                    Assert.AreEqual(fits, cleared, $"{it.name} on {l.obstacle}");
                    Assert.IsFalse(string.IsNullOrEmpty(text));
                }
            }
        }

        [Test]
        public void ShortcutsOpenOnlyFromTheirSide()
        {
            var w = WorldLoader.LoadFolder(Worlds[0]);
            foreach (var d in w.Doors.Where(d => d.Kind == "shortcut" && !d.HasObstacle))
            {
                var g = new GameState(w);
                int other = d.OpensFrom == d.A ? d.B : d.A;
                Assert.IsFalse(g.OpenShortcut(d, other).opened);
                Assert.IsTrue(g.Barred(d));
                Assert.IsTrue(g.OpenShortcut(d, d.OpensFrom).opened);
                Assert.IsFalse(g.Barred(d));
            }
        }

        [Test]
        public void TalkingFillsTheJournalAndItemTopicsComeAfterTheObstacle()
        {
            var w = WorldLoader.LoadFolder(Worlds[0]);
            var g = new GameState(w);
            int facts = 0;
            for (int n = 0; n < w.Npcs.Count; n++)
            {
                var talk = w.Dialogue.npcs[n];
                facts += talk.facts.Length;
                var first = g.Topics(n);
                Assert.AreEqual("who", first[0].Key);
                Assert.AreEqual("bye", first[^1].Key);
                Assert.AreEqual(talk.facts.Count(f => f.kind == "obstacle"), first.Count(t => t.Key.StartsWith("fact:")));
                foreach (var t in first) g.Ask(n, t.Key);
                foreach (var t in g.Topics(n)) g.Ask(n, t.Key);   // the item / recipe questions now show
                Assert.IsTrue(g.Topics(n).All(t => t.Asked));
                Assert.IsFalse(string.IsNullOrEmpty(g.Ask(n, "way")));
            }
            Assert.AreEqual(facts, g.Journal.Count);
            Assert.IsTrue(g.Heard.Contains(w.FinishRegion));
            Assert.IsFalse(g.JournalEntries().Any(e => e.done));
        }

        [Test]
        public void SearchingASpotTwiceFindsNothingNew()
        {
            var w = WorldLoader.LoadFolder(Worlds[0]);
            var g = new GameState(w, "en");
            for (int i = 0; i < w.Spots.Count; i++)
            {
                int before = g.Inventory.Count;
                g.Search(i);
                Assert.AreEqual(before + (string.IsNullOrEmpty(w.Spots[i].Item) ? 0 : 1), g.Inventory.Count);
                Assert.AreEqual(g.Line("searchedAlready"), g.Search(i));
                Assert.AreEqual(before + (string.IsNullOrEmpty(w.Spots[i].Item) ? 0 : 1), g.Inventory.Count);
            }
        }
    }
}
