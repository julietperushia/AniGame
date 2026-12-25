// AniGame Battle Simulator (Dec 2026): sets the game's battle code up outside Unity (talents and rules from the project's
// .asset numbers) and builds fighters from plain numbers, for the Battle Log Analyzer's simulator.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;

namespace AniGameSim
{
    /// <summary>One card of a fighter: its stats as saved in a battle log, and its talents.</summary>
    public class SimCard
    {
        public string name = "Card";
        public CardRarity rarity = CardRarity.God;
        public CardElement element = CardElement.Neutral;
        public int hp, atk, def, spd, critRate = 5, critDamage = 135, evasion = 5, maxMana = 100, actionsPerRound = 1, lifesteal;
        /// <summary>Crit chance when the battle began, if not <see cref="critRate"/> (Head Hunter adds to it; -1 = the same).</summary>
        public int critNow = -1;
        public List<Talent> talents = new List<Talent>();
    }

    public static class SimWorld
    {
        /// <summary>The game's battle code keeps static state (the running battle, its random numbers): one simulation at a time.</summary>
        public static readonly object Gate = new object();

        static readonly Assembly Game = typeof(Talent).Assembly;

        /// <summary>The talent class of that name in the game code (null: unknown).</summary>
        public static Type TalentClass(string className)
        {
            if (string.IsNullOrEmpty(className)) return null;
            var t = Game.GetType(className, false, true);
            return t != null && typeof(Talent).IsAssignableFrom(t) && !t.IsAbstract ? t : null;
        }

        /// <summary>A talent object with the given numbers (asset text values, or numbers from a saved log). Null: unknown class.</summary>
        public static Talent MakeTalent(string className, string displayName, IDictionary<string, string> fields)
        {
            var type = TalentClass(className);
            if (type == null) return null;
            var t = (Talent)ScriptableObject.CreateInstance(type);
            t.name = displayName ?? className;
            if (fields != null) SetFields(t, fields);
            if (!string.IsNullOrEmpty(displayName)) t.talentName = displayName;
            return t;
        }

        /// <summary>Copies "name: value" pairs (Unity YAML text or log numbers) onto an object's public fields of simple types.</summary>
        public static void SetFields(object o, IDictionary<string, string> fields)
        {
            if (o == null || fields == null) return;
            foreach (var kv in fields)
            {
                var f = o.GetType().GetField(kv.Key, BindingFlags.Public | BindingFlags.Instance);
                if (f == null || f.IsInitOnly || kv.Value == null) continue;
                string v = kv.Value.Trim().Trim('\'', '"');
                try
                {
                    var ft = f.FieldType;
                    if (ft == typeof(int)) { if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) f.SetValue(o, (int)Math.Round(d)); }
                    else if (ft == typeof(float)) { if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)) f.SetValue(o, x); }
                    else if (ft == typeof(double)) { if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)) f.SetValue(o, x); }
                    else if (ft == typeof(bool)) f.SetValue(o, v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                    else if (ft == typeof(string)) f.SetValue(o, v);
                    else if (ft.IsEnum)
                    {
                        if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) f.SetValue(o, Enum.ToObject(ft, n));
                        else if (Enum.TryParse(ft, v, true, out var e)) f.SetValue(o, e);
                    }
                }
                catch (Exception) { /* a value that doesn't fit keeps the default */ }
            }
        }

        static readonly BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        /// <summary>Puts the talents and the GameBalance rules in place (CardDatabase.Instance, GameBalance.Current).</summary>
        public static void Install(IList<Talent> talents, IDictionary<string, string> balance, string gameVersion = null)
        {
            Application.version = gameVersion ?? "";
            var db = ScriptableObject.CreateInstance<CardDatabase>();
            db.name = "CardDatabase";
            db.talents = new List<Talent>(talents);
            var gb = ScriptableObject.CreateInstance<GameBalance>();
            gb.name = "GameBalance";
            SetFields(gb, balance);
            Resources.Loader = (path, type) => path == "CardDatabase" ? db : path == "GameBalance" ? gb : null;
            typeof(CardDatabase).GetField("instance", Static)?.SetValue(null, db);
            typeof(GameBalance).GetField("current", Static)?.SetValue(null, gb);
            ResetCaches();
        }

        /// <summary>Swaps in other GameBalance rules (today's, with these values on top: a saved battle's) until the next call.</summary>
        public static void UseBalance(IDictionary<string, string> baseValues, IDictionary<string, string> overrides)
        {
            var gb = ScriptableObject.CreateInstance<GameBalance>();
            gb.name = "GameBalance";
            SetFields(gb, baseValues);
            if (overrides != null) SetFields(gb, overrides);
            var db = typeof(CardDatabase).GetField("instance", Static)?.GetValue(null);
            Resources.Loader = (path, type) => path == "CardDatabase" ? db as UnityEngine.Object : path == "GameBalance" ? gb : null;
            typeof(GameBalance).GetField("current", Static)?.SetValue(null, gb);
        }

        /// <summary>Replaces CardDatabase.talents (the pool random draws pick from) with these talents, in this order.</summary>
        public static void SetDatabaseTalents(IList<Talent> talents)
        {
            if (typeof(CardDatabase).GetField("instance", Static)?.GetValue(null) is CardDatabase db) db.talents = new List<Talent>(talents);
        }

        /// <summary>Forgets the talent copies the battle code keeps between battles (3v3 duplicates, default pieces).</summary>
        public static void ResetCaches()
        {
            (typeof(CardRuntime).GetField("duplicates", Static)?.GetValue(null) as System.Collections.IDictionary)?.Clear();
            var board = Game.GetType("ChessBoard");
            (board?.GetField("defaults", Static)?.GetValue(null) as System.Collections.IDictionary)?.Clear();
        }

        /// <summary>A 1v1 fighter with exactly these stats and talents (stats as saved in a log: HP already multiplied).</summary>
        public static CardRuntime Solo(SimCard c)
        {
            var inst = new CardInstance { uid = 1, rarity = c.rarity, build = new BuildData { element = c.element } };
            var rt = CardRuntime.ForBuild(inst, inst.build);
            rt.talents.Clear();
            rt.talent = null;
            rt.nameOverride = c.name;
            rt.element = c.element;
            rt.baseMaxHealth = rt.maxHealth = rt.health = Math.Max(1, c.hp);
            rt.baseAttack = rt.attack = Math.Max(1, c.atk);
            rt.baseDefense = rt.defense = Math.Max(1, c.def);
            rt.baseSpeed = rt.speed = Math.Max(1, c.spd);
            rt.baseCrit = c.critRate;
            rt.critRate = c.critNow >= 0 ? c.critNow : c.critRate;
            rt.baseCritDamage = rt.critDamage = c.critDamage;
            rt.evasion = c.evasion;
            rt.maxMana = Math.Max(1, c.maxMana);
            rt.lifesteal = c.lifesteal;
            foreach (var t in c.talents) if (t != null) rt.AddTalent(t);
            if (rt.talents.Count > 0) rt.talent = rt.talents[0];
            return rt;
        }

        /// <summary>A 3v3 team (or a boss team of one) from its cards, like the game's team battles.</summary>
        public static CardRuntime Team(string name, IList<SimCard> cards)
        {
            var members = new List<TeamMember>();
            foreach (var c in cards)
            {
                var m = new TeamMember
                {
                    name = c.name, rarity = c.rarity, element = c.element, baseSpeed = Math.Max(1, c.spd), critRate = c.critRate,
                    critDamage = c.critDamage, evasion = c.evasion, hp = Math.Max(1, c.hp), atk = Math.Max(1, c.atk), def = Math.Max(1, c.def),
                    actionsPerRound = Math.Max(1, c.actionsPerRound),
                };
                foreach (var t in c.talents) if (t != null) m.talents.Add(t);
                members.Add(m);
            }
            return CardRuntime.ForTeam(name, members);
        }

        /// <summary>The rarity of a name ("God", "Mythic"...), or God.</summary>
        public static CardRarity Rarity(string name)
        {
            foreach (CardRarity r in Enum.GetValues(typeof(CardRarity)))
                if (string.Equals(CardStats.RarityName(r), name, StringComparison.OrdinalIgnoreCase) || string.Equals(r.ToString(), name, StringComparison.OrdinalIgnoreCase)) return r;
            return CardRarity.God;
        }

        /// <summary>The element of a name ("Fire", "Non-Neutral"...), or Neutral.</summary>
        public static CardElement Element(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return CardElement.Neutral;
            string n = name.Trim();
            foreach (CardElement e in Enum.GetValues(typeof(CardElement)))
                if (string.Equals(ElementSystem.DisplayName(e), n, StringComparison.OrdinalIgnoreCase) || string.Equals(e.ToString(), n.Replace("-", ""), StringComparison.OrdinalIgnoreCase)) return e;
            return CardElement.Neutral;
        }

        /// <summary>The most talents a card of that rarity has (God: an active and a passive).</summary>
        public static int TalentSlots(CardRarity r) => GameRules.Tier(r) >= GameRules.MaxTier ? 2 : 1;

        /// <summary>Talents that add other talents during a battle (Gamble draws some, Mimic copies the enemy's passive).</summary>
        public static bool AddsTalents(string className) => className == "Gamble" || className == "Mimic";

        /// <summary>A saved battle log of one simulated battle (the analyzer can open it like any other).</summary>
        public static string LogOf(BattleEngine e, string mode, string headline)
        {
            var lines = new List<string>();
            foreach (var ev in e.Events) if (!string.IsNullOrEmpty(ev.text)) lines.Add(ev.text);
            string result = e.State == BattleState.PlayerWon ? "VICTORY" : e.State == BattleState.EnemyWon ? "DEFEAT" : "DRAW";
            return BattleLogFile.Build(mode, $"{headline} - {result}", result, 0, 0, lines, e, e.Player, e.Enemy);
        }
    }
}
