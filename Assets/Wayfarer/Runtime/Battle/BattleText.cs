using System;
using System.Globalization;

namespace Wayfarer.Battle
{
    /// Battle events as lines for the log on screen, in the game's language (Lang; the phrases are
    /// in Resources/Lang/ui.json). A placeholder until the game's texts (game/text.py) come over properly.
    public static class BattleText
    {
        public static string Name(BattleRecord r, int id)
        {
            var u = r.Unit(id);
            return u == null ? $"#{id}" : Lang.Pick(u.label, u.labelEn, u.labelRu);
        }

        public static string AbilityName(BattleRecord r, string name)
        {
            var a = r.Ability(name);
            return a == null ? name : Lang.Pick(a.uk, a.en, a.ru);
        }

        public static string Stance(string s) => s switch
        {
            "defense" => Lang.T("stance.defense"),
            "attack" => Lang.T("stance.attack"),
            _ => Lang.T("stance.none"),
        };

        // Events after a "used" that already tell what the ability did: then "used" says nothing.
        static readonly string[] Effects =
            { "hit", "cast", "calmed", "stance", "level", "guarded", "held", "turned", "unmoved", "rallied", "dashed" };

        /// A line for the log, or null for what the picture shows well enough (steps, ends of
        /// turns, an ability whose effect has its own line). Written with arrows and colons, so
        /// names stay in the nominative until the game's texts come over.
        /// In the phrases: {0} who acts, {1} on whom, {2} the ability, {3} the number, {4} why.
        public static string Line(BattleRecord r, EventJson e, StepJson step = null)
        {
            string u = Name(r, e.unit), t = Name(r, e.target), a = AbilityName(r, e.ability);
            string n = e.amount.ToString("0.#", CultureInfo.InvariantCulture);
            string dmg = e.amount > 0 ? "−" + n : "0";
            string L(string key, string why = "") => Lang.T(key, u, t, a, n, why);
            switch (e.type)
            {
                case "moved": case "ended": return null;
                case "used":
                    if (step != null && Array.Exists(step.events, x => x != e && x.unit == e.unit && Array.IndexOf(Effects, x.type) >= 0))
                        return null;
                    return e.target >= 0 && e.target != e.unit ? $"{u} → {t}: {a}" : $"{u}: {a}";
                case "level": return L(e.amount > 0 ? "log.level" : "log.levelGone");
                case "cooling": return L("log.cooling");
                case "wary": return L("log.wary");
                case "hit": return $"{u} → {t}: {a}, {dmg}";
                case "opportunity": return Lang.T("log.opportunity", u, t, a, dmg);
                case "blocked": return L("log.blocked");
                case "broken": return L("log.broken");
                case "stance": return $"{u}: {Stance(e.note)}";
                case "guarded": return L("log.guarded");
                case "winded": return L("log.winded");
                case "dashed": return L("log.dashed");
                case "turned": return L("log.turned");
                case "unmoved": return L("log.unmoved");
                case "held": return L("log.held");
                case "sat": return L("log.sat");
                case "woke": return L("log.woke");
                case "rallied": return L("log.rallied");
                case "cast": return L(e.target >= 0 ? "log.castTied" : "log.cast");
                case "landed": return L("log.landed");
                case "interrupted": return L("log.interrupted");
                case "calmed": return $"{u} → {t}: {AbilityName(r, "calm")}";
                case "shaken": return L("log.shaken", ShakenWhy(e.note));
                case "died": return L("log.died");
                case "yielded": return L("log.yielded");
                default: return string.IsNullOrEmpty(e.note) ? $"{e.type}: {u}" : $"{e.type}: {u} {e.note}";
            }
        }

        static string ShakenWhy(string note) => note switch
        {
            "alone" => Lang.T("shaken.alone"),
            "both" => Lang.T("shaken.both"),
            _ => Lang.T("shaken.fell"),
        };

        public static string Winner(int side) => side switch
        {
            0 => Lang.T("winner.heroes"),
            1 => Lang.T("winner.foes"),
            _ => Lang.T("winner.none"),
        };
    }
}
