using System.IO;
using System.Linq;
using NUnit.Framework;
using Wayfarer.Battle;

namespace Wayfarer.Tests
{
    // What the replay relies on in the documents tools/export_battle.py writes: every frame holds
    // every unit, moves are one cell, units only leave by dying or yielding, the log has a line for
    // everything it does not leave to the picture.
    public class BattleRecordTests
    {
        const string Folder = "Assets/Wayfarer/Battles";

        static string[] Files() => Directory.GetFiles(Folder, "*.json").OrderBy(f => f).ToArray();
        static BattleRecord Load(string file) => BattleRecord.Parse(File.ReadAllText(file), Path.GetFileName(file));

        [Test]
        public void EveryDemoBattleLoads()
        {
            var files = Files();
            Assert.IsNotEmpty(files, "no demo battles (tools/export_battle.py)");
            foreach (var f in files)
            {
                var r = Load(f);
                Assert.Greater(r.Frames, 1, f);
                Assert.AreEqual(r.Doc.result.winner, r.Frame(r.Frames - 1).winner, f);
            }
        }

        [Test]
        public void MovesAreOneCellAndUnitsLeaveOnlyByDyingOrYielding()
        {
            foreach (var f in Files())
            {
                var r = Load(f);
                for (int i = 1; i < r.Frames; i++)
                {
                    var before = r.Frame(i - 1).units.ToDictionary(u => u.id);
                    var step = r.StepInto(i);
                    var gone = step.events.Where(e => e.type == "died" || e.type == "yielded").Select(e => e.unit).ToHashSet();
                    foreach (var e in step.events.Where(e => e.type == "moved"))
                    {
                        var p = before[e.unit];
                        Assert.AreEqual(1, System.Math.Max(System.Math.Abs(e.x - p.x), System.Math.Abs(e.y - p.y)), $"{f} step {i}");
                        Assert.IsFalse(r.IsBlocked(e.x, e.y), $"{f} step {i}: into a rock");
                    }
                    foreach (var u in r.Frame(i).units)
                        if (before[u.id].alive && !u.alive)
                            Assert.IsTrue(gone.Contains(u.id), $"{f} step {i}: unit {u.id} vanished");
                }
            }
        }

        [Test]
        public void TheLogHasWordsForEveryEvent()
        {
            foreach (var f in Files())
            {
                var r = Load(f);
                foreach (var (s, e) in r.Doc.steps.SelectMany(s => s.events.Select(e => (s, e))))
                {
                    var line = BattleText.Line(r, e, s);
                    if (line == null) continue;
                    StringAssert.DoesNotContain("#", line, $"{f}: {e.type} names an unknown unit");
                    Assert.IsFalse(line.StartsWith(e.type + ":"), $"{f}: no words for '{e.type}'");
                }
            }
        }

        [Test]
        public void CellsMapLikeTheWorld()
        {
            var r = Load(Files()[0]);
            var nw = r.CellCenter(0, 0);
            Assert.AreEqual(0.5f, nw.x, 1e-5);
            Assert.AreEqual(r.Height - 0.5f, nw.z, 1e-5);
        }

        [Test]
        public void RejectsOtherFormatsAndVersions()
        {
            var text = File.ReadAllText(Files()[0]);
            var e = Assert.Throws<BattleFormatException>(() =>
                BattleRecord.Parse(text.Replace("\"version\":1", "\"version\":99"), "x"));
            StringAssert.Contains("version 99", e.Message);
            e = Assert.Throws<BattleFormatException>(() =>
                BattleRecord.Parse(text.Replace("\"wayfarer-battle\"", "\"wayfarer-world\""), "x"));
            StringAssert.Contains("format", e.Message);
        }

        [Test]
        public void ReportsUnitsMissingFromAState()
        {
            var text = File.ReadAllText(Files()[0]);
            var doc = UnityEngine.JsonUtility.FromJson<BattleJson>(text);
            doc.steps[3].state.units = doc.steps[3].state.units.Skip(1).ToArray();
            var e = Assert.Throws<BattleFormatException>(() => BattleRecord.Parse(UnityEngine.JsonUtility.ToJson(doc), "x"));
            StringAssert.Contains("step 4", e.Message);
        }
    }
}
