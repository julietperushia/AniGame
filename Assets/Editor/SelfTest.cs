using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Release self-test (Dec 2026), bridge "selftest[:quick]" or Tools > AniGame > Run Self-Test. Happy and worst cases:
/// game data (every talent: asset, text, icon, group, series), descriptions at every rarity, the battle engine (every talent
/// 1v1 and 3v3, every talent pair on one God card, boss fights, extreme stats) with the fighters' state checked after every
/// turn (HP, shields, mana, stacks, stats, orbits, no NaN, no exceptions, the battle always ends), the buffs / debuffs drawn on
/// cards (each one on and off, everything at once, Attacking Shield's sideways card) and the save text round trip.
/// Nothing is saved: battles are headless and the card pictures live in a preview scene. Report: Logs/AniGameBridge/selftest.txt.
/// </summary>
public static class SelfTest
{
    class Report
    {
        public int pass, fail;
        public readonly StringBuilder sb = new StringBuilder();
        public readonly List<string> fails = new List<string>();
        readonly Dictionary<string, int> failCount = new Dictionary<string, int>();
        public void Section(string s) => sb.AppendLine("\n== " + s);
        public void Check(string name, bool ok, string detail = "")
        {
            if (ok) { pass++; return; }
            fail++;
            failCount.TryGetValue(name, out int n);
            failCount[name] = n + 1;
            if (n < 3) { string line = $"FAIL {name}{(string.IsNullOrEmpty(detail) ? "" : ": " + detail)}"; fails.Add(line); sb.AppendLine("  " + line); }
        }
        public void Note(string s) => sb.AppendLine("  " + s);
    }

    static int logErrors;
    static readonly List<string> errorSamples = new List<string>();
    static void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (msg.Contains("Visual Scripting")) return; // a package warning unrelated to the game
        logErrors++;
        if (errorSamples.Count < 12) errorSamples.Add(msg.Split('\n')[0] + (stack != null ? " @ " + stack.Split('\n').FirstOrDefault() : ""));
    }

    [MenuItem("Tools/AniGame/Run Self-Test")]
    static void Menu() => Debug.Log("[AniGame] " + Run(""));

    public static string Run(string arg)
    {
        bool quick = (arg ?? "").Trim().ToLowerInvariant() == "quick";
        var r = new Report();
        var t0 = DateTime.Now;
        logErrors = 0;
        errorSamples.Clear();
        Application.logMessageReceived += OnLog;
        try
        {
            Step(r, "Game data", () => Data(r));
            Step(r, "Descriptions", () => Descriptions(r));
            Step(r, "Series rules (Poker Hand scoring, Alchemy brewing, Underdog, Overflow, Adaptation, Ricochet)", () => SeriesRules(r));
            Step(r, "Battles 1v1 (every talent)", () => Battles1v1(r, quick));
            Step(r, "Battles 1v1 (every talent pair on one God card)", () => Pairs(r, quick));
            Step(r, "Battles 3v3", () => Battles3v3(r, quick));
            Step(r, "Boss fights (team vs one card acting 3 times)", () => Boss(r, quick));
            Step(r, "Extreme stats", () => Extremes(r));
            Step(r, "Buffs and debuffs drawn on cards", () => StatusVisuals(r));
            Step(r, "Save text round trip", () => SaveText(r));
        }
        finally { Application.logMessageReceived -= OnLog; }
        r.Section("Errors logged during the test");
        r.Check("no errors or exceptions logged", logErrors == 0, $"{logErrors}: {string.Join(" | ", errorSamples)}");
        string head = $"selftest{(quick ? " (quick)" : "")}: {r.pass} passed, {r.fail} failed in {(DateTime.Now - t0).TotalSeconds:0.0}s";
        string text = head + "\n" + r.sb;
        try
        {
            string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "Logs", "AniGameBridge");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "selftest.txt"), text);
        }
        catch (Exception ex) { Debug.LogWarning("selftest: could not write the report: " + ex.Message); }
        return head + (r.fails.Count > 0 ? "\n" + string.Join("\n", r.fails.Take(40)) : "") + "\nFull report: Logs/AniGameBridge/selftest.txt";
    }

    static void Step(Report r, string name, Action a)
    {
        r.Section(name);
        int before = r.fail, errBefore = logErrors;
        var t = DateTime.Now;
        NoteStats(new Report()); // clears the battle counters
        try { a(); NoteStats(r); }
        catch (Exception ex) { r.Check(name + " ran", false, ex.GetType().Name + ": " + ex.Message + " @ " + ex.StackTrace?.Split('\n').FirstOrDefault()); }
        r.Note($"{(r.fail == before ? "ok" : (r.fail - before) + " failure(s)")}, {logErrors - errBefore} error log(s), {(DateTime.Now - t).TotalSeconds:0.0}s");
    }

    // ---------------------------------------------------------------- data

    static List<Talent> Talents() => TeamSimulator.AllTalents();

    static void Data(Report r)
    {
        var db = CardDatabase.Instance;
        r.Check("card database found", db != null);
        if (db == null) return;
        var assets = AssetDatabase.FindAssets("t:Talent").Select(g => AssetDatabase.LoadAssetAtPath<Talent>(AssetDatabase.GUIDToAssetPath(g))).Where(t => t != null).ToList();
        var inDb = new HashSet<Talent>(db.talents.Where(t => t != null));
        var theme = UITheme.Instance;
        var types = TypeCache.GetTypesDerivedFrom<Talent>().Where(t => !t.IsAbstract && !t.IsGenericType).ToList();
        r.Check("every talent class has an asset", types.All(ty => assets.Any(a => a.GetType() == ty)),
                string.Join(", ", types.Where(ty => !assets.Any(a => a.GetType() == ty)).Select(ty => ty.Name)));
        var names = new HashSet<string>();
        foreach (var t in assets)
        {
            string n = t.DisplayName;
            r.Check("talent has a name", !string.IsNullOrWhiteSpace(n), t.name);
            r.Check("talent names are unique", names.Add(n), n);
            r.Check("talent is in the card database", inDb.Contains(t), n);
            r.Check("talent description matches its numbers", !t.autoDescription || t.DescriptionInSync, n);
            r.Check("talent has a Library group", TalentCatalogHas(t), n);
            r.Check("talent has an icon", theme == null || theme.TalentIcon(t) != null, n);
            if (t.Series != TalentSeries.None) r.Check("series talent's series has rules", !string.IsNullOrEmpty(SeriesInfo.Rules(t.Series)), $"{n} ({t.Series})");
            foreach (var f in t.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType == typeof(float))
                {
                    float v = (float)f.GetValue(t);
                    r.Check("talent numbers are finite", !float.IsNaN(v) && !float.IsInfinity(v), $"{n}.{f.Name}={v}");
                    r.Check("talent numbers are not negative", v >= 0f || f.Name.ToLowerInvariant().Contains("offset"), $"{n}.{f.Name}={v}");
                }
                else if (f.FieldType == typeof(int))
                {
                    int v = (int)f.GetValue(t);
                    r.Check("talent whole numbers are not negative", v >= 0, $"{n}.{f.Name}={v}");
                }
            }
            if (t is IOrbitTalent ot) r.Check("planet orbit is at least 1 round", ot.OrbitRounds >= 1, n);
        }
        foreach (TalentSeries s in Enum.GetValues(typeof(TalentSeries)))
        {
            if (s == TalentSeries.None) continue;
            r.Check("series has a name and colour", !string.IsNullOrEmpty(Talent.SeriesName(s)) && Talent.SeriesColor(s) != "FFFFFF", s.ToString());
            r.Check("series has 2+ talents", SeriesInfo.Members(s).Count >= 2, s.ToString());
        }
        foreach (var name in StatusFxSprites)
            r.Check("status effect picture exists (Resources/StatusFx)", CardStatusFx.Get(name) != null, name);
        var bank = SoundBank.Instance;
        r.Check("sound bank exists", bank != null);
        if (bank != null)
            foreach (var id in new[] { "buff_gain", "debuff", "block", "shield_break", "heal", "skill", "awaken", "chains", "card_play" })
                r.Check("sound bank has the battle sound (Alchemy pack, local only)", bank.Sfx(id, out _, out _), id);
        r.Note($"{assets.Count} talent assets, {inDb.Count} in the database");
    }

    static readonly string[] StatusFxSprites =
    {
        "fx_shield", "fx_glowframe_9s", "fx_mote", "fx_bubble", "fx_drop", "fx_star", "fx_plus", "fx_frost", "fx_chain", "fx_smoke",
        "fx_spiral", "fx_runes", "fx_reticle", "fx_sheen", "fx_ring_back", "fx_ring_front", "fx_cloud", "fx_hexplate",
        "fx_flame_0", "fx_flame_1", "fx_flame_2", "fx_flame_3", "fx_flame_4", "fx_flame_5", "fx_flame_6", "fx_flame_7",
        "fx_card", "fx_suit_s", "fx_suit_h", "fx_suit_d", "fx_suit_c", "fx_ing_metalloids", "fx_ing_minerals", "fx_ing_pigments", "fx_flask",
    };

    static bool TalentCatalogHas(Talent t)
    {
        var field = typeof(TalentCatalog).GetField("byClass", BindingFlags.NonPublic | BindingFlags.Static);
        return field != null && field.GetValue(null) is Dictionary<string, TalentCategory> d && d.ContainsKey(t.GetType().Name);
    }

    static void Descriptions(Report r)
    {
        foreach (var t in Talents())
            foreach (CardRarity rarity in Enum.GetValues(typeof(CardRarity)))
            {
                string d = Talent.PlainText(t.DescriptionFor(rarity));
                r.Check("description is filled in", d.Length > 10, t.DisplayName);
                r.Check("description has no broken numbers", !d.Contains("NaN") && !d.Contains("Infinity") && !d.Contains("{") && !d.Contains("}"), $"{t.DisplayName} ({rarity}): {d}");
                string team = Talent.PlainText(t.DescriptionFor(GameRules.TalentPower(GameRules.Tier(rarity)), true));
                string solo = Talent.PlainText(t.DescriptionFor(GameRules.TalentPower(GameRules.Tier(rarity)), false));
                r.Check("battle descriptions (1v1 / 3v3) are filled in", team.Length > 10 && solo.Length > 10, t.DisplayName);
            }
    }

    // ---------------------------------------------------------------- series rules (exact cases)

    static int C(string card) // "As", "10h", "Kd", "2c"
    {
        string rank = card.Substring(0, card.Length - 1);
        int r = Array.IndexOf(new[] { "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A" }, rank);
        int s = "shdc".IndexOf(card[card.Length - 1]);
        return s * 13 + r;
    }

    static List<int> Hand(string cards) => cards.Split(' ').Where(x => x.Length > 0).Select(C).ToList();

    static T Find<T>() where T : Talent => CardDatabase.Instance != null ? CardDatabase.Instance.talents.OfType<T>().FirstOrDefault() : null;

    static void SeriesRules(Report r)
    {
        // Poker Hand: every hand, with and without the Joker, and short hands (All In)
        var cases = new (string cards, bool joker, PokerRank want)[]
        {
            ("As Ks Qs Js 10s", false, PokerRank.RoyalFlush), ("9h 8h 7h 6h 5h", false, PokerRank.StraightFlush),
            ("Ah 2s 3d 4c 5h", false, PokerRank.Straight), ("10h Js Qd Kc Ah", false, PokerRank.Straight), ("Kh Ks Kd Kc 2h", false, PokerRank.FourOfAKind),
            ("Kh Ks Kd 2c 2h", false, PokerRank.FullHouse), ("2h 5h 9h Jh Kh", false, PokerRank.Flush), ("7h 7s Kd 4c 2h", false, PokerRank.OnePair),
            ("7h 7s 3d 3c Kh", false, PokerRank.TwoPair), ("7h 7s 7d 3c Kh", false, PokerRank.ThreeOfAKind), ("2h 5s 9d Jc Kh", false, PokerRank.HighCard),
            ("Qh Ks Ad 2c 3h", false, PokerRank.HighCard), // no wrap-around straight
            ("Kh Ks Kd Kc", true, PokerRank.FiveOfAKind), ("9h 8h 7h 6h", true, PokerRank.StraightFlush), ("Ah Kh Qh Jh", true, PokerRank.RoyalFlush),
            ("2h 7s 9d Kc", true, PokerRank.OnePair), ("Kh Ks 2d 2c", true, PokerRank.FullHouse), ("", true, PokerRank.HighCard),
            ("Kh Ks", false, PokerRank.OnePair), ("Kh", false, PokerRank.HighCard), ("Kh Ks Kd", false, PokerRank.ThreeOfAKind), ("", false, PokerRank.HighCard),
        };
        foreach (var c in cases)
        {
            var got = PokerHand.Evaluate(Hand(c.cards), c.joker);
            r.Check("Poker Hand scores the hand right", got == c.want, $"[{c.cards}]{(c.joker ? " + Joker" : "")}: {got}, want {c.want}");
        }
        float[] scores = { 1.5f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 10f, 15f };
        for (int i = 0; i < scores.Length; i++)
            r.Check("Poker Hand score table", Mathf.Approximately(PokerHand.Score((PokerRank)i), scores[i]), $"{(PokerRank)i}: {PokerHand.Score((PokerRank)i)}");
        r.Check("Four of a Kind turns 1000 damage into 5000", Mathf.RoundToInt(1000f * (1f + PokerHand.BonusPerScore(null) * PokerHand.Score(PokerRank.FourOfAKind))) == 5000);
        var kept = PokerHand.BestOf(Hand("Kh Ks Kd 4c Kc Ah"), false, 5);
        r.Check("Dealer keeps the best 5 cards (KKK + K, throws a low card)", PokerHand.Evaluate(kept, false) == PokerRank.FourOfAKind && kept.Contains(C("Ah")) && !kept.Contains(C("4c")),
                string.Join(",", kept));
        kept = PokerHand.BestOf(Hand("Kh Ks Ah Kd Kc"), false, 4);
        r.Check("Dealer with a Joker keeps the 4 best cards (the four Kings)", kept.Count == 4 && !kept.Contains(C("Ah")), string.Join(",", kept));

        var rng = new System.Random(77);
        var dealer = Find<Dealer>();
        var allIn = Find<AllIn>();
        var joker = Find<Joker>();
        if (dealer != null && allIn != null && joker != null)
        {
            var a = Card(CardRarity.Common, CardElement.Neutral, rng, allIn, joker);
            var b = Card(CardRarity.Common, CardElement.Neutral, rng);
            var e = new BattleEngine(a, b, 5);
            e.Begin();
            r.Check("Joker: the hand starts with the Joker", a.pokerJoker && PokerHand.Count(a) == 1, $"count {PokerHand.Count(a)}");
            PokerHand.Play(a, true);
            r.Check("All In: an empty hand still counts as One Pair (+100%)", Mathf.Approximately(a.pokerBonus, PokerHand.BonusPerScore(a) * 2f), $"bonus {a.pokerBonus}");
            r.Check("All In: the Joker stays in the hand", a.pokerJoker && PokerHand.Count(a) == 1);
            a.pokerBonus = 3f;
            PokerHand.Play(a, true);
            r.Check("a weaker hand keeps the bigger waiting bonus", Mathf.Approximately(a.pokerBonus, 3f), $"bonus {a.pokerBonus}");
            var d = Card(CardRarity.Common, CardElement.Neutral, rng, dealer);
            var e2 = new BattleEngine(d, Card(CardRarity.Common, CardElement.Neutral, rng), 6);
            e2.Begin();
            for (int i = 0; i < 40; i++) PokerHand.Deal(d, 1, "test");
            r.Check("a hand never holds more than 5 cards, nor the same card twice", d.pokerHand.Count < 5 && d.pokerHand.Distinct().Count() == d.pokerHand.Count, string.Join(",", d.pokerHand));
        }

        // Alchemy: every kind of brew
        var met = Find<Metalloids>();
        var min = Find<Minerals>();
        var pig = Find<Pigments>();
        var stone = Find<PhilosophersStone>();
        if (met != null && min != null && pig != null && stone != null)
        {
            CardRuntime Alch() { var x = Card(CardRarity.Common, CardElement.Neutral, rng, met, min, pig, stone); var en = new BattleEngine(x, Card(CardRarity.Common, CardElement.Neutral, rng), 8); en.Begin(); return x; }
            var x1 = Alch();
            int shield0 = x1.shield;
            Alchemy.Gain(x1, Ingredient.Metalloids, "test", 3);
            int want = Mathf.RoundToInt(x1.maxHealth * met.shield3 * x1.PowerOf(met));
            r.Check("3 Metalloids brew the strong barrier (12%)", x1.shield - shield0 == want && x1.pouch.Count == 0, $"barrier +{x1.shield - shield0}, want {want}");
            var x2 = Alch();
            Alchemy.Gain(x2, Ingredient.Metalloids, "test", 2);
            Alchemy.Gain(x2, Ingredient.Minerals, "test");
            r.Check("2 Metalloids + 1 Minerals: the 6% barrier and the weak Minerals Potion (+10%, no Burn)",
                    x2.shield == Mathf.RoundToInt(x2.maxHealth * met.shield2 * x2.PowerOf(met)) && Mathf.Approximately(x2.mineralsBoost, min.boost1 * x2.PowerOf(min)) && x2.mineralsBurn == min.burn1,
                    $"barrier {x2.shield}, boost {x2.mineralsBoost}, burn {x2.mineralsBurn}");
            var x3 = Alch();
            Alchemy.Gain(x3, Ingredient.Minerals, "test", 3);
            r.Check("3 Minerals: +40% and 2 Burn on the next attack", Mathf.Approximately(x3.mineralsBoost, min.boost3 * x3.PowerOf(min)) && x3.mineralsBurn == min.burn3);
            var x4 = Alch();
            x4.pigmentBusy = true; // keep the attacks waiting so they can be counted
            Alchemy.Gain(x4, Ingredient.Pigments, "test", 3);
            r.Check("3 Pigments: 4 attacks at once", x4.pigmentAttacks == pig.attacks3, $"{x4.pigmentAttacks}");
            var x5 = Alch();
            x5.health = x5.maxHealth / 2;
            x5.burnStacks = 2; x5.poisonStacks = 1; x5.isStunned = true;
            int hp = x5.health;
            Alchemy.Gain(x5, Ingredient.Metalloids, "test"); Alchemy.Gain(x5, Ingredient.Minerals, "test"); Alchemy.Gain(x5, Ingredient.Pigments, "test");
            r.Check("3 different ingredients brew an Elixir: every debuff removed and a heal", x5.burnStacks == 0 && x5.poisonStacks == 0 && !x5.isStunned && x5.health > hp,
                    $"burn {x5.burnStacks} poison {x5.poisonStacks} stun {x5.isStunned} hp {hp}->{x5.health}");
            var x6 = Alch();
            Alchemy.Gain(x6, Ingredient.Metalloids, "test"); Alchemy.Gain(x6, Ingredient.Minerals, "test");
            x6.burnStacks = 1;
            stone.Activate(x6, x6.opponent);
            r.Check("Philosopher's Stone with 2 different ingredients adds the third kind (an Elixir)", x6.pouch.Count == 0 && x6.burnStacks == 0, $"pouch {x6.pouch.Count}, burn {x6.burnStacks}");
            var x7 = Alch();
            Alchemy.Gain(x7, Ingredient.Pigments, "test", 2);
            x7.pigmentBusy = true;
            stone.Activate(x7, x7.opponent);
            r.Check("Philosopher's Stone with 2 of the same adds a third one (the strong potion)", x7.pouch.Count == 0 && x7.pigmentAttacks == pig.attacks3, $"pouch {x7.pouch.Count}, attacks {x7.pigmentAttacks}");
            var x8 = Alch();
            x8.pigmentBusy = true;
            stone.Activate(x8, x8.opponent);
            r.Check("Philosopher's Stone with an empty pouch adds 2 of the same ingredient", x8.pouch.Count == 2 && x8.pouch[0] == x8.pouch[1], $"pouch {string.Join(",", x8.pouch)}");
        }

        // Underdog: the example from the design (ATK 100 / DEF 100 against ATK 200 / DEF 400 -> 30% of the 300 DEF lead as ATK)
        var und = Find<Underdog>();
        if (und != null)
        {
            var a = Card(CardRarity.Common, CardElement.Neutral, rng, und);
            var b = Card(CardRarity.Common, CardElement.Neutral, rng);
            a.attack = a.baseAttack = 100; a.defense = a.baseDefense = 100;
            b.attack = b.baseAttack = 200; b.defense = b.baseDefense = 400;
            new BattleEngine(a, b, 9).Begin();
            int want = Mathf.RoundToInt(300 * a.underdogShare);
            r.Check("Underdog: the bigger lead (DEF) gives ATK", a.underdogAtk == want && a.underdogDef == 0, $"+{a.underdogAtk} ATK +{a.underdogDef} DEF, want +{want} ATK");
            var c = Card(CardRarity.Common, CardElement.Neutral, rng, und);
            var dd = Card(CardRarity.Common, CardElement.Neutral, rng);
            c.attack = c.baseAttack = 100; c.defense = c.baseDefense = 100;
            dd.attack = dd.baseAttack = 500; dd.defense = dd.baseDefense = 50;
            new BattleEngine(c, dd, 9).Begin();
            r.Check("Underdog: an ATK lead gives DEF", c.underdogDef == Mathf.RoundToInt(400 * c.underdogShare) && c.underdogAtk == 0, $"+{c.underdogAtk} ATK +{c.underdogDef} DEF");
            var f = Card(CardRarity.Common, CardElement.Neutral, rng, und);
            var g = Card(CardRarity.Common, CardElement.Neutral, rng);
            f.attack = f.baseAttack = 300; f.defense = f.baseDefense = 300;
            g.attack = g.baseAttack = 100; g.defense = g.baseDefense = 100;
            new BattleEngine(f, g, 9).Begin();
            r.Check("Underdog: no lead, no bonus", f.underdogAtk == 0 && f.underdogDef == 0);
        }

        // Overflow: healing at full HP becomes a barrier, up to the cap
        var ov = Find<Overflow>();
        if (ov != null)
        {
            var a = Card(CardRarity.Common, CardElement.Neutral, rng, ov);
            int ls = a.lifesteal;
            var en = new BattleEngine(a, Card(CardRarity.Common, CardElement.Neutral, rng), 10);
            en.Begin();
            r.Check("Overflow: ALLIES' lifesteal goes up", a.lifesteal > ls, $"{ls} -> {a.lifesteal}");
            a.health = a.maxHealth;
            a.shield = 0;
            a.Heal(100);
            r.Check("Overflow: healing at full HP becomes a barrier (80%)", a.shield == Mathf.Min(Mathf.RoundToInt(100 * a.overflowShare), Mathf.RoundToInt(a.maxHealth * a.overflowCap)), $"barrier {a.shield}");
            a.Heal(a.maxHealth * 10);
            r.Check("Overflow: the barrier stops at the cap", a.shield == Mathf.Max(1, Mathf.RoundToInt(a.maxHealth * a.overflowCap)), $"barrier {a.shield}, cap {a.maxHealth * a.overflowCap:0}");
        }

        // Adaptation: stacks per element, capped
        var ad = Find<Adaptation>();
        if (ad != null)
        {
            var a = Card(CardRarity.Common, CardElement.Neutral, rng, ad);
            new BattleEngine(a, Card(CardRarity.Common, CardElement.Neutral, rng), 11).Begin();
            for (int i = 0; i < 9; i++) Adaptation.AddStack(a, CardElement.Fire, "test");
            Adaptation.AddStack(a, CardElement.Water, "test");
            r.Check("Adaptation: stacks stop at the max per element", a.adaptStacks[(int)CardElement.Fire] == ad.maxStacks && a.adaptStacks[(int)CardElement.Water] == 1,
                    $"Fire x{a.adaptStacks[(int)CardElement.Fire]}, Water x{a.adaptStacks[(int)CardElement.Water]}");
        }

        // ---- 25 Dec 2026 changes: Prism Shift one card per cast, Venus 40%, Elemental Fury's allies, Talent Orb modes
        var prism = Find<PrismShift>();
        if (prism != null)
        {
            var a = Card(CardRarity.God, CardElement.Neutral, rng, prism);
            var b = Card(CardRarity.God, CardElement.Water, rng);
            new BattleEngine(a, b, 13).Begin();
            prism.Activate(a, b);
            r.Check("Prism Shift 1v1: the first cast changes only THIS CARD", a.element != CardElement.Neutral && b.element == CardElement.Water, $"{a.element} / {b.element}");
            var mine = a.element;
            prism.Activate(a, b);
            r.Check("Prism Shift 1v1: the next cast keeps THIS CARD's element and the enemy is (or turns into) what it beats", a.element == mine && ElementSystem.GetElementMultiplier(a.element, b.element) > 1f,
                    $"{a.element} / {b.element}");
            var ta = Team("A", rng, new[] { prism }, new Talent[0], new Talent[0]);
            var tb = Team("B", rng, new Talent[0], new Talent[0], new Talent[0]);
            foreach (var m in ta.members) { m.element = CardElement.Neutral; m.elementLocked = false; }
            var mixed = new[] { CardElement.Fire, CardElement.Water, CardElement.Rock };
            for (int k = 0; k < tb.members.Count; k++) { tb.members[k].element = mixed[k % 3]; tb.members[k].elementLocked = false; }
            new BattleEngine(ta, tb, 14).Begin();
            var order = new List<string>();
            for (int i = 0; i < 6; i++)
            {
                var beforeA = ta.members.Select(m => m.element).ToList();
                var beforeB = tb.members.Select(m => m.element).ToList();
                ta.currentMember = ta.members[0];
                prism.Activate(ta, tb);
                int changedA = ta.members.Where((m, k) => m.element != beforeA[k]).Count(), changedB = tb.members.Where((m, k) => m.element != beforeB[k]).Count();
                order.Add(changedA == 1 ? "A" + ta.members.FindIndex(m => m.element != beforeA[ta.members.IndexOf(m)]) : changedB == 1 ? "E" : changedA + changedB == 0 ? "-" : "?");
            }
            bool startsWithUs = order.Take(3).SequenceEqual(new[] { "A0", "A1", "A2" });
            bool thenEnemies = order.Skip(3).All(x => x == "E" || x == "-") && order.Skip(3).Contains("E");
            bool allTurned = tb.members.All(m => m.element == tb.members[0].element) && ElementSystem.GetElementMultiplier(ta.members[0].element, tb.members[0].element) > 1f;
            r.Check("Prism Shift 3v3: one card per cast, THIS CARD first, then the allies, then the enemies", startsWithUs && thenEnemies && allTurned,
                    $"{string.Join(",", order)}; enemies {string.Join("/", tb.members.Select(m => m.element))}");
        }
        var venus = Find<Venus>();
        if (venus != null)
        {
            int burns = 0, trials = 600;
            for (int i = 0; i < trials; i++)
            {
                var a = Card(CardRarity.Common, CardElement.Neutral, rng, venus);
                var b = Card(CardRarity.Common, CardElement.Neutral, rng);
                new BattleEngine(a, b, 100 + i).Begin();
                venus.Activate(a, b);
                SolarSystem.CloudBreaks(a);
                if (b.burnStacks > 0) burns++;
            }
            float rate = burns / (float)trials;
            r.Check("Venus: the broken cloud burns about 40% of the time", Mathf.Abs(rate - venus.burnChance) < 0.08f, $"{rate * 100f:0}% of {trials}");
        }
        var fury = Find<ElementalFury>();
        if (fury != null)
        {
            var ta = Team("A", rng, new[] { fury }, new Talent[0], new Talent[0]);
            var tb = Team("B", rng, new Talent[0], new Talent[0], new Talent[0]);
            foreach (var m in ta.members) { m.element = CardElement.Fire; m.elementLocked = true; }
            foreach (var m in tb.members) { m.element = CardElement.Tree; m.elementLocked = true; m.evasion = 0; }
            tb.evasion = 0;
            var e = new BattleEngine(ta, tb, 15);
            e.Begin();
            float full = fury.burnPercent * ta.PowerOf(fury);
            e.PotionAttack(ta, tb, ta.members[1], 1f); // a teammate's hit
            r.Check("Elemental Fury 3v3: a teammate's advantage hit burns at 50%", tb.burnStacks > 0 && Mathf.Abs(tb.burnPercent - full * fury.allyStrength) < 0.0005f, $"stacks {tb.burnStacks}, {tb.burnPercent:0.####} (full {full:0.####})");
            e.PotionAttack(ta, tb, ta.members[0], 1f); // THIS CARD's hit
            r.Check("Elemental Fury 3v3: THIS CARD's hit makes the Burn the full one", Mathf.Abs(tb.burnPercent - full) < 0.0005f, $"{tb.burnPercent:0.####}");
            e.PotionAttack(ta, tb, ta.members[2], 1f);
            r.Check("Elemental Fury 3v3: a weaker one doesn't replace the stronger Burn", Mathf.Abs(tb.burnPercent - full) < 0.0005f || tb.burnStacks == 0, $"{tb.burnPercent:0.####}");
        }
        {
            var db = CardDatabase.Instance;
            var god = new CardInstance { uid = 9, rarity = CardRarity.God, build = new BuildData { talent = "Venus", talent2 = "Overload ATK" } };
            var modes = PlayerProfile.TalentRerollOptions(god, god.build).Select(o => o.mode).ToList();
            r.Check("Talent Orb (God, Venus + Overload ATK): random, keep either, Venus's series, Overload's species",
                    modes.SequenceEqual(new[] { TalentRerollMode.Random, TalentRerollMode.KeepFirst, TalentRerollMode.KeepSecond, TalentRerollMode.SeriesFirst, TalentRerollMode.SpeciesSecond }),
                    string.Join(",", modes));
            var opts = PlayerProfile.TalentRerollOptions(god, god.build);
            r.Check("Talent Orb: Random costs 1 orb, the others 2", opts[0].orbs == 1 && opts.Skip(1).All(o => o.orbs == 2));
            var venusT = db.FindTalent("Venus");
            var pool = PlayerProfile.SeriesPool(db, venusT, true);
            r.Check("Talent Orb: Venus's series pool = the other ACTIVE Solar System talents", pool.Count > 0 && pool.All(t => t.Series == TalentSeries.SolarSystem && t.IsActive && t != venusT), string.Join(",", pool.Select(t => t.DisplayName)));
            var sp = PlayerProfile.SpeciesPool(db, db.FindTalent("Overload ATK"), true);
            r.Check("Talent Orb: Overload ATK's species = Overload DEF", sp.Count == 1 && sp[0].DisplayName == "Overload DEF", string.Join(",", sp.Select(t => t.DisplayName)));
            var common = new CardInstance { uid = 10, rarity = CardRarity.Common, build = new BuildData { talent = "Blaze" } };
            r.Check("Talent Orb: a plain talent on a non-God card has only the random reroll", PlayerProfile.TalentRerollOptions(common, common.build).Count == 1);
            var merc = new CardInstance { uid = 11, rarity = CardRarity.Rare, build = new BuildData { talent = "Mercury" } };
            var mm = PlayerProfile.TalentRerollOptions(merc, merc.build).Select(o => o.mode).ToList();
            r.Check("Talent Orb: a series talent on a non-God card: random or its series (any kind)", mm.SequenceEqual(new[] { TalentRerollMode.Random, TalentRerollMode.SeriesFirst }) &&
                    PlayerProfile.SeriesPool(db, db.FindTalent("Mercury"), false).Any(t => t.IsActive), string.Join(",", mm));
        }

        // Ricochet: an attacker that always misses -> the defender's Ricochet follows up, and the follow-ups never chain
        var ric = Find<Ricochet>();
        if (ric != null)
        {
            var a = Card(CardRarity.God, CardElement.Neutral, rng);
            var b = Card(CardRarity.God, CardElement.Neutral, rng, ric);
            var e = new BattleEngine(a, b, 12);
            e.Begin();
            a.blindTurns = 999; a.blindMissChance = 100; a.blindManaLoss = 0; a.blindMissDamage = 0; a.blindManaGain = 0;
            for (int i = 0; i < 12 && !e.IsOver; i++) e.Step();
            int rico = e.Events.Count(x => x.tag == "ricochet");
            int misses = e.Events.Count(x => x.type == BattleEventType.Evaded);
            r.Check("Ricochet: misses are followed up", rico > 0, $"{rico} follow-ups, {misses} misses");
            r.Check("Ricochet: never more follow-ups than misses (no chains)", rico <= misses, $"{rico} follow-ups, {misses} misses");
        }
    }

    // ---------------------------------------------------------------- battles

    static readonly FieldInfo[] floatFields = typeof(CardRuntime).GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => f.FieldType == typeof(float)).ToArray();

    /// <summary>What's wrong with a fighter right now (null = fine).</summary>
    static string Invariants(CardRuntime c)
    {
        if (c.maxHealth < 1) return $"max HP {c.maxHealth}";
        if (c.health < 0 || c.health > c.maxHealth) return $"HP {c.health}/{c.maxHealth}";
        if (c.shield < 0) return $"barrier {c.shield}";
        if (c.mana < 0) return $"mana {c.mana}";
        if (c.mana > c.maxMana + Mathf.Max(0, c.taxBarExtra)) return $"mana {c.mana} over the bar {c.maxMana}";
        if (c.burnStacks < 0 || c.poisonStacks < 0 || c.bleedStacks < 0 || c.regenerationStacks < 0 || c.hypnoStacks < 0) return "negative status stacks";
        if (c.notes < 0 || c.saturnRings < 0 || c.cloudBurn < 0 || c.mercuryStacks < 0 || c.comboMarks < 0) return "negative series counter";
        if (c.TotalAttack < 1 || c.TotalDefense < 1 || c.TotalSpeed < 1) return $"stat below 1 (ATK {c.TotalAttack} DEF {c.TotalDefense} SPD {c.TotalSpeed})";
        if (c.critRate < -100 || c.critRate > 1000) return $"crit rate {c.critRate}";
        foreach (var f in floatFields)
        {
            float v = (float)f.GetValue(c);
            if (float.IsNaN(v) || float.IsInfinity(v)) return $"{f.Name} = {v}";
        }
        if (c.orbits != null) foreach (var o in c.orbits) if (o.left < 0 || o.talent == null) return "broken orbit";
        if (c.IsTeam) foreach (var m in c.members) if (m.Speed(c) < 1) return $"{m.name} SPD below 1";
        return null;
    }

    static int fights, playerWins, enemyWins, draws, roundSum, roundMax;
    static void NoteStats(Report r)
    {
        if (fights > 0) r.Note($"results: {playerWins} won / {enemyWins} lost / {draws} other, {roundSum / (float)fights:0.0} rounds on average, longest {roundMax}");
        fights = playerWins = enemyWins = draws = roundSum = roundMax = 0;
    }

    /// <summary>Runs a battle turn by turn, checking both fighters after every turn. Returns the problem, or null.</summary>
    static string Fight(CardRuntime a, CardRuntime b, int seed, out BattleEngine engine)
    {
        engine = new BattleEngine(a, b, seed);
        engine.Begin();
        string bad = Invariants(a) ?? Invariants(b);
        if (bad != null) return "after battle start: " + bad;
        int guard = 0;
        while (!engine.IsOver && guard++ < 20000)
        {
            engine.Step();
            bad = Invariants(a) ?? Invariants(b);
            if (bad != null) return $"round {engine.Round}: {bad}";
        }
        if (!engine.IsOver) return "the battle never ended";
        fights++; roundSum += engine.Round; roundMax = Mathf.Max(roundMax, engine.Round);
        if (engine.State == BattleState.PlayerWon) playerWins++; else if (engine.State == BattleState.EnemyWon) enemyWins++; else draws++;
        if (engine.Round > engine.MaxRounds) return $"round {engine.Round} > limit {engine.MaxRounds}";
        if (engine.State == BattleState.PlayerWon && a.health <= 0 && b.health > 0) return "the player won with 0 HP";
        if (engine.State == BattleState.EnemyWon && b.health <= 0 && a.health > 0) return "the enemy won with 0 HP";
        return null;
    }

    static CardRuntime Card(CardRarity rarity, CardElement element, System.Random rng, params Talent[] talents)
    {
        var inst = new CardInstance { uid = rng.Next(1, 1 << 30), rarity = rarity, build = new BuildData { element = element } };
        var rt = CardRuntime.ForBuild(inst, inst.build);
        rt.talents.Clear();
        rt.talent = null;
        foreach (var t in talents) if (t != null) rt.AddTalent(t);
        return rt;
    }

    static readonly CardElement[] Elements = (CardElement[])Enum.GetValues(typeof(CardElement));

    static void Battles1v1(Report r, bool quick)
    {
        var all = Talents();
        var pool = TeamSimulator.RandomPool();
        var rng = new System.Random(11);
        int n = 0;
        foreach (var t in all)
        {
            int opponents = quick ? 3 : 6;
            for (int k = 0; k < opponents + 3; k++)
            {
                Talent other = k == opponents ? t : pool[rng.Next(pool.Count)];             // one mirror match
                var rarityA = k == opponents + 1 ? CardRarity.Common : CardRarity.God;        // a weak card...
                var rarityB = k == opponents + 2 ? CardRarity.Common : CardRarity.God;        // ...and a weak enemy
                var a = Card(rarityA, Elements[rng.Next(Elements.Length)], rng, t);
                var b = Card(rarityB, Elements[rng.Next(Elements.Length)], rng, other);
                string bad = Fight(a, b, rng.Next(), out _);
                r.Check("1v1 battle stays valid", bad == null, $"{t.DisplayName} vs {other.DisplayName}: {bad}");
                n++;
            }
        }
        r.Note($"{n} battles");
    }

    static void Pairs(Report r, bool quick)
    {
        var all = TeamSimulator.RandomPool();
        var rng = new System.Random(23);
        int n = 0;
        for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
            {
                if (quick && rng.NextDouble() > 0.15) continue;
                var a = Card(CardRarity.God, Elements[rng.Next(Elements.Length)], rng, all[i], all[j]);
                var b = Card(CardRarity.God, Elements[rng.Next(Elements.Length)], rng, all[rng.Next(all.Count)], all[rng.Next(all.Count)]);
                string bad = Fight(a, b, rng.Next(), out _);
                r.Check("pair battle stays valid", bad == null, $"{all[i].DisplayName} + {all[j].DisplayName}: {bad}");
                n++;
            }
        r.Note($"{n} battles");
    }

    static CardRuntime Team(string name, System.Random rng, params Talent[][] cardTalents)
    {
        var actives = TeamSimulator.Actives();
        var passives = TeamSimulator.Passives();
        var all = TeamSimulator.RandomPool();
        var members = new List<TeamMember>();
        foreach (var ts in cardTalents)
        {
            var m = TeamSimulator.MakeMember(new TeamSimSlot(), rng, false, actives, passives, all);
            if (ts != null) { m.talents.Clear(); foreach (var t in ts) if (t != null && !m.talents.Contains(t)) m.talents.Add(t); }
            members.Add(m);
        }
        return CardRuntime.ForTeam(name, members);
    }

    static void Battles3v3(Report r, bool quick)
    {
        var all = Talents();
        var rng = new System.Random(37);
        int n = 0;
        foreach (var t in all)
        {
            // the talent on one card, then on all three (duplicate actives), against random teams
            for (int k = 0; k < (quick ? 1 : 2); k++)
            {
                var a = Team("A", rng, new[] { t }, null, null);
                var b = Team("B", rng, null, null, null);
                string bad = Fight(a, b, rng.Next(), out _);
                r.Check("3v3 battle stays valid", bad == null, $"{t.DisplayName} on one card: {bad}");
                n++;
            }
            var c = Team("C", rng, new[] { t }, new[] { t }, new[] { t });
            var d = Team("D", rng, new[] { t }, null, null);
            string bad2 = Fight(c, d, rng.Next(), out _);
            r.Check("3v3 battle stays valid", bad2 == null, $"{t.DisplayName} on all three cards: {bad2}");
            n++;
        }
        r.Note($"{n} battles");
    }

    static void Boss(Report r, bool quick)
    {
        var rng = new System.Random(41);
        var all = TeamSimulator.RandomPool();
        int n = 0;
        for (int i = 0; i < (quick ? 15 : 40); i++)
        {
            var team = Team("Heroes", rng, null, null, null);
            var boss = Team("Boss", rng, new[] { all[rng.Next(all.Count)], all[rng.Next(all.Count)] });
            boss.members[0].actionsPerRound = 3;
            boss.maxHealth *= 6; boss.baseMaxHealth = boss.maxHealth; // a boss lasts: several rounds of three actions each
            boss.health = boss.maxHealth;
            string bad = Fight(team, boss, rng.Next(), out _);
            r.Check("boss battle stays valid", bad == null, bad);
            n++;
        }
        r.Note($"{n} battles");
    }

    static void Extremes(Report r)
    {
        var rng = new System.Random(53);
        var pool = TeamSimulator.RandomPool();
        // 1 HP fighters, huge ATK against huge DEF, SPD 1, every talent at once on one card
        for (int i = 0; i < 20; i++)
        {
            var a = Card(CardRarity.God, CardElement.Neutral, rng, pool[rng.Next(pool.Count)], pool[rng.Next(pool.Count)]);
            var b = Card(CardRarity.Common, CardElement.Neutral, rng, pool[rng.Next(pool.Count)]);
            switch (i % 4)
            {
                case 0: a.health = 1; b.health = 1; break;
                case 1: a.attack = a.baseAttack = 99999; b.defense = b.baseDefense = 99999; break;
                case 2: a.speed = a.baseSpeed = 1; b.speed = b.baseSpeed = 1; break;
                case 3: a.maxHealth = a.baseMaxHealth = a.health = 999999; break;
            }
            string bad = Fight(a, b, rng.Next(), out _);
            r.Check("extreme-stat battle stays valid", bad == null, $"case {i % 4}: {bad}");
        }
        // cards without talents, the same talent twice, every element against every element
        var empty = Fight(Card(CardRarity.Common, CardElement.Neutral, rng), Card(CardRarity.Common, CardElement.Neutral, rng), 3, out _);
        r.Check("two cards without talents fight normally", empty == null, empty);
        foreach (var t in pool)
        {
            string twice = Fight(Card(CardRarity.God, CardElement.Neutral, rng, t, t), Card(CardRarity.God, CardElement.Neutral, rng, t), rng.Next(), out _);
            r.Check("the same talent twice on one card stays valid", twice == null, $"{t.DisplayName}: {twice}");
        }
        foreach (var ea in Elements)
            foreach (var eb in Elements)
            {
                string el = Fight(Card(CardRarity.God, ea, rng, pool[rng.Next(pool.Count)]), Card(CardRarity.God, eb, rng, pool[rng.Next(pool.Count)]), rng.Next(), out _);
                r.Check("every element pair stays valid", el == null, $"{ea} vs {eb}: {el}");
            }
        var bare = Team("Bare", rng, new Talent[0], new Talent[0], new Talent[0]);
        string bareFight = Fight(bare, Team("Foe", rng, null, null, null), 9, out _);
        r.Check("a 3v3 team without talents fights normally", bareFight == null, bareFight);
        // crowded cards: 16 random talents each (many hooks firing together)
        for (int i = 0; i < 6; i++)
        {
            var many = pool.OrderBy(_ => rng.Next()).Take(16).ToArray();
            var other = pool.OrderBy(_ => rng.Next()).Take(16).ToArray();
            string worst = Fight(Card(CardRarity.God, CardElement.Neutral, rng, many), Card(CardRarity.God, CardElement.Neutral, rng, other), rng.Next(), out var eng);
            r.Check("a card with 16 talents against another stays valid", worst == null, $"{string.Join("+", many.Select(t => t.DisplayName))}: {worst}");
            if (i == 0) r.Note($"16-talent battle: {eng.Round} rounds, {eng.Events.Count} events, {eng.State}");
        }
    }

    // ---------------------------------------------------------------- buffs / debuffs drawn on cards

    static void StatusVisuals(Report r)
    {
        var db = CardDatabase.Instance;
        var card = PlayerProfile.Data != null ? PlayerProfile.Data.cards.FirstOrDefault() : null;
        var inst = card ?? new CardInstance { uid = 1, rarity = CardRarity.God, build = new BuildData() };
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var cgo = new GameObject("SelfTestCanvas") { layer = 5 };
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cgo, scene);
            cgo.AddComponent<Canvas>();
            var root = (RectTransform)cgo.transform;
            CardView Make(CardRuntime rt)
            {
                var v = CardView.Build(root, "Card");
                UIFactory.Place((RectTransform)v.transform, new Vector2(0.5f, 0.5f), new Vector2(-500f, 0f), new Vector2(CardView.Width, CardView.Height));
                v.statusIconsHidden = true;
                v.Bind(rt);
                return v;
            }
            CardRuntime Rt(params string[] talents)
            {
                var rt = CardRuntime.ForBuild(inst, inst.build ?? new BuildData());
                rt.talents.Clear(); rt.talent = null;
                foreach (var n in talents) { var t = db != null ? db.FindTalent(n) : null; if (t != null) rt.AddTalent(t); }
                return rt;
            }
            var cases = new (string key, Action<CardRuntime> on, string[] talents)[]
            {
                ("endure", x => { x.hasEndurance = true; x.enduranceTurns = 2; }, null), ("barrier", x => x.shield = 300, null), ("cloud", x => { x.shield = 200; x.cloudBurn = 1; }, null),
                ("burn", x => x.burnStacks = 2, null), ("burn_edge", x => x.burnStacks = 1, null), ("poison", x => x.poisonStacks = 1, null),
                ("poison_fx", x => x.poisonStacks = 3, null), ("bleed", x => x.bleedStacks = 2, null), ("bleed_fx", x => x.bleedStacks = 1, null),
                ("frozen", x => x.frozen = true, null), ("stun", x => x.isStunned = true, null), ("sleep", x => x.sleepTurns = 2, null),
                ("silence", x => x.silenceTurns = 2, null), ("blind", x => x.blindTurns = 1, null), ("regen", x => x.regenerationStacks = 1, null),
                ("hypno", x => x.hypnoStacks = 1, null), ("hex", x => x.hexTurns = 1, null), ("marked", x => x.markedTurns = 1, null),
                ("mirror", x => x.mirrorCoatTurns = 1, null), ("charged", x => x.chargeStrikeReady = true, null), ("charged", x => x.chargeStored = 50, null),
                ("immune", x => x.debuffImmuneTurns = 1, null), ("ring_b", x => x.saturnRings = 2, new[] { "Saturn" }), ("ring_f", x => x.saturnRings = 1, new[] { "Saturn" }),
                ("dragon", x => x.dragonAwake = true, new[] { "Azure Dragon" }), ("tiger", x => x.SetTalentState("WhiteTiger.awake", true), new[] { "White Tiger" }),
                ("bird", x => x.SetTalentState("VermilionBird.awake", true), new[] { "Vermilion Bird" }),
                ("tortoise", x => x.SetTalentState("BlackTortoise.awake", true), new[] { "Black Tortoise" }),
            };
            var clean = Rt();
            var cv = Make(clean);
            r.Check("a clean card shows no effect", cv.StatusFx != null && cv.StatusFx.Shown().Count == 0, cv.StatusFx != null ? string.Join(",", cv.StatusFx.Shown()) : "no overlay");
            foreach (var c in cases)
            {
                var rt = Rt(c.talents ?? new string[0]);
                var v = Make(rt);
                c.on(rt);
                v.RefreshLive();
                var shown = v.StatusFx != null ? v.StatusFx.Shown() : new List<string>();
                r.Check("the buff / debuff appears on the card", shown.Contains(c.key), $"{c.key}: shown [{string.Join(",", shown)}]");
                var fresh = Rt(c.talents ?? new string[0]);
                v.Bind(fresh); // the status is gone
                shown = v.StatusFx != null ? v.StatusFx.Shown() : new List<string>();
                r.Check("the buff / debuff goes away when it ends", !shown.Contains(c.key), $"{c.key}: still [{string.Join(",", shown)}]");
                UnityEngine.Object.DestroyImmediate(v.gameObject);
            }
            // a card from another team's Saturn / guardian doesn't show it (3v3 owner rule is covered by Apply's member check)
            var everything = Rt("Saturn", "Azure Dragon");
            foreach (var c in cases) c.on(everything);
            var ev = Make(everything);
            var all = ev.StatusFx.Shown();
            r.Check("every effect at once shows them all", cases.Where(c => c.talents == null || c.talents.All(n => n == "Saturn" || n == "Azure Dragon")).All(c => all.Contains(c.key)),
                    $"shown {all.Count}: [{string.Join(",", all)}]");
            r.Check("every effect picture has its sprite", MissingSprites(ev) == 0, $"{MissingSprites(ev)} image(s) without a sprite");
            ev.StatusFx.Tick(3.7f); // animate a frame with everything on (positions, alpha)
            everything.health = 0;
            ev.RefreshLive();
            r.Check("a defeated card drops its effects", ev.StatusFx.Shown().Count == 0, string.Join(",", ev.StatusFx.Shown()));
            everything.health = everything.maxHealth;
            ev.RefreshLive();
            r.Check("effects come back if the card is revived", ev.StatusFx.Shown().Count > 0);
            ev.Bind(Rt());
            r.Check("clearing everything leaves a clean card", ev.StatusFx.Shown().Count == 0, string.Join(",", ev.StatusFx.Shown()));

            // Attacking Shield: the card lies sideways, then stands up again
            var shield = Rt("Attacking Shield");
            var sv = Make(shield);
            var size = ((RectTransform)sv.transform).sizeDelta;
            shield.atkToDef = true;
            sv.RefreshLive();
            var side = ((RectTransform)sv.transform).sizeDelta;
            r.Check("Attacking Shield: the card lies sideways", sv.DefenseMode && Mathf.Approximately(side.x, CardView.Height) && Mathf.Approximately(side.y, CardView.Width), $"mode {sv.DefenseMode} size {side}");
            r.Check("Attacking Shield: the card shows ATK 0", sv.atkText != null && Talent.PlainText(sv.atkText.text).Contains("ATK 0"), sv.atkText != null ? sv.atkText.text : "");
            var art = sv.artBackground.rectTransform.rect;
            r.Check("Attacking Shield: the picture fits the sideways card", art.width > 200f && art.height > 300f && art.width < art.height, $"picture {art.width:0}x{art.height:0}");
            sv.Bind(Rt());
            var back = ((RectTransform)sv.transform).sizeDelta;
            r.Check("Attacking Shield: the card stands up again after battle", !sv.DefenseMode && back == size, $"mode {sv.DefenseMode} size {back}");
            // 3v3: only the card that has Attacking Shield lies sideways
            var rng = new System.Random(5);
            var team = Team("T", rng, new[] { db.FindTalent("Attacking Shield") }, null, null);
            team.atkToDef = true;
            r.Check("3v3: the Attacking Shield card lies sideways", CardView.InDefenseMode(team, team.members[0]));
            r.Check("3v3: its teammates stay upright", !CardView.InDefenseMode(team, team.members[1]) && !CardView.InDefenseMode(team, team.members[2]));
            r.Check("no Attacking Shield: nobody lies sideways", !CardView.InDefenseMode(Rt(), null));
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static int MissingSprites(CardView v)
    {
        int n = 0;
        foreach (var img in v.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            if (img.sprite == null && img.gameObject.name.StartsWith("fx_")) n++;
        return n;
    }

    // ---------------------------------------------------------------- save

    static void SaveText(Report r)
    {
        string err = SaveTransfer.BuildExportText(out string text, out var export);
        r.Check("the save exports to text", err == null && !string.IsNullOrEmpty(text), err);
        if (err != null) return;
        err = SaveTransfer.PeekText(text, out var peek);
        r.Check("the exported text reads back (signature ok)", err == null && peek != null, err);
        string broken = text.Length > 200 ? text.Substring(0, text.Length / 2) : "x";
        r.Check("a damaged save text is refused, not crashed on", SaveTransfer.PeekText(broken, out _) != null);
        r.Check("an empty save text is refused", SaveTransfer.PeekText("", out _) != null);
    }
}
