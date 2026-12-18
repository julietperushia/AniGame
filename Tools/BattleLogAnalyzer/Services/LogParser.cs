using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using BattleLogAnalyzer.Models;

namespace BattleLogAnalyzer.Services;

/// <summary>A battle read from a log file, in one shape whether it came from the DATA block or from the text only.</summary>
public class BattleRecord
{
    public string Result = "";
    public string? Headline, Mode, SavedAt, Game;
    public int Rounds;
    public bool HasData;
    /// <summary>Log v2+: events carry the talent that made them.</summary>
    public bool HasSources;
    public BattleData? Data;
    public SideInfo You = new() { Key = "player" };
    public SideInfo Enemy = new() { Key = "enemy" };
    public List<Ev> Events = new();
    public List<string> Lines = new();
    public List<string> Warnings = new();
    public Dictionary<string, double> Rules = new();

    public SideInfo Side(string? key) => key == "player" ? You : Enemy;
}

public class SideInfo
{
    public string Key = "";
    public string Name = "";
    public bool Team;
    public string? Rarity;
    public List<string> Elements = new();
    public Dictionary<string, double> Start = new();
    public Dictionary<string, double> End = new();
    public int MaxHp;
    public int EndHp = -1;
    public List<CardReport> Cards = new();
    public List<TalentData> Talents = new();
    /// <summary>Every name the log uses for this side (the card, the team, its members).</summary>
    public HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>One battle event (from the DATA block, or read back from a text line).</summary>
public class Ev
{
    public int Round;
    public string Type = "";
    public string? Actor, Target, Member, Kind, Skill, Tag, Text, Source;
    public int Amount;
    public bool Crit, Miss;
    public double? Element;
    public int[]? Hp, Shield, Mana;
    public int? Moon, Balance;
    public int[]? Notes;
}

/// <summary>Reads AniGame battle log files (the game's SAVE BATTLE LOG).</summary>
public static class LogParser
{
    public const string DataStart = "=== ANIGAME BATTLE DATA";
    public const string DataEnd = "=== END OF BATTLE DATA ===";

    static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString };

    static readonly Regex CardLine = new(@"^(?<name>.+?) \((?<rarity>[^,()]+), (?<el>[^)]+)\) HP (?<hp>\d+) ATK (?<atk>\d+) DEF (?<def>\d+) SPD (?<spd>\d+)(?: - (?<talents>.*))?$", RegexOptions.Compiled);
    static readonly Regex TeamLine = new(@"^(?<name>.+?) \(HP (?<hp>\d+)", RegexOptions.Compiled);
    static readonly Regex RoundLine = new(@"^- Round (?<n>\d+) -$", RegexOptions.Compiled);
    static readonly Regex DamageLine = new(@"^(?<who>.+?) took (?<n>\d+) (?<kind>critical |true |burn |poison |reflected |recoil |bleed |skill )?damage$", RegexOptions.Compiled);
    static readonly Regex HealLine = new(@"^(?<who>.+?) healed (?<n>\d+) HP$", RegexOptions.Compiled);
    static readonly Regex AttackLine = new(@"^(?<who>.+?) attacks(?<rest>.*)$", RegexOptions.Compiled);
    static readonly Regex EvadeLine = new(@"^(?<who>.+?) evaded the attack!$", RegexOptions.Compiled);
    static readonly Regex MissLine = new(@"^(?<who>.+?) is blinded and misses!$", RegexOptions.Compiled);
    static readonly Regex SkillLine = new(@"^(?<who>.+?) uses (?<skill>.+?)!(?: \(\d+ mana\))?$", RegexOptions.Compiled);
    static readonly Regex SkipLine = new(@"^(?<who>.+?) is (?<why>.+?) and skips the turn!$", RegexOptions.Compiled);
    static readonly Regex TalentLine = new(@"^\[(?<talent>[^\]]+)\]", RegexOptions.Compiled);
    static readonly Regex TagPrefix = new(@"^\[[^\]]+\]\s*", RegexOptions.Compiled);
    static readonly Regex ElementTag = new(@"\(x(?<m>[0-9.]+)\)", RegexOptions.Compiled);

    public static BattleRecord Parse(string text)
    {
        var rec = new BattleRecord();
        if (string.IsNullOrWhiteSpace(text)) { rec.Warnings.Add("The file is empty."); return rec; }
        var all = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        // ---- the DATA block (exact data), if present
        int ds = Array.FindIndex(all, l => l.StartsWith(DataStart, StringComparison.Ordinal));
        int de = ds >= 0 ? Array.FindIndex(all, ds + 1, l => l.StartsWith(DataEnd, StringComparison.Ordinal)) : -1;
        if (ds >= 0)
        {
            string json = string.Join("\n", all.Skip(ds + 1).Take((de > ds ? de : all.Length) - ds - 1));
            try
            {
                rec.Data = JsonSerializer.Deserialize<BattleData>(json, JsonOptions);
                rec.HasData = rec.Data != null && rec.Data.Sides.Count >= 2;
            }
            catch (JsonException ex) { rec.Warnings.Add($"The data block could not be read ({ex.Message}); using the text only."); }
        }

        // ---- the text: header, then the log lines between the dashed separators
        int i = 0;
        if (all.Length > 0 && all[0].StartsWith("AniGame", StringComparison.OrdinalIgnoreCase))
        {
            var m = Regex.Match(all[0], @" - (?<d>\d{4}-\d{2}-\d{2} \d{2}:\d{2})");
            if (m.Success) rec.SavedAt = m.Groups["d"].Value;
            i = 1;
        }
        if (i < all.Length && !all[i].StartsWith("You", StringComparison.Ordinal) && !all[i].StartsWith("---", StringComparison.Ordinal))
        {
            rec.Headline = all[i].Trim();
            var last = rec.Headline.Split(" - ").Last().Trim().ToUpperInvariant();
            if (last is "VICTORY" or "DEFEAT" or "DRAW") rec.Result = last;
            i++;
        }
        SideInfo? current = null;
        for (; i < all.Length; i++)
        {
            string l = all[i];
            if (l.StartsWith("---", StringComparison.Ordinal)) { i++; break; }
            if (l.StartsWith("You:", StringComparison.Ordinal)) { current = rec.You; ReadCard(rec.You, l.Substring(4).Trim(), true); }
            else if (l.StartsWith("Enemy:", StringComparison.Ordinal)) { current = rec.Enemy; ReadCard(rec.Enemy, l.Substring(6).Trim(), true); }
            else if (l.StartsWith("Your team:", StringComparison.Ordinal)) { current = rec.You; ReadTeam(rec.You, l.Substring(10).Trim()); }
            else if (l.StartsWith("Enemy team:", StringComparison.Ordinal)) { current = rec.Enemy; ReadTeam(rec.Enemy, l.Substring(11).Trim()); }
            else if (l.TrimStart().StartsWith("- ", StringComparison.Ordinal) && current != null) ReadCard(current, l.TrimStart().Substring(2).Trim(), false);
        }
        for (; i < all.Length; i++)
        {
            string l = all[i];
            if (l.StartsWith("---", StringComparison.Ordinal) || l.StartsWith(DataStart, StringComparison.Ordinal)) break;
            if (l.Length > 0) rec.Lines.Add(l);
        }

        if (rec.HasData) FromData(rec);
        else
        {
            FromText(rec);
            rec.Warnings.Add("This log has no data block (saved before 17 Dec 2026): the analysis reads the text only, so talent numbers can't be compared and some numbers are estimates.");
        }
        if (rec.Result.Length == 0) rec.Result = "UNKNOWN";
        return rec;
    }

    static void ReadCard(SideInfo side, string text, bool main)
    {
        var m = CardLine.Match(text);
        if (!m.Success) { if (main) side.Name = text; return; }
        string name = m.Groups["name"].Value.Trim();
        var talents = m.Groups["talents"].Success ? m.Groups["talents"].Value.Split(" + ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList() : new List<string>();
        var card = new CardReport
        {
            Name = name, Rarity = m.Groups["rarity"].Value, Element = m.Groups["el"].Value, Talents = talents,
            Stats = new() { ["hp"] = Int(m.Groups["hp"].Value), ["atk"] = Int(m.Groups["atk"].Value), ["def"] = Int(m.Groups["def"].Value), ["spd"] = Int(m.Groups["spd"].Value) },
        };
        side.Names.Add(name);
        if (main)
        {
            side.Name = name;
            side.Rarity = card.Rarity;
            side.Elements.Add(card.Element!);
            side.MaxHp = card.Stats["hp"];
            foreach (var kv in card.Stats) side.Start[kv.Key == "hp" ? "maxHp" : kv.Key] = kv.Value;
            foreach (var t in talents) side.Talents.Add(new TalentData { Name = t });
        }
        else
        {
            side.Cards.Add(card);
            side.Elements.Add(card.Element!);
            foreach (var t in talents) if (side.Talents.All(x => x.Name != t)) side.Talents.Add(new TalentData { Name = t, Owner = name });
        }
    }

    static void ReadTeam(SideInfo side, string text)
    {
        side.Team = true;
        var m = TeamLine.Match(text);
        side.Name = m.Success ? m.Groups["name"].Value.Trim() : text;
        if (m.Success) side.MaxHp = Int(m.Groups["hp"].Value);
        side.Names.Add(side.Name);
    }

    static int Int(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;

    // ------------------------------------------------------------------ from the DATA block

    static void FromData(BattleRecord rec)
    {
        var d = rec.Data!;
        rec.Mode = d.Mode;
        rec.Game = d.Game;
        rec.Rounds = d.Rounds;
        if (!string.IsNullOrEmpty(d.SavedAt)) rec.SavedAt = d.SavedAt.Replace('T', ' ');
        if (!string.IsNullOrEmpty(d.Result)) rec.Result = d.Result.ToUpperInvariant();
        rec.Rules = d.Rules ?? new();
        foreach (var s in d.Sides)
        {
            var side = s.Side == "player" ? rec.You : rec.Enemy;
            side.Name = s.Name ?? side.Name;
            side.Team = s.Team;
            side.Rarity = s.Rarity;
            side.Start = s.Start ?? new();
            side.End = s.End ?? new();
            side.MaxHp = (int)(side.Start.TryGetValue("maxHp", out var mh) ? mh : side.MaxHp);
            if (side.End.TryGetValue("hp", out var hp)) side.EndHp = (int)hp;
            side.Talents = s.Talents;
            side.Names.Add(side.Name);
            side.Elements.Clear();
            if (s.Cards != null && s.Cards.Count > 0)
            {
                side.Cards = s.Cards.Select(c => new CardReport
                {
                    Name = c.Name ?? "", Rarity = c.Rarity, Element = c.Element, Talents = c.Talents,
                    Stats = new() { ["hp"] = c.Hp, ["atk"] = c.Atk, ["def"] = c.Def, ["spd"] = c.Spd, ["crit"] = c.CritRate, ["critDamage"] = c.CritDamage, ["evasion"] = c.Evasion },
                }).ToList();
                foreach (var c in side.Cards) { side.Names.Add(c.Name); if (c.Element != null) side.Elements.Add(c.Element); }
            }
            else if (s.Element != null) side.Elements.Add(s.Element);
        }
        foreach (var e in d.Events)
            rec.Events.Add(new Ev
            {
                Round = e.Round, Type = e.Type ?? "", Actor = e.Actor, Target = e.Target, Member = e.Member, Amount = e.Amount, Kind = e.Kind,
                Crit = e.Crit, Miss = e.Miss, Skill = e.Skill, Tag = e.Tag, Text = e.Text, Element = e.Element, Hp = e.Hp,
                Moon = e.Moon, Balance = e.Balance, Notes = e.Notes, Source = e.Source, Shield = e.Shield, Mana = e.Mana,
            });
        if (rec.Rounds == 0 && rec.Events.Count > 0) rec.Rounds = rec.Events.Max(e => e.Round);
        rec.HasSources = rec.Events.Any(e => e.Source != null);
    }

    // ------------------------------------------------------------------ from the text only (older logs)

    static void FromText(BattleRecord rec)
    {
        int round = 0;
        string? Who(string name)
        {
            bool p = rec.You.Names.Contains(name), q = rec.Enemy.Names.Contains(name);
            if (p && !q) return "player";
            if (q && !p) return "enemy";
            return null;
        }
        string? Other(string? s) => s == "player" ? "enemy" : s == "enemy" ? "player" : null;
        bool ambiguous = rec.You.Names.Overlaps(rec.Enemy.Names);
        if (ambiguous) rec.Warnings.Add("Both sides have the same name, so the text can't always tell them apart (save the log again from the game to get the data block).");

        foreach (var line in rec.Lines)
        {
            Match m;
            string body = TagPrefix.Replace(line, ""); // "[Talent] X healed 50 HP" reads like "X healed 50 HP"
            if ((m = RoundLine.Match(line)).Success) { round = Int(m.Groups["n"].Value); rec.Events.Add(new Ev { Round = round, Type = "RoundStart", Text = line }); continue; }
            if ((m = DamageLine.Match(body)).Success)
            {
                string kind = m.Groups["kind"].Value.Trim() switch
                {
                    "critical" => "Critical", "true" => "True", "burn" => "Burn", "poison" => "Poison", "reflected" => "Reflect",
                    "recoil" => "Recoil", "bleed" => "Bleed", "skill" => "Skill", _ => "Normal",
                };
                rec.Events.Add(new Ev { Round = round, Type = "Damage", Target = Who(m.Groups["who"].Value), Amount = Int(m.Groups["n"].Value), Kind = kind, Crit = kind == "Critical", Text = line });
                continue;
            }
            if ((m = HealLine.Match(body)).Success) { rec.Events.Add(new Ev { Round = round, Type = "Heal", Target = Who(m.Groups["who"].Value), Amount = Int(m.Groups["n"].Value), Text = line }); continue; }
            if ((m = EvadeLine.Match(line)).Success) { var def = Who(m.Groups["who"].Value); rec.Events.Add(new Ev { Round = round, Type = "Evaded", Target = def, Actor = Other(def), Text = line }); continue; }
            if ((m = MissLine.Match(line)).Success) { var atk = Who(m.Groups["who"].Value); rec.Events.Add(new Ev { Round = round, Type = "Evaded", Actor = atk, Target = Other(atk), Miss = true, Text = line }); continue; }
            if ((m = SkipLine.Match(line)).Success) { rec.Events.Add(new Ev { Round = round, Type = "TurnSkipped", Actor = Who(m.Groups["who"].Value), Text = line }); continue; }
            if ((m = SkillLine.Match(line)).Success && !line.StartsWith("[", StringComparison.Ordinal))
            {
                rec.Events.Add(new Ev { Round = round, Type = "SkillActivated", Actor = Who(m.Groups["who"].Value), Skill = m.Groups["skill"].Value.Trim(), Text = line });
                continue;
            }
            if ((m = AttackLine.Match(line)).Success && !line.StartsWith("[", StringComparison.Ordinal))
            {
                string rest = m.Groups["rest"].Value;
                double? el = null;
                var em = ElementTag.Match(rest);
                if (em.Success && double.TryParse(em.Groups["m"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) el = v;
                else if (rest.Contains("super effective", StringComparison.OrdinalIgnoreCase)) el = 1.25;
                else if (rest.Contains("not very effective", StringComparison.OrdinalIgnoreCase)) el = 0.75;
                var who = Who(m.Groups["who"].Value);
                rec.Events.Add(new Ev { Round = round, Type = "NormalAttack", Actor = who, Target = Other(who), Crit = rest.Contains("CRITICAL"), Element = el, Text = line });
                continue;
            }
            rec.Events.Add(new Ev { Round = round, Type = TalentLine.IsMatch(line) ? "Status" : "Info", Text = line });
        }
        rec.Rounds = round;

        // damage events: who dealt it is the other side (the text doesn't say)
        foreach (var e in rec.Events.Where(e => e.Type == "Damage")) e.Actor ??= Other(e.Target);

        // HP snapshots estimated from damage and healing
        int ph = rec.You.MaxHp, eh = rec.Enemy.MaxHp;
        foreach (var e in rec.Events)
        {
            if (e.Type == "Damage") { if (e.Target == "player") ph = Math.Max(0, ph - e.Amount); else if (e.Target == "enemy") eh = Math.Max(0, eh - e.Amount); }
            else if (e.Type == "Heal") { if (e.Target == "player") ph = Math.Min(rec.You.MaxHp, ph + e.Amount); else if (e.Target == "enemy") eh = Math.Min(rec.Enemy.MaxHp, eh + e.Amount); }
            e.Hp = new[] { ph, rec.You.MaxHp, eh, rec.Enemy.MaxHp };
        }
        rec.You.EndHp = ph;
        rec.Enemy.EndHp = eh;
    }
}
