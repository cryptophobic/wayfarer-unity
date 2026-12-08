using System;
using System.Globalization;

namespace Wayfarer.Battle
{
    /// Battle events as lines for the log on screen (Ukrainian). A placeholder until the game's
    /// texts (game/text.py) come over properly.
    public static class BattleText
    {
        public static string Name(BattleRecord r, int id) => r.Unit(id)?.label ?? $"#{id}";
        public static string AbilityName(BattleRecord r, string name) => r.Ability(name)?.uk ?? name;

        public static string Stance(string s) => s switch
        {
            "defense" => "захист",
            "attack" => "атака",
            _ => "без стійки",
        };

        // Events after a "used" that already tell what the ability did: then "used" says nothing.
        static readonly string[] Effects =
            { "hit", "cast", "calmed", "stance", "level", "guarded", "held", "turned", "unmoved", "rallied", "dashed" };

        /// A line for the log, or null for what the picture shows well enough (steps, ends of
        /// turns, an ability whose effect has its own line). Written with arrows and colons, so
        /// names stay in the nominative until the game's texts come over.
        public static string Line(BattleRecord r, EventJson e, StepJson step = null)
        {
            string u = Name(r, e.unit), t = Name(r, e.target), a = AbilityName(r, e.ability);
            string n = e.amount.ToString("0.#", CultureInfo.InvariantCulture);
            string dmg = e.amount > 0 ? "−" + n : "0";
            switch (e.type)
            {
                case "moved": case "ended": return null;
                case "used":
                    if (step != null && Array.Exists(step.events, x => x != e && x.unit == e.unit && Array.IndexOf(Effects, x.type) >= 0))
                        return null;
                    return e.target >= 0 && e.target != e.unit ? $"{u} → {t}: {a}" : $"{u}: {a}";
                case "level": return e.amount > 0 ? $"{u}: рівень удару {n}" : $"{u}: розгін згас";
                case "cooling": return $"{u}: {a} відновлюється";
                case "wary": return $"{u}: більше не підставить спину";
                case "hit": return $"{u} → {t}: {a}, {dmg}";
                case "opportunity": return $"{u} → {t}: навздогін, {a}, {dmg}";
                case "blocked": return $"{u}: щит тримає {n}";
                case "broken": return $"{u}: щит пробито";
                case "stance": return $"{u}: {Stance(e.note)}";
                case "guarded": return $"{u}: захист";
                case "winded": return $"{u}: видихся після удару";
                case "dashed": return $"{u}: ривок";
                case "turned": return $"{u} обертається → {t}";
                case "unmoved": return $"{u} не зважає → {t}";
                case "held": return $"{u} слухає → {t}";
                case "sat": return $"{u}: сидить і слухає";
                case "woke": return $"{u}: підводиться";
                case "rallied": return $"{t} → {u}: +{n} до ініціативи";
                case "cast": return e.target >= 0 ? $"{u}: готує «{a}» (впаде після ходу: {t})" : $"{u}: готує «{a}»";
                case "landed": return $"{u}: «{a}» падає";
                case "interrupted": return $"{u}: закляття збито";
                case "calmed": return $"{u} → {t}: {AbilityName(r, "calm")}";
                case "shaken": return $"{u}: дух −{n} ({ShakenWhy(e.note)}: {t})";
                case "died": return $"{u} гине";
                case "yielded": return $"{u} здається";
                default: return string.IsNullOrEmpty(e.note) ? $"{e.type}: {u}" : $"{e.type}: {u} {e.note}";
            }
        }

        static string ShakenWhy(string note) => note switch
        {
            "alone" => "лишився сам",
            "both" => "упав поруч, лишився сам",
            _ => "упав поруч",
        };

        public static string Winner(int side) => side switch
        {
            0 => "перемога героїв",
            1 => "перемога ворогів",
            _ => "бій триває",
        };
    }
}
