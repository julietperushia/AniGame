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
    public BattleAnalyzer(GameDataService data) { this.data = data; }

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
        r.You = Side(rec, rec.You);
        r.Enemy = Side(rec, rec.Enemy);
        r.Timeline = Timeline(rec);
        r.TurningPoint = Turning(rec, r);
        r.Changes = Changes(rec, r);
        r.Reasons = Reasons(rec, r).OrderByDescending(x => x.Weight).ToList();
        r.Verdict = Verdict(rec, r);
        r.Suggestions = Suggestions(rec, r);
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
        if (rec.Events.LastOrDefault(e => e.Hp != null) is { Hp: { } hp }) rep.MaxHp = me == "player" ? hp[1] : hp[3];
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
        return rep;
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
        if (you.Attacks >= 3 && foe.Attacks >= 3 && Math.Abs(you.CritRate - foe.CritRate) >= 10)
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
        if (you.Attacks >= 3 && foe.Attacks >= 3 && Math.Abs(yAvoid - fAvoid) >= 12)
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
        int fieldYou = rec.Events.Where(e => e.Type == "Damage" && e.Target == "player" && Source(e) == "field").Sum(e => e.Amount);
        int fieldFoe = rec.Events.Where(e => e.Type == "Damage" && e.Target == "enemy" && Source(e) == "field").Sum(e => e.Amount);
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

        // 10. talents that worked the most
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

        // talents that counter how the enemy fought
        var have = new HashSet<string>(rec.You.Talents.Select(t => t.Name ?? ""), StringComparer.OrdinalIgnoreCase);
        var picks = new List<(string talent, string why)>();
        double foeTotal = Math.Max(1, foe.DamageDealt);
        double share(params string[] k) => k.Sum(x => foe.DamageByKind.GetValueOrDefault(x)) / foeTotal;
        if (share("Normal", "Critical") >= 0.6) { picks.Add(("Endurance", "most of its damage came from normal attacks")); picks.Add(("Thorns", "its normal attacks hurt it back")); }
        if (foe.CritRate >= 25 || (foe.BiggestHit != null && you.MaxHp > 0 && foe.BiggestHit.Amount > you.MaxHp * 0.2))
            picks.Add(("Ironclad", foe.CritRate >= 25 ? $"its crits ({Pc(foe.CritRate)} of its hits) can't take a big slice of your HP" : $"its biggest hit took {Pc(100.0 * foe.BiggestHit!.Amount / Math.Max(1, you.MaxHp))} of your HP"));
        if (share("Burn", "Poison", "Bleed") >= 0.25) picks.Add(("Purify", "cleanses its Burn / Poison / Bleed"));
        if (share("Skill", "True") >= 0.35) { picks.Add(("Mirror Coat", "cuts and reflects skill and true damage")); picks.Add(("Restricted Instinct", "silences its active talent")); }
        if (share("Reflect") >= 0.2) picks.Add(("Shatter Shield", "the enemy's Endurance reflect and Thorns can't hurt you"));
        double fHeal = foe.MaxHp > 0 ? (double)foe.Healing / foe.MaxHp : 0;
        if (fHeal >= 0.2) { picks.Add(("Rot", $"it healed {Pc(fHeal * 100)} of its max HP")); picks.Add(("Blaze", "Burn cuts its healing too")); }
        if (you.TurnsSkipped.Values.Sum() >= 2) picks.Add(("Purify", "you lost turns to Stun / Freeze / Sleep"));
        double ya = you.Stats.GetValueOrDefault("atk"), fa = foe.Stats.GetValueOrDefault("atk");
        if (ya > 0 && fa > ya * 1.2) picks.Add(("Grievous Limiter", $"its ATK was {(fa / ya - 1) * 100:0}% higher than yours"));
        if (foe.Stats.GetValueOrDefault("spd") > you.Stats.GetValueOrDefault("spd") * 1.1 && rec.Rounds <= 8) picks.Add(("Frostbite", "slows the faster enemy and can Freeze it"));
        if (you.DamageDealt < foe.DamageDealt * 0.6 && foe.Stats.GetValueOrDefault("def") > ya * 0.5) { picks.Add(("Breaker DEF", "its DEF blunted your hits")); picks.Add(("Piercing Edge", "your attacks ignore part of its DEF")); }
        if (foe.Healing > 0 && foe.Stats.GetValueOrDefault("maxHp") > you.Stats.GetValueOrDefault("maxHp") * 1.3) picks.Add(("Piercing Edge", "it had much more HP to chew through"));
        int shown = 0;
        foreach (var (talent, why) in picks.DistinctBy(p => p.talent))
        {
            if (have.Contains(talent)) continue;
            var cur = data.Found ? data.FindByName(talent) : null;
            if (data.Found && cur == null) continue; // not in the game any more
            list.Add(new Suggestion { Kind = "talent", Title = $"Try {cur?.Name ?? talent}", Detail = char.ToUpper(why[0]) + why[1..] + (cur?.Description != null ? $". ({FirstSentences(cur.Description)})" : ".") });
            if (++shown >= 4) break;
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
                var fields = Diff(t.Fields, cur.Fields);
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
              "Buff / nerf is a guess from each number's name.";
        return ch;
    }

    /// <summary>Numbers that differ between a battle's saved fields and another set (now, or a newer battle).</summary>
    public static List<FieldChange> Diff(Dictionary<string, JsonElement>? then, Dictionary<string, string> now)
    {
        var list = new List<FieldChange>();
        if (then == null) return list;
        foreach (var kv in then)
        {
            if (!now.TryGetValue(kv.Key, out var nowText)) continue;
            string thenText = kv.Value.ValueKind == JsonValueKind.String ? kv.Value.GetString() ?? "" : kv.Value.ToString();
            list.AddRange(Compare(kv.Key, thenText, nowText));
        }
        return list;
    }

    public static List<FieldChange> Diff(Dictionary<string, JsonElement>? then, Dictionary<string, JsonElement>? now) =>
        Diff(then, now?.ToDictionary(kv => kv.Key, kv => kv.Value.ValueKind == JsonValueKind.String ? kv.Value.GetString() ?? "" : kv.Value.ToString()) ?? new());

    static IEnumerable<FieldChange> Compare(string field, string thenText, string nowText)
    {
        thenText = Unbool(thenText); nowText = Unbool(nowText);
        bool a = double.TryParse(thenText, NumberStyles.Float, Inv, out double tv), b = double.TryParse(nowText, NumberStyles.Float, Inv, out double nv);
        if (a && b)
        {
            if (Math.Abs(tv - nv) <= 1e-4 * Math.Max(1, Math.Abs(tv))) yield break;
            string dir = nv > tv ? "higher" : "lower";
            yield return new FieldChange { Field = field, Then = Num(tv), Now = Num(nv), Direction = dir, Effect = Effect(field, nv > tv) };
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
            var fields = Diff(t.Fields, n.Fields);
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
