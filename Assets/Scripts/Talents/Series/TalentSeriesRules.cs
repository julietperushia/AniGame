using System.Collections.Generic;
using UnityEngine;

/// <summary>Lunar Phase series (Dec 2026): the battle's moon. NEW MOON -> CRESCENT -> FULL MOON -> CRESCENT -> NEW MOON...</summary>
public enum MoonPhase { NewMoon, Crescent, FullMoon }

/// <summary>
/// Lunar Phase series (Dec 2026): one moon for the whole battle (both sides). It starts at NEW MOON and moves one step every time
/// a card with a Lunar Phase talent attacks (normal attacks, Haste and counters; not skill hits like Flurry). Every step changes
/// the phase, and every talent of both sides hears it (<see cref="Talent.OnMoonPhase"/>), even on another card's turn.
/// </summary>
public static class LunarCycle
{
    public static MoonPhase PhaseOf(int step) => step == 0 ? MoonPhase.NewMoon : step == 2 ? MoonPhase.FullMoon : MoonPhase.Crescent;

    public static string Name(MoonPhase p) => p == MoonPhase.NewMoon ? "NEW MOON" : p == MoonPhase.FullMoon ? "FULL MOON" : "CRESCENT MOON";

    /// <summary>The moon of the battle being run (NEW MOON outside a battle).</summary>
    public static MoonPhase Current => BattleLog.Current != null ? BattleLog.Current.Moon : MoonPhase.NewMoon;

    /// <summary>Lunar Phase talents (15 Dec 2026): THIS CARD is Dark for good (a weather card keeps its weather's element) and
    /// element disadvantage can't hurt it, weather included. Called by every Lunar Phase talent at battle start.</summary>
    public static void MakeDark(CardRuntime self, Talent t) => SeriesElement.Lock(self, t, CardElement.Dark);

    /// <summary>True if this attack moves the moon: the attacking card (3v3: the acting card) has a Lunar Phase talent, or is a
    /// Dark or Light card (only in a battle that has a moon).</summary>
    public static bool MovesMoon(CardRuntime attacker)
    {
        if (attacker == null) return false;
        var e = attacker.Element;
        if ((e == CardElement.Dark || e == CardElement.Light) && InBattle(BattleLog.Current)) return true;
        foreach (var t in attacker.talents)
        {
            if (t == null || t.Series != TalentSeries.LunarPhase) continue;
            if (!attacker.IsTeam || attacker.currentMember == null || attacker.OwnerOf(t) == null || attacker.OwnerOf(t) == attacker.currentMember) return true;
        }
        return false;
    }

    /// <summary>True if any card in the battle has a Lunar Phase talent (the moon chip is shown).</summary>
    public static bool InBattle(BattleEngine e)
    {
        if (e == null) return false;
        foreach (var side in new[] { e.Player, e.Enemy })
            foreach (var t in side.talents) if (t != null && t.Series == TalentSeries.LunarPhase) return true;
        return false;
    }

    /// <summary>Called by the engine after every attack: a Lunar Phase card's attack moves the moon.</summary>
    public static void AfterAttack(BattleEngine engine, CardRuntime attacker)
    {
        if (engine == null || !MovesMoon(attacker)) return;
        var phase = engine.AdvanceMoon();
        BattleLog.Status(attacker, $"<color=#B39DDB>[Lunar Phase] {attacker.ActorName}'s attack moves the moon: {Name(phase)}</color>");
        engine.RunAllTalents((t, self, enemy) => t.OnMoonPhase(self, enemy, phase));
    }
}

/// <summary>Series that fix their card's element (Lunar Phase, Yin &amp; Yang): THIS CARD becomes that element for good (a card whose
/// element is already fixed, by a weather or another series, keeps it) and element disadvantage can't hurt it, weather included.</summary>
public static class SeriesElement
{
    public static void Lock(CardRuntime self, Talent t, CardElement element)
    {
        var m = self.Holder(t);
        if (m != null) { if (!m.elementLocked) { m.element = element; m.elementLocked = true; } m.ignoreWeakness = true; }
        else { if (!self.elementLocked) { self.element = element; self.elementLocked = true; } self.ignoreWeakness = true; }
    }
}

/// <summary>
/// Yin &amp; Yang series (Dec 2026): one Balance meter for the whole battle, from -5 (YIN) to +5 (YANG), starting at 0
/// (<see cref="BattleEngine.Balance"/>). Every landed normal attack of a Light card pushes it 1 toward YANG, of a Dark card
/// 1 toward YIN (only in a battle with a Yin &amp; Yang talent).
/// </summary>
public static class YinYang
{
    public const int Max = 5;

    public static bool InBattle(BattleEngine e)
    {
        if (e == null) return false;
        foreach (var side in new[] { e.Player, e.Enemy })
            foreach (var t in side.talents) if (t != null && t.Series == TalentSeries.YinYang) return true;
        return false;
    }

    /// <summary>The meter of the battle being run (0 when there is none).</summary>
    public static int Current => BattleLog.Current != null && BattleLog.Current.BalanceOn ? BattleLog.Current.Balance : 0;

    /// <summary>True while the meter is within -range..+range (Equilibrium).</summary>
    public static bool Within(int range)
    {
        var e = BattleLog.Current;
        return e != null && e.BalanceOn && Mathf.Abs(e.Balance) <= Mathf.Max(0, range);
    }

    /// <summary>"YIN 3" / "YANG 2" / "BALANCED 0", with the words highlighted.</summary>
    public static string Describe(int v) => v < 0 ? $"{Talent.YinWord} {-v}" : v > 0 ? $"{Talent.YangWord} {v}" : "BALANCED 0";

    /// <summary>A landed normal attack: Light pushes toward YANG, Dark toward YIN.</summary>
    public static void OnHit(BattleEngine e, CardRuntime attacker)
    {
        if (e == null || attacker == null) return;
        var el = attacker.Element;
        if (el == CardElement.Light) e.ShiftBalance(+1, attacker);
        else if (el == CardElement.Dark) e.ShiftBalance(-1, attacker);
    }

    /// <summary>Start of every round: Sun's Grace heals, Shadow's Grip weakens.</summary>
    public static void TickRound(BattleEngine e)
    {
        if (e == null || !e.BalanceOn) return;
        foreach (var side in new[] { e.Player, e.Enemy })
            foreach (var t in side.talents.ToArray())
            {
                if (!side.IsAlive) break;
                if (t is SunsGrace sg) sg.Tick(side, e);
                else if (t is ShadowsGrip sh) sh.Tick(side, e);
            }
    }
}

/// <summary>
/// Song &amp; Chorus series (Dec 2026): every side has its own Song, a bar of Notes (no limit). Song &amp; Chorus talents add Notes
/// on their events and consume them to grow their effect. The rules of every talent live here so the engine calls one place.
/// </summary>
public static class Song
{
    /// <summary>Adds Notes to a side's Song.</summary>
    public static void Gain(CardRuntime side, int n, string why)
    {
        if (side == null || n <= 0 || !side.IsAlive) return;
        side.notes += n;
        BattleLog.Status(side, $"<color=#F48FB1>[Song] {why}: +{n} Note{(n == 1 ? "" : "s")} ({side.notes} in {side.DisplayName}'s Song)</color>");
    }

    /// <summary>Consumes up to <paramref name="max"/> Notes (all by default). Returns how many were consumed.</summary>
    public static int Consume(CardRuntime side, string by, int max = int.MaxValue)
    {
        if (side == null) return 0;
        int n = Mathf.Clamp(side.notes, 0, Mathf.Max(0, max));
        if (n <= 0) return 0;
        side.notes -= n;
        BattleLog.Status(side, $"<color=#F48FB1>[Song] {by} consumes {n} Note{(n == 1 ? "" : "s")} ({side.notes} left)</color>");
        Consumed(side, n);
        return n;
    }

    /// <summary>Consumes exactly <paramref name="n"/> Notes if the Song has them (Death's Elegy's upkeep). False if not enough.</summary>
    public static bool Pay(CardRuntime side, int n, string by)
    {
        if (side == null || n <= 0) return true;
        if (side.notes < n) return false;
        side.notes -= n;
        BattleLog.Status(side, $"<color=#F48FB1>[Song] {by} consumes {n} Notes ({side.notes} left)</color>");
        Consumed(side, n);
        return true;
    }

    static void Consumed(CardRuntime side, int n)
    {
        // Perfect Rhythm (3v3): 2 or more Notes consumed at once give a Note back and power ALLIES' next normal attack
        if (!side.IsTeam || n < 2) return;
        foreach (var t in side.talents.ToArray())
            if (t is PerfectRhythm pr && side.IsAlive)
            {
                float boost = pr.teamNextAttack * side.PowerOf(pr);
                side.rhythmNextBoost += boost;
                Gain(side, pr.teamNoteBack, $"Perfect Rhythm (next normal attack +{boost * 100f:0.#}%)");
            }
    }

    /// <summary>Every normal attack (not skill hits): Song of Swiftness (a slower card attacked) and Perfect Rhythm 1v1 (any card attacked).</summary>
    public static void OnNormalAttack(BattleEngine e, CardRuntime attacker)
    {
        if (e == null || attacker == null) return;
        int attackerSpeed = attacker.ActingSpeed;
        foreach (var side in new[] { e.Player, e.Enemy })
        {
            if (!side.IsAlive) continue;
            foreach (var t in side.talents.ToArray())
            {
                if (t is SongOfSwiftness s)
                {
                    var holder = side.IsTeam ? side.OwnerOf(s) : null;
                    if (side == attacker && side.IsTeam && attacker.currentMember == holder) continue; // its own attack
                    if (side == attacker && !side.IsTeam) continue;
                    int mine = holder != null ? holder.Speed(side) : side.TotalSpeed;
                    if (attackerSpeed < mine && BattleRandom.Value < Mathf.Clamp01(s.noteChance))
                        Gain(side, s.notesPerSlowerAttack, $"Song of Swiftness ({attacker.ActorName} is slower)");
                }
                else if (t is PerfectRhythm pr && !side.IsTeam)
                {
                    if (BattleRandom.Value < Mathf.Clamp01(pr.soloNoteChance)) Gain(side, pr.soloNotesPerAttack, "Perfect Rhythm (a normal attack)");
                }
            }
        }
    }

    /// <summary>A card skipped its turn (Stun, Freeze, Sleep): Lullaby.</summary>
    public static void OnSkip(BattleEngine e, CardRuntime who) => Lullabies(e, who, "skips a turn");

    /// <summary>A card evaded an attack or a skill: Lullaby.</summary>
    public static void OnEvade(BattleEngine e, CardRuntime who) => Lullabies(e, who, "evades");

    static void Lullabies(BattleEngine e, CardRuntime who, string what)
    {
        if (e == null || who == null) return;
        foreach (var side in new[] { e.Player, e.Enemy })
        {
            if (!side.IsAlive) continue;
            foreach (var t in side.talents.ToArray())
                if (t is Lullaby l) Gain(side, l.notesPerSkip, $"Lullaby ({who.ActorName} {what})");
        }
    }

    /// <summary>A card's stats changed (after the stat rules): Harmony. 3v3: ALLIES gained a stat. 1v1: any card gained or lost one.</summary>
    public static void OnStatChange(CardRuntime card, bool gained, bool lost)
    {
        var e = BattleLog.Current;
        if (e == null || card == null || (!gained && !lost)) return;
        foreach (var side in new[] { e.Player, e.Enemy })
        {
            if (!side.IsAlive) continue;
            foreach (var t in side.talents)
            {
                if (!(t is Harmony h)) continue;
                // any card's gain or loss adds Notes; more when it is ALLIES that gain
                if (card == side && gained) Gain(side, h.notesPerOwnGain, "Harmony (ALLIES gain stats)");
                else Gain(side, h.notesPerChange, $"Harmony ({card.DisplayName}'s stats change)");
            }
        }
    }

    static bool inRequiem;

    /// <summary>A card lost HP: Requiem (a marked card takes extra damage; an ALLY of the Requiem card adds a Note).</summary>
    public static void OnDamaged(CardRuntime victim, int amount)
    {
        if (victim == null || amount <= 0 || inRequiem) return;
        var e = BattleLog.Current;
        if (e == null) return;
        // Whenever an ALLY receives damage, its Requiem adds a Note
        if (victim.IsAlive)
            foreach (var t in victim.talents)
                if (t is Requiem r && BattleRandom.Value < Mathf.Clamp01(r.noteChance)) Gain(victim, r.notesPerAllyHit, "Requiem (an ALLY is hurt)");
        // The Requiem mark: extra elemental damage from the card that cast it
        var src = victim.requiemSource;
        if (victim.requiemTurns <= 0 || src == null || !src.IsAlive || !victim.IsAlive || victim.requiemPercent <= 0f) return;
        inRequiem = true;
        bool wasFull = src.fullScale;
        src.fullScale = false; // its own skill damage: a team's is cut like its other talent damage (even inside an attack hit)
        try
        {
            int atk = src.IsTeam && victim.requiemOwner != null
                ? Mathf.RoundToInt(victim.requiemOwner.atk * src.TotalAttack / (float)Mathf.Max(1, src.baseAttack)) // THIS CARD's own ATK
                : src.TotalAttack;
            var element = victim.requiemOwner != null ? victim.requiemOwner.element : src.element;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(DamageCalculator.FromStat(atk, victim.requiemPercent) * DamageCalculator.ElementMulFrom(element, victim)));
            BattleLog.Status(victim, $"<color=#9575CD>[Requiem] The dirge hurts {victim.DisplayName}</color>");
            victim.TakeDamage(dmg, DamageKind.Skill);
        }
        finally { inRequiem = false; src.fullScale = wasFull; }
    }
}

/// <summary>Chess Piece series (Dec 2026): shared helpers (Rook and Bishop moves are also cast by the King).</summary>
public static class ChessBoard
{
    /// <summary>The talent asset of a piece (its numbers), from the database, or one with the default numbers.</summary>
    public static T Piece<T>() where T : Talent
    {
        var db = CardDatabase.Instance;
        if (db != null)
            foreach (var t in db.talents) if (t is T found) return found;
        if (!defaults.TryGetValue(typeof(T), out var d) || d == null)
        {
            d = ScriptableObject.CreateInstance<T>();
            d.hideFlags = HideFlags.DontSave;
            defaults[typeof(T)] = d;
        }
        return (T)d;
    }

    static readonly Dictionary<System.Type, Talent> defaults = new Dictionary<System.Type, Talent>();

    /// <summary>A card's SPD (3v3: that card's own).</summary>
    public static int SpeedOf(CardRuntime side, TeamMember m) => side.IsTeam && m != null ? m.Speed(side) : side.TotalSpeed;

    /// <summary>True if no card in the battle is slower than this one (ties count).</summary>
    public static bool IsSlowest(CardRuntime side, TeamMember m)
    {
        int mine = SpeedOf(side, m);
        foreach (var c in new[] { side, side.opponent })
        {
            if (c == null) continue;
            if (c.IsTeam) { foreach (var o in c.members) if (!(c == side && o == m) && o.Speed(c) < mine) return false; }
            else if (c != side && c.TotalSpeed < mine) return false;
        }
        return true;
    }

    /// <summary>The fastest / slowest card of a side (null for a single card).</summary>
    public static TeamMember Fastest(CardRuntime side)
    {
        if (!side.IsTeam) return null;
        TeamMember best = null;
        foreach (var m in side.members) if (best == null || m.Speed(side) > best.Speed(side)) best = m;
        return best;
    }

    public static TeamMember Slowest(CardRuntime side)
    {
        if (!side.IsTeam) return null;
        TeamMember best = null;
        foreach (var m in side.members) if (best == null || m.Speed(side) < best.Speed(side)) best = m;
        return best;
    }
}

/// <summary>
/// The full rules of each talent series (Dec 2026): shown when the series name in a description is hovered (SeriesLinkHover)
/// and on the Library's SERIES page. Numbers come from the talent assets, so they follow the Inspector.
/// </summary>
public static class SeriesInfo
{
    /// <summary>Every talent of a series in the game database, by name.</summary>
    public static List<Talent> Members(TalentSeries s)
    {
        var list = new List<Talent>();
        var db = CardDatabase.Instance;
        if (db != null) foreach (var t in db.talents) if (t != null && t.Series == s && !list.Contains(t)) list.Add(t);
        list.Sort((a, b) => string.CompareOrdinal(a.DisplayName, b.DisplayName));
        return list;
    }

    static string P(float f) => $"{f * 100f:0.##}%";

    /// <summary>The series' rules, without the title.</summary>
    public static string Rules(TalentSeries s)
    {
        switch (s)
        {
            case TalentSeries.WeatherForecast:
            {
                var w = ChessBoard.Piece<Weatherstorm>();
                return "Every weather card in the battle adds 1 Weather Forecast stack. Every round, each weather in the battle hits BOTH sides with true damage " +
                       "(a share of max HP, more for every stack), and its element flashes in the middle of the screen.\n" +
                       $"• Cards of the weather's element are immune; cards of the element it beats take {P(Mathf.Max(0f, w.victimMultiplier - 1f))} more.\n" +
                       "• A weather card always counts as its weather's element (Prism Shift can't change it), and element weaknesses can't hurt it.\n" +
                       "• Several weathers all hit, every round.";
            }
            case TalentSeries.LunarPhase:
                return "The lunar phase always follows this cycle: NEW MOON → CRESCENT MOON → FULL MOON → CRESCENT MOON → NEW MOON, " +
                       "and it always moves one step when a Lunar Phase card, a Dark card or a Light card attacks.\n" +
                       "• A Lunar Phase talent's card is DARK for good (a weather card keeps its weather's element), and element disadvantage can't hurt it, weather included.\n" +
                       "• One moon per battle, shared by both sides. It starts at NEW MOON.\n" +
                       "• Normal attacks, Haste and counters move it (missed ones too); skill hits like Flurry don't.\n" +
                       "• Lunar talents react to the new phase even on another card's turn.\n" +
                       "• Werewolf: a missed attack keeps its Blood stack.";
            case TalentSeries.ChessPiece:
            {
                var pawn = ChessBoard.Piece<Pawn>();
                var king = ChessBoard.Piece<King>();
                int turn = Mathf.Max(0, pawn.promoteAfterTurns) + 1;
                return "If YOUR TEAM has a King and a Queen, YOUR King gains the 3 Chess Piece talents (Rook, Bishop and Knight) permanently: CASTLING.\n" +
                       $"• A Pawn becomes a Queen at the start of its {turn}{(turn == 1 ? "st" : turn == 2 ? "nd" : turn == 3 ? "rd" : "th")} own turn.\n" +
                       "• The King's pieces use the numbers of the Rook, Bishop and Knight talents.\n" +
                       $"• 1v1: the King also has a {P(king.castlingChance)} chance to castle on each cast.";
            }
            case TalentSeries.SongAndChorus:
            {
                var swift = ChessBoard.Piece<SongOfSwiftness>();
                var lull = ChessBoard.Piece<Lullaby>();
                var req = ChessBoard.Piece<Requiem>();
                var ele = ChessBoard.Piece<DeathsElegy>();
                return "Talents from Song & Chorus consume all Notes of the Song to increase the talent's effect.\n" +
                       "• Each side has its own Song: a bar of Notes with no limit.\n" +
                       $"• Song of Swiftness: +{P(swift.perNote)} of SPD for each Note consumed. Requiem: +{P(req.perNote)} of ATK for each Note consumed.\n" +
                       $"• Lullaby: the damage cut is {P(lull.perNote)} smaller for each Note (up to {lull.maxNotes} Notes).\n" +
                       $"• Death's Elegy consumes {ele.notesPerEnemyHeal} Notes each time the enemy heals.\n" +
                       "• Harmony and Perfect Rhythm (1v1) count the Notes in the Song without consuming them.";
            }
            case TalentSeries.YinYang:
                return $"One Balance meter for the whole battle, from {Talent.YinWord} -5 to {Talent.YangWord} +5 (it starts at 0, BALANCED). " +
                       $"Every hit of a Light card pushes it 1 toward {Talent.YangWord}, every hit of a Dark card 1 toward {Talent.YinWord}.\n" +
                       "\u2022 A Yin & Yang talent's card always counts as its talent's element: Sun's Grace LIGHT, Shadow's Grip DARK, Equilibrium and Taiji NEUTRAL " +
                       "(a card whose element is already fixed by a weather or another series keeps it). Element disadvantage can't hurt it, weather included.\n" +
                       "\u2022 Normal attacks that land count (Haste and counters too); skill hits don't.\n" +
                       "\u2022 The meter is shown in the battle: black for YIN on the left, white for YANG on the right.";
            default: return "";
        }
    }

    /// <summary>Title, rules and the talents of the series (the hover text).</summary>
    public static string Detail(TalentSeries s)
    {
        if (s == TalentSeries.None) return "";
        var names = Members(s).ConvertAll(t => t.DisplayName);
        return $"<b><color=#{Talent.SeriesColor(s)}>{Talent.SeriesName(s).ToUpperInvariant()} series</color></b>\n{Rules(s)}" +
               (names.Count > 0 ? $"\n<color=#9AA4B5>Talents: {string.Join(", ", names)}</color>" : "");
    }
}
