using System;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using Wayfarer.Battle;

namespace Wayfarer.Tests
{
    // A live battle through tools/serve.py, start to finish, as BattleView plays one: the answers
    // parse with JsonUtility and every appended step passes BattleRecord's checks. Skipped where
    // the Python project is not next to this one.
    public class PythonEngineTests
    {
        const string Project = "../../PycharmProjects/Wayfarer", Python = ".venv/Scripts/python.exe";

        static PythonEngine Engine()
        {
            try { return new PythonEngine(Python, Project); }
            catch (System.IO.FileNotFoundException e) { Assert.Ignore(e.Message); return null; }
        }

        static void Wait(PythonEngine e, Func<bool> done, double seconds = 60)
        {
            var t = Stopwatch.StartNew();
            while (!done())
            {
                e.Pump(msg => Assert.Fail("python: " + msg));
                if (t.Elapsed.TotalSeconds > seconds) Assert.Fail("python did not answer in time");
                System.Threading.Thread.Sleep(10);
            }
        }

        [Test]
        public void PlaysALiveBattleToTheEnd()
        {
            using var e = Engine();
            BattleRecord record = null;
            ActionJson[] legal = null;
            e.Start("knight_rogue_vs_troll", 3, json =>
            {
                var a = JsonUtility.FromJson<LiveStartJson>(json);
                record = BattleRecord.Check(a.battle, "live");
                legal = a.legal;
            });
            Wait(e, () => record != null);
            Assert.That(legal, Is.Not.Empty);

            for (int turn = 0; turn < 300 && record.Doc.result.winner < 0; turn++)
            {
                bool answered = false;
                e.Auto(json =>
                {
                    var t = JsonUtility.FromJson<LiveTurnJson>(json);
                    record.Append(t.steps, t.result);
                    legal = t.legal;
                    answered = true;
                });
                Wait(e, () => answered);
            }
            Assert.That(record.Doc.result.winner, Is.GreaterThanOrEqualTo(0));
            Assert.That(legal, Is.Empty);
            Assert.That(record.Frame(record.Frames - 1).winner, Is.EqualTo(record.Doc.result.winner));
        }

        [Test]
        public void TakesAHerosChosenAction()
        {
            using var e = Engine();
            ActionJson[] legal = null;
            e.Start("knight_vs_troll", 1, json => legal = JsonUtility.FromJson<LiveStartJson>(json).legal);
            Wait(e, () => legal != null);
            var end = Array.Find(legal, a => a.kind == "end");
            LiveTurnJson turn = null;
            e.Act(end, json => turn = JsonUtility.FromJson<LiveTurnJson>(json));
            Wait(e, () => turn != null);
            Assert.That(turn.steps[0].action.kind, Is.EqualTo("end"));
        }
    }
}
