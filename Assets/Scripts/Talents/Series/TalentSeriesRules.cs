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

/// <summary>Solar System series (Dec 2026): a planet talent. Its card's side keeps an orbit for it (<see cref="SolarSystem"/>).</summary>
public interface IOrbitTalent
{
    /// <summary>Rounds one orbit takes (1 = every round). Sun Core makes every planet of its side 1 round faster (min 1).</summary>
    int OrbitRounds { get; }
    /// <summary>A passive planet's orbit effect (active planets are cast for free instead).</summary>
    void OnOrbit(CardRuntime self, CardRuntime enemy);
}

/// <summary>
/// Solar System series (Dec 2026): each planet talent orbits at its own speed. At the start of every round each orbit moves
/// one round; a planet that completes its orbit fires (an active is cast for free, no Mana). When 2 or more planets of a side
/// complete an orbit in the same round (Planetary Alignment), their effects that round are 50% stronger and the side gets
/// +5% ATK, DEF and SPD for that round (Sun Core: more). Round 1 is the first: a 2-round orbit completes in rounds 2, 4, 6...
/// </summary>
public static class SolarSystem
{
    /// <summary>Planetary Alignment: +all stats for the round (without a Sun Core).</summary>
    public const float SeriesAlign = 0.05f;
    /// <summary>Planetary Alignment: the aligned planets' effects that round.</summary>
    public const float AlignPower = 1.5f;
    const string Color = "FFA726";

    /// <summary>One planet of a side: its talent, its card (3v3) and the rounds left until it completes its orbit.</summary>
    public class Orbit
    {
        public Talent talent;
        public TeamMember owner;
        public int baseRounds;
        public int left;        // rounds until the next orbit (0 = not started: the full orbit)
        public int lastDone = -1;
    }

    /// <summary>Called by every planet at battle start (and when a planet is learned in battle).</summary>
    public static void Register(CardRuntime self, Talent t, int rounds)
    {
        if (self == null || t == null) return;
        if (self.orbits == null) self.orbits = new List<Orbit>();
        foreach (var o in self.orbits) if (o.talent == t) return;
        self.orbits.Add(new Orbit { talent = t, owner = self.IsTeam ? self.OwnerOf(t) ?? self.currentMember : null, baseRounds = Mathf.Max(1, rounds) });
    }

    /// <summary>A planet's orbit on its side: Sun Core makes it 1 round faster (min 1).</summary>
    public static int Period(CardRuntime side, Orbit o) => Mathf.Max(1, o.baseRounds - (side != null && side.sunCore ? 1 : 0));

    /// <summary>Rounds until the planet completes its next orbit (1 = next round).</summary>
    public static int Left(CardRuntime side, Orbit o) => o.left <= 0 ? Period(side, o) : o.left;

    public static Orbit Find(CardRuntime side, Talent t)
    {
        if (side == null || side.orbits == null) return null;
        foreach (var o in side.orbits) if (o.talent == t) return o;
        return null;
    }

    /// <summary>Start of every round: every orbit moves; the planets that complete it fire. True if any planet fired.</summary>
    public static bool TickRound(BattleEngine e)
    {
        if (e == null) return false;
        bool any = false;
        foreach (var side in new[] { e.Player, e.Enemy })
        {
            side.alignStat = 0f; // the last Alignment's stats were for that round only
            if (side.orbits == null || side.orbits.Count == 0 || !side.IsAlive) continue;
            var done = new List<Orbit>();
            foreach (var o in side.orbits)
            {
                int p = Period(side, o);
                if (o.left <= 0) o.left = p;
                if (o.left <= 1) { done.Add(o); o.left = p; o.lastDone = e.Round; }
                else o.left--;
            }
            if (done.Count == 0) continue;
            any = true;
            bool aligned = done.Count >= 2;
            if (aligned)
            {
                side.alignRound = e.Round;
                side.alignStat = side.sunCore ? Mathf.Max(SeriesAlign, side.sunAlign) : SeriesAlign;
                var names = done.ConvertAll(o => o.talent.DisplayName);
                BattleLog.Status(side, $"<color=#{Color}>[Solar System] PLANETARY ALIGNMENT! {string.Join(", ", names)}: 50% stronger this round, " +
                                       $"{side.DisplayName} +{side.alignStat * 100f:0.#}% ATK, DEF and SPD this round</color>");
            }
            var foe = side.opponent ?? (side == e.Player ? e.Enemy : e.Player);
            foreach (var o in done)
            {
                if (!side.IsAlive || foe == null || !foe.IsAlive) break;
                e.OrbitFire(side, foe, o, aligned ? AlignPower : 1f, aligned);
            }
        }
        return any;
    }

    /// <summary>Mars / Saturn: the planet's next orbit comes sooner (it still needs at least 1 more round).</summary>
    public static void Accelerate(CardRuntime side, Talent t, int rounds, string why)
    {
        var o = Find(side, t);
        if (o == null || rounds <= 0) return;
        int before = Left(side, o);
        o.left = Mathf.Max(1, before - rounds);
        if (o.left < before)
            BattleLog.Status(side, $"<color=#{Color}>[{t.DisplayName}] {why}: the orbit speeds up ({N(o.left)} to go)</color>");
    }

    /// <summary>Comet: every planet of a side is knocked back (its orbit takes longer). Returns the number of planets hit.</summary>
    public static int KnockBack(CardRuntime side, int rounds)
    {
        if (side == null || side.orbits == null || rounds <= 0) return 0;
        foreach (var o in side.orbits) o.left = Left(side, o) + rounds;
        return side.orbits.Count;
    }

    static string N(int n) => n == 1 ? "1 round" : $"{n} rounds";

    /// <summary>Rounds until the next Planetary Alignment of a side (with one of <paramref name="member"/>'s planets when given), or -1.</summary>
    public static int TurnsToAlign(CardRuntime side, TeamMember member)
    {
        if (side == null || side.orbits == null || side.orbits.Count < 2) return -1;
        for (int k = 1; k <= 120; k++)
        {
            int count = 0;
            bool mine = member == null;
            foreach (var o in side.orbits)
            {
                int left = Left(side, o), p = Period(side, o);
                if (k < left || (k - left) % p != 0) continue;
                count++;
                if (o.owner == member) mine = true;
            }
            if (count >= 2 && mine) return k;
        }
        return -1;
    }

    /// <summary>Planets a card has (3v3: that card's; 1v1: the side's).</summary>
    public static List<Orbit> PlanetsOf(CardRuntime side, TeamMember member)
    {
        var list = new List<Orbit>();
        if (side == null || side.orbits == null) return list;
        foreach (var o in side.orbits) if (member == null || o.owner == member) list.Add(o);
        return list;
    }

    /// <summary>The card's orbit badge (bottom left): the turns until its next Alignment, or until its next orbit when it can't align.
    /// False when the card has no planet.</summary>
    public static bool Badge(CardRuntime side, TeamMember member, out int number, out bool canAlign, out bool alignedNow, out string tip)
    {
        number = 0; canAlign = false; alignedNow = false; tip = "";
        var mine = PlanetsOf(side, member);
        if (mine.Count == 0) return false;
        var e = BattleLog.Current;
        int round = e != null ? e.Round : 0;
        int align = TurnsToAlign(side, member);
        canAlign = align > 0;
        alignedNow = round > 0 && side.alignRound == round && mine.Exists(o => o.lastDone == round);
        int next = int.MaxValue;
        foreach (var o in mine) next = Mathf.Min(next, Left(side, o));
        number = canAlign ? align : next;
        var sb = new System.Text.StringBuilder();
        sb.Append($"<b><color=#{Color}>");
        sb.Append(canAlign ? (align == 1 ? "1 more turn to align" : $"{align} more turns to align") : (next == 1 ? "1 more turn to orbit" : $"{next} more turns to orbit"));
        sb.Append("</color></b>");
        if (alignedNow) sb.Append($"\n<color=#FFE082>ALIGNED this round: +{side.alignStat * 100f:0.#}% ATK, DEF and SPD, planets 50% stronger</color>");
        if (!canAlign) sb.Append("\n<color=#9AA4B5>An Alignment needs 2 planets of YOUR side completing an orbit in the same round.</color>");
        foreach (var o in PlanetsOf(side, null))
        {
            int l = Left(side, o);
            bool own = member == null || o.owner == member;
            sb.Append($"\n{(own ? "" : "<color=#9AA4B5>")}{o.talent.DisplayName}{(o.owner != null && !own ? $" ({o.owner.name})" : "")}: orbit every {N(Period(side, o))}, next in {N(l)}{(own ? "" : "</color>")}");
        }
        if (side.sunCore) sb.Append("\n<color=#FFE082>Sun Core: planets orbit 1 round faster.</color>");
        tip = sb.ToString();
        return true;
    }

    /// <summary>Venus: the side's barrier broke while it held a cloud: the ENEMIES burn.</summary>
    public static void CloudBreaks(CardRuntime card)
    {
        int n = card.cloudBurn;
        card.cloudBurn = 0;
        var foe = card.opponent;
        if (n <= 0 || foe == null || !foe.IsAlive) return;
        if (BattleRandom.Value >= card.cloudBurnChance) // Venus (25 Dec 2026): only a chance to burn
        {
            BattleLog.Status(card, $"<color=#{Color}>[Venus] The cloud breaks, but no fire falls</color>");
            return;
        }
        BattleLog.From(card.cloudSource, () =>
        {
            BattleLog.Status(card, $"<color=#{Color}>[Venus] The cloud breaks and rains fire on {foe.DisplayName}!</color>");
            StatusEffects.ApplyBurn(foe, n);
        });
    }

    /// <summary>Saturn: a ring takes part of a normal attack, then fades; a fading ring may speed Saturn's orbit up.</summary>
    public static void RingAbsorbs(CardRuntime defender, ref int damage)
    {
        if (defender.saturnRings <= 0 || damage <= 0) return;
        int before = damage;
        damage = Mathf.Max(1, Mathf.RoundToInt(damage * (1f - Mathf.Clamp(defender.saturnAbsorb, 0f, 0.95f))));
        int taken = before - damage;
        defender.saturnRings--;
        var src = defender.saturnSource;
        BattleLog.From(src, () =>
        {
            BattleLog.Status(defender, $"<color=#{Color}>[Saturn] A ring takes {taken} damage and fades ({defender.saturnRings} left)</color>");
            if (src != null && BattleRandom.Value < Mathf.Clamp01(defender.saturnAccel)) Accelerate(defender, src, 1, "a fading ring");
        });
    }

    /// <summary>A number that grows with rarity but not with the Alignment's 50% (Mercury's damage bonus, which stays for good).</summary>
    public static float RarityOnly(CardRuntime self, float v) => v * Mathf.Max(0.1f, self.talentPower) / Mathf.Max(0.05f, self.powerMultiplier);
}

/// <summary>
/// Four Symbols series (Dec 2026): four guardians. Each awakens once, when its condition is met, and keeps its buff for the rest of
/// the battle. A guardian's card always counts as its element and element disadvantage can't hurt it.
/// </summary>
public static class FourSymbols
{
    public const string Color = "80E27E";

    public static void Awakens(CardRuntime self, Talent t, string what) =>
        BattleLog.Status(self, $"<color=#{Color}>[Four Symbols] {t.DisplayName.ToUpperInvariant()} AWAKENS! {what}</color>");

    /// <summary>After any HP loss: Vermilion Bird awakens the first time its side drops under its threshold.</summary>
    public static void AfterHpLoss(CardRuntime card)
    {
        if (card == null || card.talents.Count == 0 || !card.IsAlive) return;
        foreach (var t in card.talents)
            if (t is VermilionBird vb) { vb.Check(card); break; }
    }

    /// <summary>Azure Dragon: the first attack of the round landed: the ENEMIES lose SPD for good.</summary>
    public static void DragonSlows(BattleEngine e, CardRuntime attacker, CardRuntime defender)
    {
        if (e == null || attacker.dragonSlow <= 0f || attacker.dragonSource == null) return;
        int cut = Mathf.Max(1, Mathf.RoundToInt(defender.baseSpeed * attacker.dragonSlow));
        e.ApplyStatChange(attacker, attacker.dragonSource, () => defender.speed = Mathf.Max(1, defender.speed - cut));
        BattleLog.Status(defender, $"<color=#{Color}>[Azure Dragon] The sure strike slows {defender.DisplayName}: -{cut} SPD for good</color>");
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
            case TalentSeries.FourSymbols:
                return "Each guardian awakens once, when its condition is met, and keeps its buff for the rest of the battle.\n" +
                       "\u2022 A Four Symbols talent's card always counts as its guardian's element: Azure Dragon TREE, White Tiger LIGHTNING, " +
                       "Vermilion Bird FIRE, Black Tortoise WATER (a card whose element is already fixed by a weather or another series keeps it). " +
                       "Element weaknesses can't hurt it, weather included.\n" +
                       "\u2022 The card shows the guardian's chip: how close it is to awakening, then AWAKE.";
            case TalentSeries.SolarSystem:
                return "Each planet talent orbits at its own speed: it completes an orbit every N rounds (round 1 is the first, so a 2-round orbit " +
                       "completes in rounds 2, 4, 6...). When it completes an orbit, an active planet is used without spending any Mana, and a passive planet fires its effect.\n" +
                       $"\u2022 PLANETARY ALIGNMENT: when 2 or more of YOUR planets complete an orbit in the same round, their effects that round are 50% stronger " +
                       $"and ALLIES get +{SolarSystem.SeriesAlign * 100f:0}% to all stats (ATK, DEF and SPD) for that round.\n" +
                       "\u2022 The Sun Core and the Comet have no orbit: they don't count toward an Alignment.\n" +
                       "\u2022 The number at the bottom left of a card shows how many turns are left until its planets align " +
                       "(or until its next orbit when no other planet can align with it). Hover it for every planet's orbit.\n" +
                       "\u2022 Active planets can still be cast with Mana as usual.";
            case TalentSeries.Alchemy:
                return "YOUR TEAM carries a pouch of up to 3 ingredients: Metalloids, Minerals and Pigments (each Alchemy talent says how ALLIES get its own). " +
                       "When the pouch holds 3, they are brewed into potions at once, for free:\n" +
                       "\u2022 3 of the same: that ingredient's strong potion (its 3-ingredient value).\n" +
                       "\u2022 2 + 1: the potion of the 2 (its 2-ingredient value) and a weak potion of the odd one (its 1-ingredient value).\n" +
                       $"\u2022 3 different: an ELIXIR: ALLIES heal {P(Alchemy.ElixirHeal(null))} of max HP and lose every debuff.\n" +
                       "\u2022 The pouch is shown next to YOUR TEAM in the battle. A potion whose talent YOUR TEAM doesn't have (made by the Philosopher's Stone) uses that talent's numbers.";
            case TalentSeries.PokerHand:
                return "YOUR TEAM holds a hand of playing cards (a normal 52-card deck: no card twice in a hand). Every normal attack of ALLIES that lands deals a card; " +
                       "at 5 cards the hand is played and scored:\n" +
                       "\u2022 HIGH CARD 1.5, ONE PAIR 2, TWO PAIR 3, THREE OF A KIND 4, STRAIGHT 5, FLUSH 6, FULL HOUSE 7, FOUR OF A KIND 8, STRAIGHT FLUSH 9, " +
                       "ROYAL FLUSH 10, FIVE OF A KIND 15 (only with the Joker).\n" +
                       $"\u2022 The next normal attack of a Poker Hand card that lands deals {P(PokerHand.BonusPerScore(null))} x Score more damage " +
                       "(FOUR OF A KIND: 1000 damage becomes 5000).\n" +
                       "\u2022 A new hand played while a bonus waits keeps the bigger bonus. The hand is shown as small cards next to YOUR TEAM in the battle.";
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
