using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Saved battle logs (Dec 2026): the readable log (header + every line of the battle log) followed by a DATA block in JSON
/// with everything the Battle Log Analyzer (Tools/BattleLogAnalyzer) needs: the game rules, both sides' cards and stats,
/// every talent with its series, group, power, description and EVERY number on its asset at the time of the battle (so the
/// analyzer can tell what was nerfed or buffed since), and every battle event with the HP / shield / mana snapshots.
/// Used by the 1v1 and 3v3 battle screens (SAVE BATTLE LOG) and the dev bridge (battlelog).
/// </summary>
public static class BattleLogFile
{
    public const string DataStart = "=== ANIGAME BATTLE DATA v1 (read by the Battle Log Analyzer; do not edit) ===";
    public const string DataEnd = "=== END OF BATTLE DATA ===";

    /// <param name="mode">"campaign 1v1", "npc 1v1", "hidden 3v3", "boss", "npc 3v3", "test"...</param>
    /// <param name="headline">Second line of the file, e.g. "LOC 12 - Floor 3 - DEFEAT".</param>
    public static string Build(string mode, string headline, string result, int location, int floor, IList<string> lines,
                               BattleEngine engine, CardRuntime player, CardRuntime enemy)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"AniGame battle log - {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine(headline);
        AppendSide(sb, player, "You:  ", "Your team");
        AppendSide(sb, enemy, "Enemy:", "Enemy team");
        sb.AppendLine(new string('-', 60));
        if (lines != null) foreach (var line in lines) sb.AppendLine(Strip(line));
        sb.AppendLine(new string('-', 60));
        sb.AppendLine(DataStart);
        sb.AppendLine(Json.Write(Data(mode, result, location, floor, engine, player, enemy)));
        sb.AppendLine(DataEnd);
        return sb.ToString();
    }

    public static string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "");

    /// <summary>One header line per card: "Name (Rarity, Element) HP .. ATK .. DEF .. SPD .. - Talent + Talent".</summary>
    public static string Describe(CardRuntime rt)
    {
        if (rt == null) return "?";
        var names = new List<string>();
        foreach (var t in rt.talents) if (t != null) names.Add(t.DisplayName);
        return $"{rt.DisplayName} ({CardStats.RarityName(rt.rarity)}, {ElementSystem.DisplayName(rt.element)}) HP {rt.baseMaxHealth} ATK {rt.baseAttack} DEF {rt.baseDefense} SPD {rt.baseSpeed} - {string.Join(" + ", names)}";
    }

    static void AppendSide(StringBuilder sb, CardRuntime rt, string soloLabel, string teamLabel)
    {
        if (rt == null) { sb.AppendLine($"{soloLabel} ?"); return; }
        if (!rt.IsTeam) { sb.AppendLine($"{soloLabel} {Describe(rt)}"); return; }
        sb.AppendLine($"{teamLabel}: {rt.DisplayName} (HP {rt.baseMaxHealth}, average ATK {rt.baseAttack} DEF {rt.baseDefense})");
        foreach (var m in rt.members)
            sb.AppendLine($"  - {m.name} ({CardStats.RarityName(m.rarity)}, {ElementSystem.DisplayName(m.element)}) HP {m.hp} ATK {m.atk} DEF {m.def} SPD {m.baseSpeed} - {m.TalentNames}");
    }

    // ------------------------------------------------------------------ data block

    static Dictionary<string, object> Data(string mode, string result, int location, int floor, BattleEngine e, CardRuntime player, CardRuntime enemy)
    {
        var d = new Dictionary<string, object>
        {
            ["format"] = "anigame-battle-log",
            ["version"] = 3, // 2 (17 Dec 2026): events carry "src" (the talent), talents carry "better"; 3 (25 Dec 2026): seed, start talents, element, evasion, buffs, boss actions
            ["savedAt"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            ["game"] = Application.version,
            ["mode"] = mode,
            ["result"] = result,
            ["location"] = location,
            ["floor"] = floor,
            ["rounds"] = e != null ? e.Round : 0,
            ["state"] = e != null ? e.State.ToString() : "",
            ["seed"] = e != null ? e.Seed : 0,                     // v3: the same seed and numbers replay this battle exactly
            ["campaignFloor"] = e != null && e.CampaignFloor,
            ["rules"] = new Dictionary<string, object>
            {
                ["hpMultiplier"] = GameRules.HpMultiplier,
                ["maxRounds"] = GameRules.MaxRounds,
                ["enrageStartRound"] = GameRules.EnrageStartRound,
                ["enragePercent"] = GameRules.EnragePercent,
                ["healingFatigueAfterRound"] = GameRules.HealingFatigueAfterRound,
                ["healingFatiguePerRound"] = GameRules.HealingFatiguePerRound,
                ["teamAttackScale"] = GameRules.TeamAttackScale,
                ["teamSkillScale"] = GameRules.TeamSkillScale,
            },
            ["balance"] = Fields(GameBalance.Current, null),
            ["sides"] = new List<object> { Side(player, "player"), Side(enemy, "enemy") },
            ["events"] = Events(e),
        };
        return d;
    }

    static Dictionary<string, object> Side(CardRuntime rt, string side)
    {
        var s = new Dictionary<string, object> { ["side"] = side };
        if (rt == null) return s;
        s["name"] = rt.DisplayName;
        s["team"] = rt.IsTeam;
        s["rarity"] = CardStats.RarityName(rt.rarity);
        s["tier"] = rt.Tier;
        s["element"] = ElementSystem.DisplayName(rt.element);
        if (rt.startElement.HasValue) s["startElement"] = ElementSystem.DisplayName(rt.startElement.Value); // v3: before Prism Shift / Sun's Grace...
        s["start"] = new Dictionary<string, object>
        {
            ["maxHp"] = rt.baseMaxHealth, ["atk"] = rt.baseAttack, ["def"] = rt.baseDefense, ["spd"] = rt.baseSpeed,
            ["critRate"] = rt.baseCrit, ["critDamage"] = rt.baseCritDamage, ["maxMana"] = rt.maxMana,
            ["evasion"] = rt.startEvasion >= 0 ? rt.startEvasion : rt.evasion, ["lifesteal"] = rt.startLifesteal,
            ["critNow"] = rt.startCrit >= 0 ? rt.startCrit : rt.critRate, // v3: crit chance when the battle began (Head Hunter adds to baseCrit)
        };
        if (rt.startTalents != null) s["startTalents"] = new List<object>(rt.startTalents); // before Gamble / Mimic added any
        s["buffs"] = new Dictionary<string, object> { ["secondWind"] = Math.Round(rt.secondWindChance, 4), ["strongestHero"] = Math.Round(rt.strongestHeroChance, 4) };
        s["end"] = new Dictionary<string, object>
        {
            ["hp"] = rt.health, ["maxHp"] = rt.maxHealth, ["atk"] = rt.TotalAttack, ["def"] = rt.TotalDefense, ["spd"] = rt.TotalSpeed,
            ["critRate"] = rt.critRate, ["critDamage"] = rt.critDamage, ["evasion"] = rt.evasion, ["shield"] = rt.shield,
            ["notes"] = rt.notes, ["lifesteal"] = rt.TotalLifesteal,
        };
        if (rt.IsTeam)
        {
            var cards = new List<object>();
            foreach (var m in rt.members)
            {
                var names = new List<object>();
                foreach (var t in m.talents) if (t != null) names.Add(t.DisplayName);
                cards.Add(new Dictionary<string, object>
                {
                    ["name"] = m.name, ["rarity"] = CardStats.RarityName(m.rarity), ["element"] = ElementSystem.DisplayName(m.element),
                    ["hp"] = m.hp, ["atk"] = m.atk, ["def"] = m.def, ["spd"] = m.baseSpeed, ["critRate"] = m.critRate,
                    ["critDamage"] = m.critDamage, ["evasion"] = m.evasion, ["talents"] = names,
                    ["actionsPerRound"] = m.actionsPerRound,
                    ["startElement"] = ElementSystem.DisplayName(m.startElement ?? m.element),
                    ["startTalents"] = m.startTalents != null ? new List<object>(m.startTalents) : names,
                });
            }
            s["cards"] = cards;
        }
        var talents = new List<object>();
        foreach (var t in rt.talents)
        {
            if (t == null) continue;
            float power = rt.PowerOf(t);
            var owner = rt.OwnerOf(t);
            var td = new Dictionary<string, object>
            {
                ["name"] = t.DisplayName,
                ["className"] = t.GetType().Name,
                ["active"] = t.IsActive,
                ["series"] = Talent.SeriesName(t.Series),
                ["group"] = TalentCatalog.Name(t.Category),
                ["owner"] = owner != null ? owner.name : rt.DisplayName,
                ["power"] = Math.Round(power, 4),
                ["description"] = Talent.PlainText(t.DescriptionFor(power, rt.IsTeam)),
                ["fields"] = Fields(t, ExcludedTalentFields),
                ["better"] = Directions(t), // fields where a smaller number is better ("lower") or neither is ("tradeoff")
            };
            talents.Add(td);
        }
        s["talents"] = talents;
        return s;
    }

    /// <summary>The talent's [LowerIsBetter] / [TradeOff] fields (every other number: bigger is better).</summary>
    static Dictionary<string, object> Directions(Talent t)
    {
        var d = new Dictionary<string, object>();
        foreach (var f in t.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (f.IsDefined(typeof(LowerIsBetterAttribute), true)) d[f.Name] = "lower";
            else if (f.IsDefined(typeof(TradeOffAttribute), true)) d[f.Name] = "tradeoff";
        }
        return d;
    }

    static readonly HashSet<string> ExcludedTalentFields = new HashSet<string> { "talentName", "autoDescription", "description" };

    /// <summary>Every public number / flag / text field of an asset (talent numbers, GameBalance) by name.</summary>
    static Dictionary<string, object> Fields(object o, HashSet<string> skip)
    {
        var d = new Dictionary<string, object>();
        if (o == null) return d;
        foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (skip != null && skip.Contains(f.Name)) continue;
            var v = f.GetValue(o);
            if (v is float fl) d[f.Name] = Math.Round(fl, 5);
            else if (v is double db) d[f.Name] = Math.Round(db, 5);
            else if (v is int || v is bool || v is string || v is long) d[f.Name] = v;
            else if (v is Enum) d[f.Name] = v.ToString();
        }
        return d;
    }

    static List<object> Events(BattleEngine e)
    {
        var list = new List<object>();
        if (e == null) return list;
        string SideName(CardRuntime c) => c == null ? null : c == e.Player ? "player" : c == e.Enemy ? "enemy" : null;
        foreach (var ev in e.Events)
        {
            var d = new Dictionary<string, object>
            {
                ["r"] = ev.round,
                ["t"] = ev.type.ToString(),
                ["hp"] = new List<object> { ev.playerHp, ev.playerMaxHp, ev.enemyHp, ev.enemyMaxHp },
            };
            if (SideName(ev.actor) != null) d["a"] = SideName(ev.actor);
            if (SideName(ev.target) != null) d["g"] = SideName(ev.target);
            if (ev.member != null) d["m"] = ev.member.name;
            if (ev.amount != 0) d["n"] = ev.amount;
            if (ev.type == BattleEventType.Damage) d["k"] = ev.kind.ToString();
            if (ev.crit) d["c"] = true;
            if (ev.miss) d["miss"] = true;
            if (ev.skill != null) d["s"] = ev.skill.DisplayName;
            var src = ev.source ?? (ev.type == BattleEventType.SkillActivated ? ev.skill : null);
            if (src != null) d["src"] = src.DisplayName; // the talent that made this event (null = plain attack / rules)
            if (!string.IsNullOrEmpty(ev.tag)) d["tag"] = ev.tag;
            if (ev.elementMultiplier != 1f) d["el"] = Math.Round(ev.elementMultiplier, 3);
            if (ev.playerShield != 0 || ev.enemyShield != 0) d["sh"] = new List<object> { ev.playerShield, ev.enemyShield };
            d["mp"] = new List<object> { ev.playerMana, ev.playerMaxMana, ev.enemyMana, ev.enemyMaxMana };
            if (ev.moonStep >= 0) d["moon"] = ev.moonStep;
            if (ev.balanceOn) d["bal"] = ev.balance;
            if (ev.playerNotes != 0 || ev.enemyNotes != 0) d["notes"] = new List<object> { ev.playerNotes, ev.enemyNotes };
            if (!string.IsNullOrEmpty(ev.text)) d["x"] = Strip(ev.text);
            list.Add(d);
        }
        return list;
    }

    /// <summary>A small JSON writer (dictionaries, lists, strings, numbers, booleans).</summary>
    public static class Json
    {
        public static string Write(object o)
        {
            var sb = new StringBuilder();
            Value(sb, o);
            return sb.ToString();
        }

        static void Value(StringBuilder sb, object o)
        {
            switch (o)
            {
                case null: sb.Append("null"); break;
                case string s: Str(sb, s); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
                case float f: sb.Append(((double)f).ToString("0.#####", CultureInfo.InvariantCulture)); break;
                case double d: sb.Append(d.ToString("0.#####", CultureInfo.InvariantCulture)); break;
                case IDictionary<string, object> dict:
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Str(sb, kv.Key);
                        sb.Append(':');
                        Value(sb, kv.Value);
                    }
                    sb.Append('}');
                    break;
                }
                case IEnumerable list:
                {
                    sb.Append('[');
                    bool first = true;
                    foreach (var x in list)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Value(sb, x);
                    }
                    sb.Append(']');
                    break;
                }
                default: Str(sb, o.ToString()); break;
            }
        }

        static void Str(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
