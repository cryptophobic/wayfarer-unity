using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Wayfarer.Battle
{
    public sealed class BattleFormatException : Exception
    {
        public readonly IReadOnlyList<string> Problems;
        public BattleFormatException(string source, IReadOnlyList<string> problems)
            : base($"Invalid battle {source}:\n  " + string.Join("\n  ", problems)) { Problems = problems; }
    }

    /// A checked battle document. Frame 0 is the start, frame k the state after step k.
    public sealed class BattleRecord
    {
        public const string Format = "wayfarer-battle";
        public static readonly int[] SupportedVersions = { 1 };

        public readonly BattleJson Doc;
        readonly Dictionary<int, UnitInfoJson> units;
        readonly Dictionary<string, AbilityInfoJson> abilities;
        readonly HashSet<Vector2Int> blocked;

        BattleRecord(BattleJson doc)
        {
            Doc = doc;
            units = doc.units.ToDictionary(u => u.id);
            abilities = (doc.abilities ?? Array.Empty<AbilityInfoJson>()).ToDictionary(a => a.name);
            blocked = new HashSet<Vector2Int>(doc.board.blocked.Select(c => new Vector2Int(c.x, c.y)));
        }

        public int Width => Doc.board.width;
        public int Height => Doc.board.height;
        public int Frames => Doc.steps.Length + 1;
        public IReadOnlyList<UnitInfoJson> Units => Doc.units;

        public StateJson Frame(int i) => i == 0 ? Doc.start : Doc.steps[i - 1].state;
        public StepJson StepInto(int frame) => frame == 0 ? null : Doc.steps[frame - 1];
        public UnitInfoJson Unit(int id) => units.TryGetValue(id, out var u) ? u : null;
        public AbilityInfoJson Ability(string name) => name != null && abilities.TryGetValue(name, out var a) ? a : null;
        public bool IsBlocked(int x, int y) => blocked.Contains(new Vector2Int(x, y));

        /// Board cell centre in world space: one cell = one unit, y flipped so the board reads as
        /// on the battle screen (row 0 at the far edge), the same mapping as WorldData.ToWorld.
        public Vector3 CellCenter(float x, float y, float h = 0f) =>
            Map != null ? Map.At(x + 0.5f, y + 0.5f) + Vector3.up * h : new(x + 0.5f, h, Height - y - 0.5f);

        /// A battle on the world's map: where its cells lie (null: the arena's own, a metre each, from 0 0).
        public Encounter.MapBoard Map;

        /// A cell's side, metres.
        public float CellSize => Map?.Cell ?? 1f;

        /// More steps of a live battle (tools/serve.py), checked like the document's own.
        public void Append(StepJson[] more, ResultJson result)
        {
            if (more == null || more.Length == 0) { if (result != null) Doc.result = result; return; }
            var p = new List<string>();
            for (int i = 0; i < more.Length; i++)
            {
                var s = more[i];
                if (s == null || s.state?.units == null || s.state.units.Length != Doc.units.Length) p.Add($"live step {i + 1}: bad state");
                else if (!units.ContainsKey(s.actor)) p.Add($"live step {i + 1}: unknown actor {s.actor}");
                else s.events ??= Array.Empty<EventJson>();
            }
            if (p.Count > 0) throw new BattleFormatException("live battle", p);
            var all = new StepJson[Doc.steps.Length + more.Length];
            Doc.steps.CopyTo(all, 0);
            more.CopyTo(all, Doc.steps.Length);
            Doc.steps = all;
            if (result != null) Doc.result = result;
        }

        public static BattleRecord Parse(string json, string source = "battle")
        {
            var p = new List<string>();
            BattleJson d = null;
            try { d = JsonUtility.FromJson<BattleJson>(json); }
            catch (Exception e) { p.Add($"not JSON ({e.Message})"); }
            if (d == null) { if (p.Count == 0) p.Add("empty document"); throw new BattleFormatException(source, p); }
            return Check(d, source);
        }

        public static BattleRecord Check(BattleJson d, string source)
        {
            var p = new List<string>();

            if (d.format != Format) p.Add($"format is '{d.format}', expected '{Format}'");
            if (!SupportedVersions.Contains(d.version)) p.Add($"version {d.version} is not supported");
            if (p.Count > 0) throw new BattleFormatException(source, p);   // the rest may not even apply

            if (d.board == null || d.board.width <= 0 || d.board.height <= 0) p.Add("bad board");
            if (d.board?.blocked == null && d.board != null) d.board.blocked = Array.Empty<CellJson>();
            if (d.units == null || d.units.Length == 0) p.Add("no units");
            if (d.start == null) p.Add("no start state");
            if (d.steps == null) p.Add("no steps");
            if (p.Count > 0) throw new BattleFormatException(source, p);

            var ids = new HashSet<int>(d.units.Select(u => u.id));
            if (ids.Count != d.units.Length) p.Add("unit ids repeat");
            bool In(int x, int y) => x >= 0 && y >= 0 && x < d.board.width && y < d.board.height;
            void CheckState(string where, StateJson s)
            {
                if (s?.units == null || s.units.Length != d.units.Length) { p.Add($"{where}: {s?.units?.Length ?? 0} units, expected {d.units.Length}"); return; }
                foreach (var u in s.units)
                {
                    if (!ids.Contains(u.id)) p.Add($"{where}: unknown unit {u.id}");
                    else if (u.alive && !In(u.x, u.y)) p.Add($"{where}: unit {u.id} off the board at {u.x},{u.y}");
                }
            }
            CheckState("start", d.start);
            for (int i = 0; i < d.steps.Length && p.Count < 20; i++)
            {
                var s = d.steps[i];
                if (s == null) { p.Add($"step {i + 1}: missing"); continue; }
                if (!ids.Contains(s.actor)) p.Add($"step {i + 1}: unknown actor {s.actor}");
                s.events ??= Array.Empty<EventJson>();
                foreach (var e in s.events)
                    if (e.unit != -1 && !ids.Contains(e.unit)) p.Add($"step {i + 1}: {e.type} names unknown unit {e.unit}");
                CheckState($"step {i + 1}", s.state);
            }
            if (p.Count > 0) throw new BattleFormatException(source, p);
            return new BattleRecord(d);
        }
    }
}
