using System.Globalization;
using System.Text.Json;
using BattleLogAnalyzer.Models;

namespace BattleLogAnalyzer.Services;

/// <summary>
/// Turns a battle log into "why did we win / lose": per-side numbers (damage by kind, healing, crits, dodges, skills,
/// skipped turns, element), an HP timeline with the turning point, the deciding factors ranked by weight, counter
/// suggestions, and what changed in the game data since the battle (talent numbers, rules).
/// All rules here are plain heuristics on the log: no game code is run.
/// </summary>
public class BattleAnalyzer
{
    readonly GameDataService data;
    readonly TalentMatrix matrix;
    public BattleAnalyzer(GameDataService data, TalentMatrix matrix) { this.data = data; this.matrix = matrix; }

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string F(double v) => v.ToString("#,0", Inv);
    static string Pc(double v) => v.ToString("0.#", Inv) + "%";

    // ================================================================== analyze one log

    public AnalysisResult Analyze(string text)
    {
        var rec = LogParser.Parse(text);
        var r = new AnalysisResult
        {
            Result = rec.Result, Headline = rec.Headline, Mode = rec.Mode, SavedAt = rec.SavedAt, GameVersion = rec.Game,
            Rounds = rec.Rounds, HasDataBlock = rec.HasData, Warnings = rec.Warnings,
        };
        if (rec.Events.Count == 0 && rec.Lines.Count == 0)
        {
            r.Verdict = "No battle found in this file. Save the log from the game's result screen (SAVE BATTLE LOG) and upload that .txt file.";
            return r;
        }
        OwnerSides(rec);
        r.You = Side(rec, rec.You);
        r.Enemy = Side(rec, rec.Enemy);
        r.Timeline = Timeline(rec);
        r.TurningPoint = Turning(rec, r);
        r.Changes = Changes(rec, r);
        r.Reasons = Reasons(rec, r).OrderByDescending(x => x.Weight).ToList();
        r.Verdict = Verdict(rec, r);
        r.Suggestions = Suggestions(rec, r);
        r.Counterplay = Counterplay(rec, r);
        r.Matchups = Matchups(r);
        r.Replay = rec.Events.Where(e => e.Hp != null && e.Type != "TurnStart").Select(e => new ReplayFrame
        {
            R = e.Round, T = e.Type, A = EventSide(e), M = e.Member, N = e.Amount, K = e.Type == "Damage" ? e.Kind : null, C = e.Crit,
            Src = e.Source ?? e.Skill, Hp = e.Hp!, Sh = e.Shield, Mp = e.Mana, Moon = e.Moon, Bal = e.Balance, Notes = e.Notes, X = e.Text,
        }).ToList();
        r.MatrixNote = matrix.Note();
        r.Series = SeriesNotes(rec);
        return r;
    }

    /// <summary>Who really dealt a damage event: DoTs and reflects come from the other side, recoil from the side itself,
    /// damage with no actor (weather) from the field.</summary>
    static string Source(Ev e)
    {
        string? other = e.Target == "player" ? "enemy" : e.Target == "enemy" ? "player" : null;
        switch (e.Kind)
        {
            case "Burn": case "Poison": case "Bleed": case "Reflect": return other ?? "field";
            case "Recoil": return "self";
        }
        if (e.Actor == null) return "field";
        if (e.Actor == e.Target) return "self";
        return e.Actor;
    }

    SideReport Side(BattleRecord rec, SideInfo s)
    {
        var rep = new SideReport
        {
            Name = s.Name, Team = s.Team, Rarity = s.Rarity, Elements = s.Elements.Distinct().ToList(),
            Stats = new Dictionary<string, double>(s.Start), MaxHp = s.MaxHp, Cards = s.Cards,
        };
        string me = s.Key, foe = me == "player" ? "enemy" : "player";
        var kinds = new Dictionary<string, int>();
        var els = new List<double>();
        foreach (var e in rec.Events)
        {
            switch (e.Type)
            {
                case "Damage":
                {
                    string src = Source(e);
                    if (e.Target == me)
                    {
                        rep.DamageTaken += e.Amount;
                        if (src == "self") rep.SelfDamage += e.Amount;
                    }
                    if (src == me && e.Target == foe)
                    {
                        rep.DamageDealt += e.Amount;
                        string k = e.Kind ?? "Normal";
                        kinds[k] = kinds.GetValueOrDefault(k) + e.Amount;
                        if (rep.BiggestHit == null || e.Amount > rep.BiggestHit.Amount)
                            rep.BiggestHit = new Hit { Amount = e.Amount, Round = e.Round, Kind = k, Text = e.Text };
                    }
                    break;
                }
                case "Heal": if (e.Target == me) rep.Healing += e.Amount; break;
                case "NormalAttack":
                    if (e.Actor == me) { rep.Attacks++; if (e.Crit) rep.Crits++; els.Add(e.Element ?? 1.0); }
                    break;
                case "Evaded":
                    if (e.Actor == me) { rep.AttacksAvoided++; rep.Attacks++; }
                    if (e.Target == me && !e.Miss) rep.Dodges++;
                    break;
                case "SkillActivated":
                    if (e.Actor == me && e.Skill != null) rep.Skills[e.Skill] = rep.Skills.GetValueOrDefault(e.Skill) + 1;
                    break;
                case "TurnSkipped":
                    if (e.Actor == me)
                    {
                        string why = SkipReason(e.Text);
                        rep.TurnsSkipped[why] = rep.TurnsSkipped.GetValueOrDefault(why) + 1;
                    }
                    break;
            }
        }
        rep.DamageByKind = kinds.OrderByDescending(kv => kv.Value).ToDictionary(kv => kv.Key, kv => kv.Value);
        int landed = rep.Attacks - rep.AttacksAvoided;
        rep.CritRate = landed > 0 ? Math.Round(100.0 * rep.Crits / landed, 1) : 0;
        rep.AverageElement = els.Count > 0 ? Math.Round(els.Average(), 3) : 1;
        rep.DamagePerRound = rec.Rounds > 0 ? Math.Round((double)rep.DamageDealt / rec.Rounds, 1) : rep.DamageDealt;
        int endHp = s.EndHp >= 0 ? s.EndHp : LastHp(rec, me);
        rep.EndHp = Math.Max(0, endHp);
        // max HP at the end: the saved end stats, else the last HP snapshot (else the start value)
        if (s.End.TryGetValue("maxHp", out var endMax) && endMax > 0) rep.MaxHp = (int)endMax;
        else if (rec.Events.LastOrDefault(e => e.Hp != null && (me == "player" ? e.Hp[1] : e.Hp[3]) > 1) is { Hp: { } hp }) rep.MaxHp = me == "player" ? hp[1] : hp[3];
        rep.EndHpPercent = rep.MaxHp > 0 ? Math.Round(100.0 * rep.EndHp / rep.MaxHp, 1) : 0;

        // talents, with how often the log shows them working
        foreach (var t in s.Talents)
        {
            string name = t.Name ?? "?";
            bool shared = rec.Side(foe).Talents.Any(x => x.Name == name);
            int triggers = rec.Events.Count(e =>
                (e.Type == "SkillActivated" && e.Skill == name && (e.Actor == me || e.Actor == null)) ||
                (e.Text != null && e.Text.StartsWith("[" + name + "]", StringComparison.Ordinal) && (!shared || e.Actor == me || e.Actor == null)));
            rep.Talents.Add(new TalentReport
            {
                Name = name, ClassName = t.ClassName, Active = t.Active, Series = string.IsNullOrEmpty(t.Series) ? null : t.Series,
                Group = t.Group, Owner = t.Owner, Power = t.Power, Description = t.Description, Triggers = triggers,
            });
        }
        Contributions(rec, rep, me, foe);
        if (s.Team) CardStats(rec, s, rep, me, foe);
        return rep;
    }

    /// <summary>Log v2: an event made by a talent belongs to the side that has that talent (when only one side has it):
    /// weather at the start of a round has no acting side, and a Burst Barrier blast goes off during the enemy's attack.</summary>
    static void OwnerSides(BattleRecord rec)
    {
        var you = rec.You.Talents.Select(t => t.Name).ToHashSet();
        var foe = rec.Enemy.Talents.Select(t => t.Name).ToHashSet();
        foreach (var e in rec.Events)
        {
            if (e.Source == null || (e.Actor != null && e.Type != "Damage")) continue;
            bool a = you.Contains(e.Source), b = foe.Contains(e.Source);
            if (a && !b) e.Actor = "player";
            else if (b && !a) e.Actor = "enemy";
        }
    }

    static bool IsWeather(Ev e) => Source(e) == "field" || (e.Source != null && CounterBook.WeatherImmunity.ContainsKey(e.Source));

    /// <summary>Which side an event belongs to (whose effect it is).</summary>
    static string? EventSide(Ev e) => e.Type switch
    {
        "Damage" => Source(e) switch { "self" => e.Target, "field" => null, var x => x },
        "Heal" => e.Target,
        _ => e.Actor,
    };

    /// <summary>Where this side's damage and healing came from. Log v2: each event names its talent, so it's exact and
    /// talent triggers are counted from it too; older logs: by damage kind.</summary>
    void Contributions(BattleRecord rec, SideReport rep, string me, string foe)
    {
        var dmg = new Dictionary<string, int>();
        var heal = new Dictionary<string, int>();
        var talentNames = new HashSet<string>(rep.Talents.Select(t => t.Name));
        // an untagged reflect comes from this side's reflecting talent, when it has just one
        var reflectors = new[] { "Endurance", "Mirror Coat", "Thorns", "Death's Elegy" }.Where(talentNames.Contains).ToList();
        string reflectName = reflectors.Count == 1 ? reflectors[0] : "Reflected damage";
        string Name(Ev e)
        {
            if (e.Source != null) return e.Source;
            if (e.Type == "Heal") return rec.HasSources ? "Other healing" : "Healing (talents)";
            return e.Kind switch
            {
                "Normal" or "Critical" or null => "Normal attacks",
                "Burn" => "Burn", "Poison" => "Poison", "Bleed" => "Bleed", "Reflect" => reflectName,
                "Skill" => rec.HasSources ? "Other skill damage" : "Skills (talents)",
                _ => rec.HasSources ? "Other" : "True damage (talents)",
            };
        }
        foreach (var e in rec.Events)
        {
            if (e.Type == "Damage" && Source(e) == me && e.Target == foe) { var k = Name(e); dmg[k] = dmg.GetValueOrDefault(k) + e.Amount; }
            else if (e.Type == "Heal" && e.Target == me) { var k = Name(e); heal[k] = heal.GetValueOrDefault(k) + e.Amount; }
        }
        double total = Math.Max(1, rep.DamageDealt);
        rep.Contributions = dmg.Keys.Union(heal.Keys)
            .Select(k => new Contribution
            {
                Source = k, IsTalent = talentNames.Contains(k), Damage = dmg.GetValueOrDefault(k), Healing = heal.GetValueOrDefault(k),
                DamageShare = Math.Round(100.0 * dmg.GetValueOrDefault(k) / total, 1),
            })
            .OrderByDescending(c => c.Damage + c.Healing).ToList();
        if (!rec.HasSources) return;

        // log v2: exact talent damage / healing and triggers (a run of events from the same talent = one trigger)
        var runs = new Dictionary<string, int>();
        string? prev = null;
        foreach (var e in rec.Events)
        {
            string? src = e.Source != null && EventSide(e) == me ? e.Source : null;
            if (src != null && src != prev) runs[src] = runs.GetValueOrDefault(src) + 1;
            prev = src;
        }
        foreach (var t in rep.Talents)
        {
            t.Damage = dmg.GetValueOrDefault(t.Name);
            t.Healing = heal.GetValueOrDefault(t.Name);
            t.Triggers = runs.GetValueOrDefault(t.Name);
        }
    }

    /// <summary>3v3: what each card of a team did (the team shares one HP pool, so this is about what they dealt).</summary>
    static void CardStats(BattleRecord rec, SideInfo s, SideReport rep, string me, string foe)
    {
        if (s.Cards.Count == 0 || !rec.Events.Any(e => e.Member != null)) return;
        var list = s.Cards.Select(c => new CardContribution { Name = c.Name, Element = c.Element, Talents = c.Talents }).ToList();
        // a talent's effects (its Burn ticks, its Regeneration heals...) belong to the card that has the talent, not to
        // whichever card happened to be acting; plain attacks belong to the acting card
        var ownerOf = s.Talents.Where(t => t.Name != null && t.Owner != null).GroupBy(t => t.Name!)
                               .Where(g => g.Select(t => t.Owner).Distinct().Count() == 1).ToDictionary(g => g.Key, g => g.First().Owner!);
        CardContribution? Of(Ev e)
        {
            string? card = e.Source != null && ownerOf.TryGetValue(e.Source, out var o) ? o : e.Member;
            return card == null ? null : list.FirstOrDefault(c => c.Name == card);
        }
        foreach (var e in rec.Events)
        {
            switch (e.Type)
            {
                case "Damage" when Source(e) == me && e.Target == foe: if (Of(e) is { } c1) c1.Damage += e.Amount; break;
                case "Heal" when e.Target == me && (e.Actor == me || e.Source != null): if (Of(e) is { } c2) c2.Healing += e.Amount; break;
                case "NormalAttack" when e.Actor == me: if (Of(e) is { } c3) { c3.Attacks++; if (e.Crit) c3.Crits++; } break;
                case "Evaded" when e.Actor == me: if (Of(e) is { } c4) { c4.Attacks++; c4.Dodged++; } break;
                case "SkillActivated" when e.Actor == me: if (Of(e) is { } c5) c5.Skills++; break;
                case "TurnSkipped" when e.Actor == me: if (Of(e) is { } c6) c6.TurnsLost++; break;
            }
        }
        double total = Math.Max(1, list.Sum(c => c.Damage));
        foreach (var c in list) c.DamageShare = Math.Round(100.0 * c.Damage / total, 1);
        var mvp = list.OrderByDescending(c => c.Damage + c.Healing).FirstOrDefault();
        if (mvp != null && mvp.Damage + mvp.Healing > 0) mvp.Mvp = true;
        rep.CardStats = list;
    }

    static string SkipReason(string? text)
    {
        if (text == null) return "skipped";
        foreach (var w in new[] { "stunned", "frozen", "asleep" }) if (text.Contains(" is " + w)) return w;
        return "skipped";
    }

    static int LastHp(BattleRecord rec, string side)
    {
        var last = rec.Events.LastOrDefault(e => e.Hp != null);
        if (last?.Hp == null) return 0;
        return side == "player" ? last.Hp[0] : last.Hp[2];
    }

    // ================================================================== timeline

    static List<RoundPoint> Timeline(BattleRecord rec)
    {
        var list = new List<RoundPoint>();
        for (int round = 1; round <= rec.Rounds; round++)
        {
            var inRound = rec.Events.Where(e => e.Round == round).ToList();
            var last = inRound.LastOrDefault(e => e.Hp != null);
            if (last?.Hp == null) continue;
            int you = 0, foe = 0;
            foreach (var e in inRound.Where(e => e.Type == "Damage"))
            {
                string src = Source(e);
                if (src == "player" && e.Target == "enemy") you += e.Amount;
                else if (src == "enemy" && e.Target == "player") foe += e.Amount;
            }
            list.Add(new RoundPoint
            {
                Round = round,
                YouHpPercent = last.Hp[1] > 0 ? Math.Round(100.0 * Math.Max(0, last.Hp[0]) / last.Hp[1], 1) : 0,
                EnemyHpPercent = last.Hp[3] > 0 ? Math.Round(100.0 * Math.Max(0, last.Hp[2]) / last.Hp[3], 1) : 0,
                YouDamage = you,
                EnemyDamage = foe,
            });
        }
        return list;
    }

    static TurningPoint? Turning(BattleRecord rec, AnalysisResult r)
    {
        if (r.Timeline.Count < 2 || r.Result is not ("VICTORY" or "DEFEAT")) return null;
        bool youWon = r.Result == "VICTORY";
        double Lead(RoundPoint p) => youWon ? p.YouHpPercent - p.EnemyHpPercent : p.EnemyHpPercent - p.YouHpPercent;
        int lastBehind = -1;
        for (int i = 0; i < r.Timeline.Count; i++) if (Lead(r.Timeline[i]) <= 0) lastBehind = i;
        // biggest swing between two rounds
        int swing = 1;
        double best = -1;
        for (int i = 1; i < r.Timeline.Count; i++)
        {
            double d = Math.Abs(Lead(r.Timeline[i]) - Lead(r.Timeline[i - 1]));
            if (d > best) { best = d; swing = i; }
        }
        var sw = r.Timeline[swing];
        string swingText = $"The biggest swing was round {sw.Round}: you dealt {F(sw.YouDamage)}, the enemy {F(sw.EnemyDamage)} ({Pc(best)} of the HP race).";
        string winner = youWon ? "You" : "The enemy";
        if (lastBehind < 0)
            return new TurningPoint { Round = r.Timeline[0].Round, Detail = $"{winner} led the HP race from round {r.Timeline[0].Round} and never fell behind. {swingText}" };
        if (lastBehind + 1 >= r.Timeline.Count)
            return new TurningPoint { Round = sw.Round, Detail = $"{winner} only took the lead with the final blow. {swingText}" };
        var tp = r.Timeline[lastBehind + 1];
        return new TurningPoint { Round = tp.Round, Detail = $"{winner} took the HP lead for good in round {tp.Round} ({Pc(youWon ? tp.YouHpPercent : tp.EnemyHpPercent)} vs {Pc(youWon ? tp.EnemyHpPercent : tp.YouHpPercent)} HP). {swingText}" };
    }

    // ================================================================== reasons

    List<Reason> Reasons(BattleRecord rec, AnalysisResult r)
    {
        var list = new List<Reason>();
        var you = r.You; var foe = r.Enemy;
        string Fav(bool youBetter) => youBetter ? "you" : "enemy";

        // 1. the damage race
        if (you.DamageDealt + foe.DamageDealt > 0)
        {
            double hi = Math.Max(you.DamageDealt, foe.DamageDealt), lo = Math.Max(1, Math.Min(you.DamageDealt, foe.DamageDealt));
            double ratio = hi / lo;
            bool youMore = you.DamageDealt >= foe.DamageDealt;
            double youShare = you.MaxHp > 0 && foe.MaxHp > 0 ? (double)you.DamageDealt / foe.MaxHp : 0, foeShare = you.MaxHp > 0 ? (double)foe.DamageDealt / you.MaxHp : 0;
            list.Add(new Reason
            {
                Category = "damage", Favors = Fav(youMore), Weight = Math.Min(10, Math.Log2(ratio) * 4 + 1),
                Title = youMore ? $"You out-damaged the enemy ({ratio:0.0}x)" : $"The enemy out-damaged you ({ratio:0.0}x)",
                Detail = $"You dealt {F(you.DamageDealt)} ({F(you.DamagePerRound)} a round, {Pc(youShare * 100)} of its max HP); the enemy dealt {F(foe.DamageDealt)} ({F(foe.DamagePerRound)} a round, {Pc(foeShare * 100)} of yours).",
            });
        }

        // 2. element
        if (Math.Abs(you.AverageElement - foe.AverageElement) >= 0.06)
        {
            bool youBetter = you.AverageElement > foe.AverageElement;
            list.Add(new Reason
            {
                Category = "element", Favors = Fav(youBetter), Weight = Math.Min(9, Math.Abs(you.AverageElement - foe.AverageElement) * 16),
                Title = youBetter ? "Element advantage was yours" : "The enemy had the element advantage",
                Detail = $"Your attacks averaged x{you.AverageElement:0.###} ({ElementChart.Word(you.AverageElement)}) with {string.Join("/", you.Elements)}; " +
                         $"the enemy's x{foe.AverageElement:0.###} ({ElementChart.Word(foe.AverageElement)}) with {string.Join("/", foe.Elements)}.",
            });
        }

        // 3. stats (start of the battle)
        void StatGap(string key, string label, double weightScale)
        {
            if (!you.Stats.TryGetValue(key, out var a) || !foe.Stats.TryGetValue(key, out var b) || a <= 0 || b <= 0) return;
            double ratio = Math.Max(a, b) / Math.Min(a, b);
            if (ratio < 1.15) return;
            bool youBetter = a > b;
            list.Add(new Reason
            {
                Category = "stats", Favors = Fav(youBetter), Weight = Math.Min(7, Math.Log2(ratio) * weightScale),
                Title = $"{label}: {(youBetter ? "yours" : "the enemy's")} was {(ratio - 1) * 100:0}% higher",
                Detail = $"{label} at the start: you {F(a)}, the enemy {F(b)}." + (r.You.Team || r.Enemy.Team ? " (3v3: team averages; HP is the summed pool.)" : ""),
            });
        }
        StatGap("atk", "ATK", 5);
        StatGap("def", "DEF", 5);
        StatGap("maxHp", "Max HP", 5);
        if (you.Stats.TryGetValue("spd", out var ys) && foe.Stats.TryGetValue("spd", out var es) && ys > 0 && es > 0 && Math.Abs(ys - es) / Math.Min(ys, es) >= 0.08)
        {
            bool youFaster = ys > es;
            list.Add(new Reason
            {
                Category = "speed", Favors = Fav(youFaster), Weight = 1.5 + (rec.Rounds <= 6 ? 1.5 : 0),
                Title = youFaster ? "You were faster and acted first" : "The enemy was faster and acted first",
                Detail = $"SPD at the start: you {F(ys)}, the enemy {F(es)}. The faster card attacks first every round" + (rec.Rounds <= 6 ? ", which matters a lot in a short fight." : "."),
            });
        }

        // 4. crits and dodges
        if (you.Attacks >= 3 && foe.Attacks >= 3 && Math.Abs(you.CritRate - foe.CritRate) >= 10 && Math.Abs(you.Crits - foe.Crits) >= 2)
        {
            bool youBetter = you.CritRate > foe.CritRate;
            list.Add(new Reason
            {
                Category = "crit", Favors = Fav(youBetter), Weight = Math.Min(6, Math.Abs(you.CritRate - foe.CritRate) / 8),
                Title = youBetter ? "You landed more critical hits" : "The enemy landed more critical hits",
                Detail = $"Critical hits: you {you.Crits} ({Pc(you.CritRate)} of your landed attacks), the enemy {foe.Crits} ({Pc(foe.CritRate)}).",
            });
        }
        double yAvoid = you.Attacks > 0 ? 100.0 * you.AttacksAvoided / you.Attacks : 0, fAvoid = foe.Attacks > 0 ? 100.0 * foe.AttacksAvoided / foe.Attacks : 0;
        if (you.Attacks >= 5 && foe.Attacks >= 5 && Math.Abs(yAvoid - fAvoid) >= 12 && Math.Max(you.AttacksAvoided, foe.AttacksAvoided) >= 2)
        {
            bool youBetter = fAvoid > yAvoid; // more of THEIR attacks missed
            list.Add(new Reason
            {
                Category = "evasion", Favors = Fav(youBetter), Weight = Math.Min(6, Math.Abs(yAvoid - fAvoid) / 8),
                Title = youBetter ? "The enemy's attacks kept missing" : "Your attacks kept missing",
                Detail = $"{you.AttacksAvoided} of your {you.Attacks} attacks were dodged or missed ({Pc(yAvoid)}); {foe.AttacksAvoided} of the enemy's {foe.Attacks} ({Pc(fAvoid)}).",
            });
        }

        // 5. healing
        double yHeal = you.MaxHp > 0 ? 100.0 * you.Healing / you.MaxHp : 0, fHeal = foe.MaxHp > 0 ? 100.0 * foe.Healing / foe.MaxHp : 0;
        if (Math.Max(yHeal, fHeal) >= 12 && Math.Abs(yHeal - fHeal) >= 10)
        {
            bool youBetter = yHeal > fHeal;
            list.Add(new Reason
            {
                Category = "healing", Favors = Fav(youBetter), Weight = Math.Min(8, Math.Abs(yHeal - fHeal) / 8),
                Title = youBetter ? "You out-healed the enemy" : "The enemy out-healed you",
                Detail = $"Healing received: you {F(you.Healing)} ({Pc(yHeal)} of your max HP), the enemy {F(foe.Healing)} ({Pc(fHeal)})." +
                         (rec.Rounds > 10 ? " Healing gets weaker every round after round 10 (healing fatigue)." : ""),
            });
        }

        // 6. turns lost to Stun / Freeze / Sleep
        int ySkip = you.TurnsSkipped.Values.Sum(), fSkip = foe.TurnsSkipped.Values.Sum();
        if (ySkip != fSkip && Math.Max(ySkip, fSkip) >= 1)
        {
            bool youBetter = fSkip > ySkip;
            var who = youBetter ? foe : you;
            list.Add(new Reason
            {
                Category = "control", Favors = Fav(youBetter), Weight = Math.Min(7, Math.Abs(ySkip - fSkip) * 1.5),
                Title = youBetter ? $"The enemy lost {fSkip} turn{(fSkip == 1 ? "" : "s")}" : $"You lost {ySkip} turn{(ySkip == 1 ? "" : "s")}",
                Detail = $"Skipped turns: you {ySkip}, the enemy {fSkip} ({string.Join(", ", who.TurnsSkipped.Select(kv => $"{kv.Value} {kv.Key}"))}).",
            });
        }

        // 7. where the winner's damage came from (special kinds)
        foreach (var (side, other, label) in new[] { (you, foe, "Your"), (foe, you, "The enemy's") })
        {
            if (side.DamageDealt <= 0) continue;
            foreach (var kv in side.DamageByKind)
            {
                if (kv.Key is "Normal" or "Critical") continue;
                double share = (double)kv.Value / side.DamageDealt;
                if (share < 0.25) continue;
                var causes = KindTalents(kv.Key).Where(c => (side == you ? rec.You : rec.Enemy).Talents.Any(t => t.Name == c)).ToList();
                list.Add(new Reason
                {
                    Category = "damage type", Favors = side == you ? "you" : "enemy", Weight = Math.Min(6, share * 8),
                    Title = $"{label} damage came largely from {KindName(kv.Key)} ({Pc(share * 100)})",
                    Detail = $"{F(kv.Value)} {KindName(kv.Key)} damage" + (causes.Count > 0 ? $", from {string.Join(" / ", causes)}." : "."),
                });
            }
        }

        // 8. self damage and the field (weather)
        foreach (var (side, label) in new[] { (you, "You"), (foe, "The enemy") })
        {
            double self = side.MaxHp > 0 ? 100.0 * side.SelfDamage / side.MaxHp : 0;
            if (self >= 10)
                list.Add(new Reason
                {
                    Category = "self damage", Favors = side == you ? "enemy" : "you", Weight = Math.Min(5, self / 8),
                    Title = $"{label} lost {Pc(self)} of max HP to {(side == you ? "your" : "its")} own effects",
                    Detail = $"{F(side.SelfDamage)} self damage (Hypnotize hitting itself, Blood Pact, recoil...).",
                });
        }
        int fieldYou = rec.Events.Where(e => e.Type == "Damage" && e.Target == "player" && IsWeather(e)).Sum(e => e.Amount);
        int fieldFoe = rec.Events.Where(e => e.Type == "Damage" && e.Target == "enemy" && IsWeather(e)).Sum(e => e.Amount);
        if (fieldYou + fieldFoe > 0 && you.MaxHp > 0 && foe.MaxHp > 0)
        {
            double a = 100.0 * fieldYou / you.MaxHp, b = 100.0 * fieldFoe / foe.MaxHp;
            if (Math.Abs(a - b) >= 8)
                list.Add(new Reason
                {
                    Category = "weather", Favors = Fav(a < b), Weight = Math.Min(6, Math.Abs(a - b) / 6),
                    Title = a < b ? "The weather hurt the enemy more" : "The weather hurt you more",
                    Detail = $"Field damage (weather): you lost {Pc(a)} of your max HP, the enemy {Pc(b)}.",
                });
        }

        // 9. a long fight
        double enrage = rec.Rules.GetValueOrDefault("enrageStartRound", 20);
        double maxRounds = rec.Rules.GetValueOrDefault("maxRounds", 50);
        if (r.Result == "DRAW" && rec.Rounds >= maxRounds - 1)
            list.Add(new Reason { Category = "length", Favors = "none", Weight = 8, Title = "Time ran out", Detail = $"The battle reached the round limit ({maxRounds}) and counts as a draw (a loss on the map)." });
        else if (rec.Rounds >= enrage)
            list.Add(new Reason { Category = "length", Favors = "none", Weight = 2, Title = $"The fight reached enrage (round {enrage}+)", Detail = $"From round {enrage} both sides gain ATK every round, so long fights end in a burst. It lasted {rec.Rounds} rounds." });

        // 10. talent against talent: one side brought a counter to the other's talent (counter table, measured win rate)
        foreach (var (mineSide, theirSide, fav, whose) in new[] { (you, foe, "enemy", "Their"), (foe, you, "you", "Your") })
            foreach (var target in mineSide.Talents.Select(t => Canon(t.Name) is { Length: > 0 } c ? c : t.Name).Distinct())
            {
                if (!CounterBook.ByEnemyTalent.TryGetValue(target, out var answers)) continue;
                foreach (var counter in theirSide.Talents.Select(t => Canon(t.Name) is { Length: > 0 } c ? c : t.Name).Distinct())
                {
                    var pick = answers.FirstOrDefault(a => Canon(a.Talent) == counter);
                    if (pick == null) continue;
                    double? wr = matrix.Reliable ? matrix.WinRate(counter, target) : null;
                    if (wr is < 45) continue; // the matrix doesn't back it up
                    string victim = whose == "Their" ? "your" : "their";
                    list.Add(new Reason
                    {
                        Category = "counter", Favors = fav, Weight = wr is double w ? Math.Clamp(2 + 4 * (w - 50) / 50, 1.5, 6) : 2.5,
                        Title = $"{whose} {counter} counters {victim} {target}",
                        Detail = char.ToUpper(pick.Why[0]) + pick.Why[1..] + "." + (wr is double m ? $" Measured 1v1: {counter} wins {m:0}% against {target} (each alone)." : ""),
                    });
                }
            }

        // 11. talents that worked the most
        foreach (var (side, label, fav) in new[] { (you, "Your", "you"), (foe, "The enemy's", "enemy") })
        {
            var top = side.Talents.Where(t => t.Triggers > 0).OrderByDescending(t => t.Triggers).Take(2).ToList();
            if (top.Count == 0) continue;
            list.Add(new Reason
            {
                Category = "talents", Favors = fav, Weight = 1 + Math.Min(2, top[0].Triggers / 6.0),
                Title = $"{label} busiest talent{(top.Count > 1 ? "s" : "")}: {string.Join(", ", top.Select(t => t.Name))}",
                Detail = string.Join(" ", top.Select(t => $"{t.Name} worked {t.Triggers} time{(t.Triggers == 1 ? "" : "s")}.")),
            });
        }
        return list;
    }

    static string KindName(string k) => k switch
    {
        "Skill" => "skill", "True" => "true", "Burn" => "Burn", "Poison" => "Poison", "Bleed" => "Bleed",
        "Reflect" => "reflected", "Recoil" => "recoil", "Critical" => "critical", _ => k.ToLowerInvariant(),
    };

    /// <summary>Talents that usually cause a damage kind (to name the cause in a reason).</summary>
    static IEnumerable<string> KindTalents(string kind) => kind switch
    {
        "Burn" => new[] { "Blaze", "Elemental Fury" },
        "Poison" => new[] { "Poison" },
        "Bleed" => new[] { "Hemorrhage" },
        "Reflect" => new[] { "Endurance", "Thorns", "Mirror Coat", "Death's Elegy", "Burst Barrier", "Shatter Shield" },
        "True" => new[] { "Infernus", "Elemental Reaction", "Celestial Influence", "Burst Barrier", "Death's Elegy", "Assassinate", "Nothingness" },
        "Skill" => new[] { "Elemental Strike", "Song of Swiftness", "Taiji", "Combo", "Requiem", "Life Sap", "Assassinate", "Vengeance ATK", "Vengeance DEF", "Berserk Strike", "Double Edged Strike", "Echo of Pain", "Investment", "Prism Shift" },
        _ => Array.Empty<string>(),
    };

    // ================================================================== verdict

    static string Verdict(BattleRecord rec, AnalysisResult r)
    {
        string head = r.Result switch
        {
            "VICTORY" => $"Victory in {rec.Rounds} round{(rec.Rounds == 1 ? "" : "s")}",
            "DEFEAT" => $"Defeat in {rec.Rounds} round{(rec.Rounds == 1 ? "" : "s")}",
            "DRAW" => $"Draw after {rec.Rounds} rounds",
            _ => $"{rec.Rounds} rounds",
        };
        string winnerKey = r.Result == "VICTORY" ? "you" : r.Result == "DEFEAT" ? "enemy" : "";
        var keys = r.Reasons.Where(x => winnerKey.Length == 0 || x.Favors == winnerKey || x.Favors == "none").Take(2).Select(x => x.Title.TrimEnd('.')).ToList();
        string why = keys.Count == 0 ? "" : ": " + string.Join("; ", keys) + ".";
        string hp = r.Result == "VICTORY" ? $" You finished with {Pc(r.You.EndHpPercent)} HP." : r.Result == "DEFEAT" ? $" The enemy still had {Pc(r.Enemy.EndHpPercent)} HP." : "";
        return head + why + hp;
    }

    // ================================================================== suggestions

    List<Suggestion> Suggestions(BattleRecord rec, AnalysisResult r)
    {
        var list = new List<Suggestion>();
        var you = r.You; var foe = r.Enemy;
        bool lost = r.Result != "VICTORY";

        // element: the element that hits the enemy hardest while taking the least back
        var foeEls = foe.Elements.Count > 0 ? foe.Elements.Select(ElementChart.Clean).ToList() : new List<string> { "Neutral" };
        var youEls = you.Elements.Count > 0 ? you.Elements.Select(ElementChart.Clean).ToList() : new List<string> { "Neutral" };
        double Score(string el) => ElementChart.Against(el, foeEls) - foeEls.Average(f => ElementChart.Multiplier(f, el));
        double now = youEls.Average(Score);
        var best = ElementChart.All.Where(e => !youEls.Contains(e)).Select(e => (e, s: Score(e))).OrderByDescending(x => x.s).ThenBy(x => x.e).Take(3).Where(x => x.s > now + 0.05).ToList();
        if (best.Count > 0)
        {
            var b = best[0];
            list.Add(new Suggestion
            {
                Kind = "element", Title = (you.Team ? $"Swap in a {b.e} card" : $"Bring a {b.e} card") + (best.Count > 1 ? $" (or {string.Join(" / ", best.Skip(1).Select(x => x.e))})" : ""),
                Detail = $"Against {string.Join("/", foeEls.Distinct())}: your hits x{ElementChart.Against(b.e, foeEls):0.##}, its hits x{foeEls.Average(f => ElementChart.Multiplier(f, b.e)):0.##} " +
                         $"(now x{you.AverageElement:0.##} for you, x{foe.AverageElement:0.##} for the enemy).",
            });
        }

        // weather: the element that is immune to the enemy's weather
        foreach (var t in rec.Enemy.Talents)
        {
            string tn = Canon(t.Name) is { Length: > 0 } c ? c : t.Name ?? "";
            if (!CounterBook.WeatherImmunity.TryGetValue(tn, out var immune) || youEls.Contains(immune)) continue;
            if (list.Any(x => x.Kind == "element" && x.Title.Contains(immune))) continue;
            list.Add(new Suggestion
            {
                Kind = "element", Title = $"Bring a {immune} card against {tn}", Answers = new() { tn },
                Detail = $"{immune} cards are immune to {tn}'s damage every round (weather cards also can't be hurt by weakness).",
            });
        }

        // counter talents: answers to what happened in this battle and to the enemy's own talents, scored and merged
        var picks = Diverse(CounterPicks(rec, r), lost ? 6 : 3);
        foreach (var p in picks)
        {
            var cur = data.Found ? data.FindByName(p.Name) : null;
            var why = new List<string>();
            foreach (var w in p.Reasons.OrderByDescending(x => x.score).Select(x => x.why))
                if (why.Count < 2 && !why.Any(x => Similar(x, w))) why.Add(w);
            list.Add(new Suggestion
            {
                Kind = "talent", Talent = cur?.Name ?? p.Name, Title = $"Try {cur?.Name ?? p.Name}" + (cur != null ? (cur.Active ? " (active)" : " (passive)") : ""),
                Detail = char.ToUpper(why[0][0]) + why[0][1..] + (why.Count > 1 ? "; " + why[1] : "") + ".",
                Answers = p.Against, Description = cur?.Description != null ? FirstSentences(cur.Description, 220) : null,
                Score = Math.Round(p.Score, 2), Measured = Measured(p.Name, p.Against),
            });
        }

        // stats
        foreach (var (key, label) in new[] { ("atk", "ATK"), ("def", "DEF"), ("maxHp", "HP"), ("spd", "SPD") })
        {
            double a = you.Stats.GetValueOrDefault(key), b = foe.Stats.GetValueOrDefault(key);
            if (a > 0 && b > a * 1.25 && lost)
                list.Add(new Suggestion { Kind = "stat", Title = $"Raise your {label}", Detail = $"The enemy's {label} was {(b / a - 1) * 100:0}% higher ({F(b)} vs {F(a)}): a stat reroll, fusion or buff that adds {label} helps here." });
        }
        if (!lost && list.Count == 0)
            list.Add(new Suggestion { Kind = "play", Title = "Nothing urgent", Detail = "You won comfortably; the same build should keep working at this power." });
        return list;
    }

    // ================================================================== counters

    /// <summary>The talent's current display name (old names of renamed talents work), "" if it isn't in the game any
    /// more; the name as given when the project isn't found.</summary>
    string Canon(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        if (!data.Found) return name;
        return data.FindByName(name)?.Name ?? "";
    }

    class Pick
    {
        public string Name = "";
        public double Score;
        public List<string> Against = new();
        public List<(double score, string why)> Reasons = new();
    }

    /// <summary>Counter talents for this battle, best first: situation rules (<see cref="CounterBook.Situations"/>) and
    /// answers to each enemy talent (<see cref="CounterBook.ByEnemyTalent"/>). Talents you already have are left out.</summary>
    List<Pick> CounterPicks(BattleRecord rec, AnalysisResult r)
    {
        var you = r.You; var foe = r.Enemy;
        bool lost = r.Result != "VICTORY";
        var have = new HashSet<string>(rec.You.Talents.Select(t => Canon(t.Name) is { Length: > 0 } c ? c : t.Name ?? ""), StringComparer.OrdinalIgnoreCase);
        var picks = new Dictionary<string, Pick>(StringComparer.OrdinalIgnoreCase);
        void Add(IEnumerable<CounterPick> options, double score, string against, bool vsTalent = false)
        {
            int i = 0;
            foreach (var o in options)
            {
                i++;
                string name = Canon(o.Talent);
                if (name.Length == 0 || have.Contains(name)) continue;
                if (!picks.TryGetValue(name, out var p)) picks[name] = p = new Pick { Name = name };
                double s = score * Math.Max(0.4, 1 - 0.12 * (i - 1)); // the first answers in a list are the better ones
                // measured 1v1 win rate against that talent (only when the matrix has enough battles per pair)
                if (vsTalent && matrix.Reliable && matrix.WinRate(name, against) is double wr)
                    s *= 0.35 + 1.3 * wr / 100; // 0% -> x0.35, 50% -> x1, 100% -> x1.65
                p.Score += s;
                if (!p.Against.Contains(against)) { p.Against.Add(against); p.Reasons.Add((s, o.Why)); }
            }
        }

        double ya = you.Stats.GetValueOrDefault("atk"), fa = foe.Stats.GetValueOrDefault("atk");
        double yd = you.Stats.GetValueOrDefault("def"), fd = foe.Stats.GetValueOrDefault("def");
        double ys = you.Stats.GetValueOrDefault("spd"), fs = foe.Stats.GetValueOrDefault("spd");
        double yh = you.Stats.GetValueOrDefault("maxHp"), fh = foe.Stats.GetValueOrDefault("maxHp");
        double foeTotal = Math.Max(1, foe.DamageDealt);
        double Share(params string[] k) => k.Sum(x => foe.DamageByKind.GetValueOrDefault(x)) / foeTotal;
        double weight = lost ? 1 : 0.6;

        if (ya > 0 && fa > ya * 1.15)
        {
            double sev = Math.Min(1, fa / ya - 1);
            Add(CounterBook.Situations.HigherAtk, (3 + 4 * sev) * weight, "its higher ATK");
            if (fd > 0 && fa > fd * 1.3) Add(new[] { CounterBook.Situations.Hex }, (2.5 + 3 * sev) * weight, "its higher ATK");
        }
        if (yd > 0 && fd > yd * 1.15) Add(CounterBook.Situations.HigherDef.Take(1), (2.5 + 3 * Math.Min(1, fd / yd - 1)) * weight, "its higher DEF");
        if (you.DamageDealt < foe.DamageDealt * 0.7 && fd > 0 && ya > 0 && fd > ya * 0.4)
            Add(CounterBook.Situations.HigherDef, 3 * weight, "its DEF blunting your hits");
        if (ys > 0 && fs > ys * 1.08) Add(CounterBook.Situations.Faster, (2 + 3 * Math.Min(1, fs / ys - 1)) * weight, "its higher SPD");
        if (yh > 0 && fh > yh * 1.3) Add(CounterBook.Situations.MoreHp, 2.5 * weight, "its higher max HP");
        double fHeal = foe.MaxHp > 0 ? (double)foe.Healing / foe.MaxHp : 0;
        if (fHeal >= 0.15) Add(CounterBook.Situations.Healing, (3 + 8 * Math.Min(1, fHeal)) * weight, $"its healing ({Pc(fHeal * 100)} of max HP)");
        int skips = you.TurnsSkipped.Values.Sum();
        if (skips >= 2) Add(CounterBook.Situations.LostTurns, (2 + Math.Min(5, skips)) * weight, $"your {skips} lost turns");
        double skill = Share("Skill", "True");
        if (skill >= 0.35) Add(CounterBook.Situations.SkillDamage, (2 + 5 * skill) * weight, "its skill / true damage");
        double normal = Share("Normal", "Critical");
        if (normal >= 0.6) Add(CounterBook.Situations.NormalDamage, (1.5 + 3 * normal) * weight, "its normal attacks");
        double dot = Share("Burn", "Poison", "Bleed");
        if (dot >= 0.25) Add(CounterBook.Situations.Dots, (2 + 5 * dot) * weight, "its Burn / Poison / Bleed");
        double refl = Share("Reflect");
        if (refl >= 0.2) Add(CounterBook.Situations.Reflect, (2 + 5 * refl) * weight, "reflected damage");
        if (foe.CritRate >= 25 || (foe.BiggestHit != null && you.MaxHp > 0 && foe.BiggestHit.Amount > you.MaxHp * 0.2))
            Add(CounterBook.Situations.BigHits, 3 * weight, foe.CritRate >= 25 ? "its critical hits" : "its biggest hit");
        double miss = you.Attacks >= 5 ? (double)you.AttacksAvoided / you.Attacks : 0;
        if (miss >= 0.2) Add(CounterBook.Situations.YourMisses, (2 + 6 * miss) * weight, $"your misses ({Pc(miss * 100)})");
        if (r.Result == "DRAW") Add(CounterBook.Situations.TimeRanOut, 8, "the round limit");
        if (r.Result == "DEFEAT" && foe.EndHpPercent <= 25) Add(CounterBook.Situations.CloseLoss, 3, "a close loss");
        if (r.Result == "DEFEAT" && rec.Rounds <= 6) Add(CounterBook.Situations.Burst, 3, "a fast loss");

        // the enemy's own talents (the busier, the more it matters)
        foreach (var t in foe.Talents.GroupBy(t => t.Name).Select(g => g.OrderByDescending(x => x.Triggers).First()))
        {
            string tn = Canon(t.Name) is { Length: > 0 } c ? c : t.Name;
            if (!CounterBook.ByEnemyTalent.TryGetValue(tn, out var options)) continue;
            Add(options, (2 + 0.4 * Math.Min(8, t.Triggers)) * weight, tn, vsTalent: true);
        }
        // measured counters from the 1v1 talent matrix (talents that beat it far more than they beat others)
        if (matrix.Reliable)
            foreach (var t in foe.Talents.GroupBy(t => t.Name).Select(g => g.OrderByDescending(x => x.Triggers).First()))
            {
                string tn = Canon(t.Name) is { Length: > 0 } c ? c : t.Name;
                var measured = matrix.BestAgainst(tn).Select(m => new CounterPick(m.Talent, $"wins {m.WinRate:0}% against {tn} in the 1v1 matrix ({m.Edge:+0} points above its usual)"));
                Add(measured, (2 + 0.4 * Math.Min(8, t.Triggers)) * weight * 0.7, tn, vsTalent: true);
            }
        return picks.Values.OrderByDescending(p => p.Score).ThenBy(p => p.Name).ToList();
    }

    /// <summary>The best picks, but varied: once a problem is answered, other talents that only answer the same
    /// problems count for less, so the list covers more of what went wrong (not three heal cuts in a row).</summary>
    static List<Pick> Diverse(List<Pick> picks, int max)
    {
        var pool = picks.ToList();
        var chosen = new List<Pick>();
        var answered = new Dictionary<string, int>(); // problem -> how many chosen talents answer it
        while (chosen.Count < max && pool.Count > 0)
        {
            double Eff(Pick p)
            {
                int least = p.Against.Min(a => answered.GetValueOrDefault(a));
                return p.Score * (least >= 2 ? 0.45 : least == 1 ? 0.75 : 1); // a 3rd answer to the same problems counts for little
            }
            var best = pool.OrderByDescending(Eff).ThenBy(p => p.Name).First();
            chosen.Add(best);
            foreach (var a in best.Against) answered[a] = answered.GetValueOrDefault(a) + 1;
            pool.Remove(best);
        }
        return chosen;
    }

    /// <summary>For each enemy talent that has answers: the answers (yours marked).</summary>
    List<CounterplayEntry> Counterplay(BattleRecord rec, AnalysisResult r)
    {
        var have = new HashSet<string>(rec.You.Talents.Select(t => Canon(t.Name) is { Length: > 0 } c ? c : t.Name ?? ""), StringComparer.OrdinalIgnoreCase);
        var list = new List<CounterplayEntry>();
        foreach (var t in r.Enemy.Talents.GroupBy(t => t.Name).Select(g => g.OrderByDescending(x => x.Triggers).First()))
        {
            string tn = Canon(t.Name) is { Length: > 0 } c ? c : t.Name;
            var options = CountersFor(tn);
            if (options.Count == 0) continue;
            foreach (var o in options)
                o.YouHave = o.Kind == "element" ? r.You.Elements.Any(e => o.Talent.StartsWith(ElementChart.Clean(e) + " ", StringComparison.OrdinalIgnoreCase)) : have.Contains(o.Talent);
            list.Add(new CounterplayEntry { Talent = t.Name, Series = t.Series, Triggers = t.Triggers, Options = options });
        }
        return list.OrderByDescending(e => e.Triggers).ThenBy(e => e.Talent).ToList();
    }

    /// <summary>The answers to one talent (current names; talents no longer in the game are left out).</summary>
    public List<CounterOption> CountersFor(string talent)
    {
        string tn = Canon(talent) is { Length: > 0 } c ? c : talent;
        var list = new List<CounterOption>();
        if (CounterBook.WeatherImmunity.TryGetValue(tn, out var immune))
            list.Add(new CounterOption { Talent = $"{immune} card", Kind = "element", Why = $"{immune} cards are immune to {tn}" });
        var book = new List<CounterOption>();
        if (CounterBook.ByEnemyTalent.TryGetValue(tn, out var options))
            foreach (var o in options)
            {
                string name = Canon(o.Talent);
                if (name.Length == 0 || book.Any(x => x.Talent == name)) continue;
                var cur = data.Found ? data.FindByName(name) : null;
                book.Add(new CounterOption { Talent = name, Kind = cur == null ? "talent" : cur.Active ? "active" : "passive", Why = o.Why, MatrixWinRate = matrix.WinRate(name, tn) });
            }
        // with a reliable matrix: the best-measured answers first, then the talents it found that the table missed
        if (matrix.Reliable) book = book.OrderByDescending(o => o.MatrixWinRate ?? -1).ToList();
        list.AddRange(book);
        if (matrix.Reliable)
            foreach (var m in matrix.BestAgainst(tn))
            {
                if (list.Any(x => x.Talent == m.Talent)) continue;
                var cur = data.Found ? data.FindByName(m.Talent) : null;
                list.Add(new CounterOption
                {
                    Talent = m.Talent, Kind = cur == null ? "talent" : cur.Active ? "active" : "passive", FromMatrix = true, MatrixWinRate = m.WinRate,
                    Why = $"measured: wins {m.WinRate:0}% against {tn} in the 1v1 matrix, {m.Edge:0} points above its usual {m.WinRate - m.Edge:0}%",
                });
            }
        return list;
    }

    /// <summary>"Measured 1v1: 68% vs Regeneration, 55% vs Evasion" for a counter, from the talent matrix.</summary>
    string? Measured(string talent, IEnumerable<string> against)
    {
        var parts = against.Select(a => (a, wr: matrix.WinRate(talent, a))).Where(x => x.wr.HasValue).Select(x => $"{x.wr:0}% vs {x.a}").ToList();
        if (parts.Count == 0) return null;
        return $"Measured 1v1 (talent alone): {string.Join(", ", parts)}" + (matrix.Reliable ? "" : " (few battles, rough)");
    }

    /// <summary>Your talents against the enemy's, measured in the 1v1 talent matrix (worst first).</summary>
    List<Matchup> Matchups(AnalysisResult r)
    {
        var list = new List<Matchup>();
        if (!matrix.Found) return list;
        foreach (var y in r.You.Talents.Select(t => t.Name).Distinct())
            foreach (var e in r.Enemy.Talents.Select(t => t.Name).Distinct())
                if (matrix.WinRate(y, e) is double wr) list.Add(new Matchup { You = y, Enemy = e, WinRate = wr });
        return list.OrderBy(m => m.WinRate).ThenBy(m => m.You).ToList();
    }

    /// <summary>Every counter in the table with its measured 1v1 win rate (GET /api/counters/check): which entries the
    /// talent matrix supports (55%+), which look weak (under 45%) and which it hasn't measured.</summary>
    public List<CounterCheck> CheckCounters()
    {
        var list = new List<CounterCheck>();
        foreach (var (talent, options) in AllCounters())
            foreach (var o in options.Where(o => o.Kind != "element" && !o.FromMatrix))
            {
                double? wr = matrix.WinRate(o.Talent, talent);
                list.Add(new CounterCheck
                {
                    Talent = talent, Counter = o.Talent, Why = o.Why, WinRate = wr,
                    Verdict = wr == null ? "not measured" : wr >= 55 ? "supported" : wr < 45 ? "weak" : "even",
                });
            }
        return list.OrderBy(c => c.Verdict switch { "weak" => 0, "even" => 1, "supported" => 2, _ => 3 }).ThenBy(c => c.WinRate ?? 999).ToList();
    }

    /// <summary>Every talent that has answers, with them (for GET /api/counters).</summary>
    public Dictionary<string, List<CounterOption>> AllCounters()
    {
        var names = CounterBook.ByEnemyTalent.Keys.Concat(CounterBook.WeatherImmunity.Keys)
            .Select(n => Canon(n) is { Length: > 0 } c ? c : "").Where(n => n.Length > 0).Distinct().OrderBy(n => n);
        return names.ToDictionary(n => n, CountersFor);
    }

    /// <summary>The battle situations the analysis reacts to, each with its answers (for GET /api/counters/situations).</summary>
    public Dictionary<string, List<CounterOption>> SituationCounters()
    {
        var table = new (string label, CounterPick[] picks)[]
        {
            ("An enemy with higher ATK", CounterBook.Situations.HigherAtk.Append(CounterBook.Situations.Hex).ToArray()),
            ("An enemy with higher DEF", CounterBook.Situations.HigherDef),
            ("A faster enemy", CounterBook.Situations.Faster),
            ("An enemy with more max HP", CounterBook.Situations.MoreHp),
            ("An enemy that heals a lot", CounterBook.Situations.Healing),
            ("Losing turns to Stun / Freeze / Sleep", CounterBook.Situations.LostTurns),
            ("Heavy skill or true damage", CounterBook.Situations.SkillDamage),
            ("Heavy normal attacks", CounterBook.Situations.NormalDamage),
            ("Burn / Poison / Bleed", CounterBook.Situations.Dots),
            ("Reflected damage", CounterBook.Situations.Reflect),
            ("Big hits and critical hits", CounterBook.Situations.BigHits),
            ("Your attacks missing", CounterBook.Situations.YourMisses),
            ("Draws (the round limit)", CounterBook.Situations.TimeRanOut),
            ("Close losses", CounterBook.Situations.CloseLoss),
            ("Fast losses (burst)", CounterBook.Situations.Burst),
        };
        var result = new Dictionary<string, List<CounterOption>>();
        foreach (var (label, picks) in table)
        {
            var list = new List<CounterOption>();
            foreach (var o in picks)
            {
                string name = Canon(o.Talent);
                if (name.Length == 0 || list.Any(x => x.Talent == name)) continue;
                var cur = data.Found ? data.FindByName(name) : null;
                list.Add(new CounterOption { Talent = name, Kind = cur == null ? "talent" : cur.Active ? "active" : "passive", Why = o.Why });
            }
            result[label] = list;
        }
        return result;
    }

    /// <summary>Counter-table names that aren't talents in the current project (should be empty).</summary>
    public List<string> UnknownCounterNames() =>
        data.Found ? CounterBook.AllNames().Distinct().Where(n => data.FindByName(n) == null).OrderBy(n => n).ToList() : new();

    /// <summary>Two reasons that say nearly the same thing (most of their words shared).</summary>
    static bool Similar(string a, string b)
    {
        var wa = a.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var wb = b.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        int common = wa.Intersect(wb).Count();
        return common >= 0.6 * Math.Min(wa.Count, wb.Count);
    }

    /// <summary>A talent description cut to its first sentence or two (series line dropped), for a suggestion.</summary>
    static string FirstSentences(string text, int max = 200)
    {
        text = System.Text.RegularExpressions.Regex.Replace(text, @"^THIS CARD is in .*? series\.\s*", "");
        if (text.Length <= max) return text.TrimEnd('.');
        int cut = text.LastIndexOf(". ", max, StringComparison.Ordinal);
        return cut > 40 ? text[..cut] : text[..max].TrimEnd() + "...";
    }

    // ================================================================== data changes since the battle

    DataChanges Changes(BattleRecord rec, AnalysisResult r)
    {
        var ch = new DataChanges { CurrentDataFound = data.Found };
        if (!data.Found)
        {
            ch.Note = $"The AniGame project wasn't found at {data.ProjectPath}: set AniGame:ProjectPath in appsettings.json to compare with the current talents.";
            return ch;
        }
        if (!rec.HasData)
        {
            ch.Note = "This log has no saved talent numbers (it was saved before 17 Dec 2026), so it can't be compared with the current data.";
            foreach (var t in r.You.Talents.Concat(r.Enemy.Talents))
                t.DataStatus = data.FindByName(t.Name) == null ? "removed" : "unknown";
            return ch;
        }
        foreach (var (side, rep, label) in new[] { (rec.You, r.You, "you"), (rec.Enemy, r.Enemy, "enemy") })
        {
            foreach (var t in side.Talents)
            {
                var tr = rep.Talents.FirstOrDefault(x => x.Name == t.Name && x.Owner == t.Owner) ?? rep.Talents.FirstOrDefault(x => x.Name == t.Name);
                var cur = data.FindByClass(t.ClassName) ?? data.FindByName(t.Name);
                if (cur == null)
                {
                    ch.Talents.Add(new TalentChange { Side = label, Talent = t.Name ?? "?", ClassName = t.ClassName, Status = "removed", Summary = "not in the game any more" });
                    if (tr != null) tr.DataStatus = "removed";
                    continue;
                }
                var fields = Diff(t.Fields, cur.Fields, Directions(t, cur));
                bool renamed = !string.Equals(cur.Name, t.Name, StringComparison.Ordinal);
                string status = renamed ? "renamed" : fields.Count > 0 ? "changed" : "same";
                if (tr != null) tr.DataStatus = status;
                if (status == "same") continue;
                ch.Talents.Add(new TalentChange
                {
                    Side = label, Talent = t.Name ?? "?", ClassName = t.ClassName, Status = status, NowName = renamed ? cur.Name : null,
                    Fields = fields, Summary = Summary(fields),
                });
            }
        }
        if (rec.Data?.Balance != null)
        {
            var then = rec.Data.Balance.ToDictionary(kv => kv.Key, kv => kv.Value);
            var nowBal = data.Balance.Where(kv => then.ContainsKey(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
            ch.Rules = Diff(then.Where(kv => nowBal.ContainsKey(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value), nowBal);
        }
        int changed = ch.Talents.Count(t => t.Status != "same");
        ch.Note = changed == 0 && ch.Rules.Count == 0
            ? $"Every talent in this battle still has the same numbers (project game version {data.GameVersion ?? "?"})."
            : $"{changed} talent{(changed == 1 ? "" : "s")} and {ch.Rules.Count} rule{(ch.Rules.Count == 1 ? "" : "s")} changed since this battle (saved {rec.SavedAt}, game {rec.Game ?? "?"}; project now {data.GameVersion ?? "?"}). " +
              (ch.Talents.SelectMany(t => t.Fields).Any(f => f.EffectFrom == "guess") ? "Buff / nerf: from the game's field marks where known, otherwise a guess from the number's name." : "Buff / nerf comes from the game's own field marks.");
        return ch;
    }

    /// <summary>Numbers that differ between a battle's saved fields and another set (now, or a newer battle).</summary>
    /// <param name="then">The battle's saved numbers.</param>
    /// <param name="now">The numbers to compare with.</param>
    /// <param name="better">Field → "lower" / "tradeoff" / "higher" from the game's marks, or null when unknown (then the
    /// field's name is used to guess).</param>
    public static List<FieldChange> Diff(Dictionary<string, JsonElement>? then, Dictionary<string, string> now, Func<string, string?>? better = null)
    {
        var list = new List<FieldChange>();
        if (then == null) return list;
        foreach (var kv in then)
        {
            if (!now.TryGetValue(kv.Key, out var nowText)) continue;
            string thenText = kv.Value.ValueKind == JsonValueKind.String ? kv.Value.GetString() ?? "" : kv.Value.ToString();
            list.AddRange(Compare(kv.Key, thenText, nowText, better?.Invoke(kv.Key)));
        }
        return list;
    }

    public static List<FieldChange> Diff(Dictionary<string, JsonElement>? then, Dictionary<string, JsonElement>? now, Func<string, string?>? better = null) =>
        Diff(then, now?.ToDictionary(kv => kv.Key, kv => kv.Value.ValueKind == JsonValueKind.String ? kv.Value.GetString() ?? "" : kv.Value.ToString()) ?? new(), better);

    /// <summary>Direction lookup for a talent: the log's marks (v2), else the current code's; every unmarked field is "higher".
    /// Null when neither is known (old log and no project).</summary>
    Func<string, string?>? Directions(TalentData? then, CurrentTalent? now)
    {
        if (then?.Better != null) return f => then.Better.GetValueOrDefault(f) ?? "higher";
        if (now != null) return f => now.Better.GetValueOrDefault(f) ?? "higher";
        return null;
    }

    static IEnumerable<FieldChange> Compare(string field, string thenText, string nowText, string? better = null)
    {
        thenText = Unbool(thenText); nowText = Unbool(nowText);
        bool a = double.TryParse(thenText, NumberStyles.Float, Inv, out double tv), b = double.TryParse(nowText, NumberStyles.Float, Inv, out double nv);
        if (a && b)
        {
            if (Math.Abs(tv - nv) <= 1e-4 * Math.Max(1, Math.Abs(tv))) yield break;
            string dir = nv > tv ? "higher" : "lower";
            string effect = better switch
            {
                "lower" => nv > tv ? "nerf" : "buff",
                "tradeoff" => "?",
                "higher" => nv > tv ? "buff" : "nerf",
                _ => Effect(field, nv > tv),
            };
            yield return new FieldChange { Field = field, Then = Num(tv), Now = Num(nv), Direction = dir, Effect = effect, EffectFrom = better == null ? "guess" : "game" };
        }
        else if (!string.Equals(thenText.Trim(), nowText.Trim(), StringComparison.OrdinalIgnoreCase))
            yield return new FieldChange { Field = field, Then = thenText, Now = nowText, Direction = "changed", Effect = "?" };
    }

    static string Unbool(string s) => s.Equals("true", StringComparison.OrdinalIgnoreCase) ? "1" : s.Equals("false", StringComparison.OrdinalIgnoreCase) ? "0" : s;
    static string Num(double v) => v.ToString("0.#####", Inv);

    /// <summary>Is a higher number good for the talent's owner? A guess from the field name.</summary>
    static string Effect(string field, bool higher)
    {
        string f = field.ToLowerInvariant();
        string[] worse = { "cost", "penalty", "selfdamage", "hpcost", "cooldown", "delay", "afterturns", "regencut", "damagecut", "recoil", "enemygainkept" };
        string[] unclear = { "miss", "threshold", "max", "min", "turnsleft", "scale" };
        if (worse.Any(f.Contains)) return higher ? "nerf" : "buff";
        if (unclear.Any(f.Contains) && !f.Contains("chance")) return "?";
        return higher ? "buff" : "nerf";
    }

    static string Summary(List<FieldChange> fields)
    {
        if (fields.Count == 0) return "same numbers";
        bool buff = fields.Any(x => x.Effect == "buff"), nerf = fields.Any(x => x.Effect == "nerf");
        if (buff && !nerf) return "likely buffed";
        if (nerf && !buff) return "likely nerfed";
        if (buff && nerf) return "mixed";
        return "changed";
    }

    // ================================================================== series

    static SeriesReport? SeriesNotes(BattleRecord rec)
    {
        var notes = new List<string>();
        var moon = rec.Events.Where(e => e.Moon.HasValue).Select(e => e.Moon!.Value).ToList();
        if (moon.Count > 0)
        {
            int changes = 0;
            for (int i = 1; i < moon.Count; i++) if (moon[i] != moon[i - 1]) changes++;
            string[] names = { "NEW MOON", "CRESCENT", "FULL MOON", "CRESCENT" };
            notes.Add($"Lunar Phase: the moon moved {changes} time{(changes == 1 ? "" : "s")} and ended at {names[moon.Last() % 4]}.");
        }
        var bal = rec.Events.Where(e => e.Balance.HasValue).Select(e => e.Balance!.Value).ToList();
        if (bal.Count > 0)
        {
            int rounds = rec.Events.Where(e => e.Type == "RoundStart" && e.Balance.HasValue).Count(e => Math.Abs(e.Balance!.Value) <= 1);
            string End(int v) => v < 0 ? $"YIN {-v}" : v > 0 ? $"YANG {v}" : "BALANCED 0";
            notes.Add($"Yin & Yang: the Balance went from YIN {-Math.Min(0, bal.Min())} to YANG {Math.Max(0, bal.Max())} and ended at {End(bal.Last())}; it started {rounds} round{(rounds == 1 ? "" : "s")} balanced (-1..+1).");
        }
        var notesEv = rec.Events.Where(e => e.Notes != null).ToList();
        if (notesEv.Count > 0)
            notes.Add($"Song & Chorus: the most Notes were {notesEv.Max(e => e.Notes![0])} in your Song and {notesEv.Max(e => e.Notes![1])} in the enemy's.");
        return notes.Count == 0 ? null : new SeriesReport { Notes = notes };
    }

    // ================================================================== compare two logs

    public ComparisonResult Compare(string olderText, string newerText)
    {
        var a = LogParser.Parse(olderText);
        var b = LogParser.Parse(newerText);
        var res = new ComparisonResult { OlderSavedAt = a.SavedAt, NewerSavedAt = b.SavedAt, OlderResult = a.Result, NewerResult = b.Result };
        if (!a.HasData || !b.HasData)
        {
            res.Notes.Add("Both logs need the data block (saved by the game since 17 Dec 2026) to compare their numbers.");
            return res;
        }
        var older = a.You.Talents.Select(t => ("you", t)).Concat(a.Enemy.Talents.Select(t => ("enemy", t))).ToList();
        var newer = b.You.Talents.Concat(b.Enemy.Talents).ToList();
        foreach (var (side, t) in older)
        {
            var n = newer.FirstOrDefault(x => x.ClassName == t.ClassName);
            if (n == null) continue;
            var fields = Diff(t.Fields, n.Fields, Directions(n.Better != null ? n : t, null));
            bool renamed = n.Name != t.Name;
            if (fields.Count == 0 && !renamed) continue;
            if (res.Talents.Any(x => x.ClassName == t.ClassName)) continue;
            res.Talents.Add(new TalentChange
            {
                Side = side, Talent = t.Name ?? "?", ClassName = t.ClassName, Status = renamed ? "renamed" : "changed",
                NowName = renamed ? n.Name : null, Fields = fields, Summary = Summary(fields),
            });
        }
        res.Rules = Diff(a.Data?.Balance, b.Data?.Balance);
        if (res.Talents.Count == 0) res.Notes.Add("The talents both battles share have the same numbers.");
        foreach (var (label, sa, sb) in new[] { ("Your", a.You, b.You), ("The enemy's", a.Enemy, b.Enemy) })
        {
            if (sa.Name != sb.Name) { res.Notes.Add($"{label} card is different ({sa.Name} -> {sb.Name})."); continue; }
            var diffs = new List<string>();
            foreach (var key in new[] { "maxHp", "atk", "def", "spd" })
                if (sa.Start.TryGetValue(key, out var x) && sb.Start.TryGetValue(key, out var y) && Math.Abs(x - y) > 0.5) diffs.Add($"{key} {F(x)} -> {F(y)}");
            if (diffs.Count > 0) res.Notes.Add($"{label} stats changed: {string.Join(", ", diffs)}.");
        }
        return res;
    }
}
