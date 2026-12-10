using System;

namespace Wayfarer.Battle
{
    // 1:1 mirror of the document written by Wayfarer/tools/export_battle.py (its docstring is the
    // spec): a battle log played out in Python, the board and, after every action, the events and
    // everyone's state. Unity plays it back and knows none of the rules.
    // Missing ids and cells are -1, missing strings "". Cells: y grows downwards, as in tactics/core.

    [Serializable]
    public class BattleJson
    {
        public string format;
        public int version;
        public string source, scenario, about;
        public int seed;
        public BoardJson board;
        public UnitInfoJson[] units;
        public AbilityInfoJson[] abilities;
        public StateJson start;
        public StepJson[] steps;
        public ResultJson result;
    }

    [Serializable] public class CellJson { public int x, y; }

    [Serializable]
    public class BoardJson
    {
        public int width, height, power;
        public CellJson[] blocked;
        public string biome;   // optional: where the battle happens (village, forest...); "" = unknown
    }

    [Serializable]
    public class UnitInfoJson
    {
        public int id, side;
        public string kind, label, labelEn, labelRu;
        public int hp, shield;
        public int levels;               // > 0: a unit with stances (Gart), its highest blow level
        public int move, initiative;     // 0 in battles exported before they were added
        public float fear;               // > 0: has spirit and may yield
        public string[] abilities;
    }

    [Serializable]
    public class AbilityInfoJson
    {
        public string name, uk, en, ru;
        public int range, area, damage;
        public bool delay;
    }

    [Serializable]
    public class StateJson
    {
        public int round, active, mp, winner;
        public int[] queue;              // who still acts this round, the active one first (absent in older files)
        public int[] next;               // the next round's order as it stands now
        public UnitStateJson[] units;    // every unit of the battle, in id order; the gone ones !alive
    }

    [Serializable]
    public class UnitStateJson
    {
        public int id;
        public bool alive;
        public int x, y, fx, fy;         // cell and facing (one of 8 directions)
        public int hp;
        public float spirit;
        public int shield;
        public string stance;            // "defense" | "attack" | ""
        public int level;                // blow level in attack (Gart), 0..levels
        public bool trick;               // a trick (wait, slip) at hand (Rhen)
        public int focus;
        public string casting;           // ability being cast, "" if none
        public int cx, cy;               // ... on this cell
        public bool held, guarded, winded;
    }

    [Serializable]
    public class StepJson
    {
        public ActionJson action;
        public int actor;
        public EventJson[] events;
        public StateJson state;
    }

    [Serializable]
    public class ActionJson
    {
        public string kind;              // "move" | "dash" | "use" | "end"
        public string dir, ability;
        public int target, x, y, ally;
    }

    /// One of core.step's event tuples, flattened; which fields mean what depends on `type`.
    [Serializable]
    public class EventJson
    {
        public string type;
        public int unit, target;
        public string ability;
        public float amount;
        public int x, y;
        public string note;
    }

    [Serializable] public class ResultJson { public int winner, round; }
}
