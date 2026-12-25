using System;
using System.Collections.Generic;
using UnityEngine;

public enum BattleState
{
    Ongoing,
    PlayerWon,
    EnemyWon,
    Draw
}

/// <summary>
/// Pure C# 1v1 Anigame battle simulation (no MonoBehaviour, no timing).
/// Call Begin() once, then Step() repeatedly: each Step executes exactly one card's turn and appends
/// BattleEvents to <see cref="Events"/>. The UI replays those events with animations; editor tools and
/// BattleSystem can call RunToEnd() for an instant result.
/// </summary>
public class BattleEngine
{
    public CardRuntime Player { get; }
    public CardRuntime Enemy { get; }
    public int Round { get; private set; }
    public BattleState State { get; private set; } = BattleState.Ongoing;
    public bool IsOver => State != BattleState.Ongoing;

    /// <summary>After this many rounds the battle is a draw (prevents endless stalls).</summary>
    public int MaxRounds = 50;

    /// <summary>From this round on both fighters enrage (like Anigame raid bosses): +EnragePercent% base ATK every round.</summary>
    public int EnrageStartRound = 20;
    public int EnragePercent = 10;

    public readonly List<BattleEvent> Events = new List<BattleEvent>();

    /// <summary>Card whose turn is being executed (used to attribute damage events).</summary>
    public CardRuntime CurrentActor { get; private set; }
    /// <summary>The talent whose hook is running (recorded on events for saved battle logs only).</summary>
    public Talent SourceTalent { get; internal set; }

    /// <summary>The fighter whose active talent is running right now (Mirror Coat, Blind's skill fumble...), or null.</summary>
    public CardRuntime ActiveCaster { get; private set; }
    /// <summary>Dec 2026: counts every skill cast (Alchemy's Metalloids: one ingredient per skill, however many hits).</summary>
    public int CastId { get; private set; }

    /// <summary>True while the stat rules (Purify, Chaotic, Blackhole...) rewrite the stats of a talent call.</summary>
    public bool InStatRules { get; private set; }

    /// <summary>True while a Chaotic card heals from reversed stats (no new Chaotic heal from what that heal causes).</summary>
    public bool ChaoticHealing { get; private set; }

    /// <summary>True while Spell Echo re-casts an active (it costs nothing: Overcharge spends no Mana then).</summary>
    public bool Echoing { get; private set; }

    /// <summary>A campaign LOC floor battle (set by BattleScreen): Aura Farming's instant win only works there.</summary>
    public bool CampaignFloor;
    /// <summary>The seed of this battle's random numbers (saved battle logs: the web Battle Simulator replays the battle exactly).</summary>
    public int Seed { get; private set; }

    /// <summary>Counts every card turn of the battle (Spell Echo: once per turn).</summary>
    public int TurnIndex { get; private set; }

    /// <summary>Lunar Phase series: the moon's step (0 NEW MOON, 1 CRESCENT, 2 FULL MOON, 3 CRESCENT). It starts at NEW MOON.</summary>
    public int MoonStep { get; private set; }
    public MoonPhase Moon => LunarCycle.PhaseOf(MoonStep);
    public MoonPhase AdvanceMoon()
    {
        MoonStep = (MoonStep + 1) % 4;
        Player.moonSeen = Enemy.moonSeen = MoonStep;
        return Moon;
    }

    /// <summary>Yin &amp; Yang series (Dec 2026): the Balance meter, from -5 (YIN) to +5 (YANG), 0 at the start. On only when a
    /// Yin &amp; Yang talent is in the battle.</summary>
    public int Balance { get; private set; }
    public bool BalanceOn { get; private set; }

    /// <summary>Moves the meter (clamped to -5..+5). Returns how much it really moved.</summary>
    public int ShiftBalance(int delta, CardRuntime by)
    {
        if (!BalanceOn || delta == 0) return 0;
        int was = Balance;
        Balance = Mathf.Clamp(Balance + delta, -YinYang.Max, YinYang.Max);
        if (Balance != was && by != null)
            BattleLog.Status(by, $"<color=#C8C8D8>[Yin & Yang] {by.ActorName} pushes the Balance toward {(delta < 0 ? Talent.YinWord : Talent.YangWord)}: {YinYang.Describe(Balance)}</color>");
        return Balance - was;
    }

    public void SetBalance(int value) { if (BalanceOn) Balance = Mathf.Clamp(value, -YinYang.Max, YinYang.Max); }

    /// <summary>The attack hit being made right now (null between attacks): talents can tell a skill hit (Flurry) from a normal attack.</summary>
    public AttackOptions CurrentAttack { get; private set; }

    /// <summary>Calls a hook on every talent of both sides (series events: the moon...). Inside a talent call it runs directly.</summary>
    public void RunAllTalents(Action<Talent, CardRuntime, CardRuntime> call)
    {
        foreach (var side in new[] { Player, Enemy })
            foreach (var t in side.talents.ToArray())
            {
                if (t == null) continue;
                var s = side;
                if (guardDepth > 0)
                {
                    float prev = s.talentPower;
                    var prevSource = SourceTalent;
                    s.talentPower = s.PowerOf(t);
                    SourceTalent = t;
                    try { call(t, s, s.opponent); }
                    catch (Exception ex) { Debug.LogException(ex); }
                    finally { s.talentPower = prev; SourceTalent = prevSource; }
                }
                else Guarded(s, t, () => call(t, s, s.opponent));
            }
    }

    CardRuntime first;
    CardRuntime second;
    int turnInRound; // 0 = first card acts next, 1 = second card acts next
    bool begun;

    public BattleEngine(CardRuntime player, CardRuntime enemy, int seed = 0)
    {
        Player = player ?? throw new ArgumentNullException(nameof(player));
        Enemy = enemy ?? throw new ArgumentNullException(nameof(enemy));
        Player.isPlayer = true;
        Enemy.isPlayer = false;
        Player.opponent = Enemy;
        Enemy.opponent = Player;
        Seed = seed;
        BattleRandom.Seed(seed);
        // Round limit and enrage follow the HP multiplier (longer fights when HP is higher)
        MaxRounds = GameRules.MaxRounds;
        EnrageStartRound = GameRules.EnrageStartRound;
        EnragePercent = GameRules.EnragePercent;
    }

    /// <summary>Triggers battle-start talents. Set runEnemyStart=false when a new player card swaps in
    /// against an enemy that is already in the fight (relay battles).</summary>
    public void Begin(bool runPlayerStart = true, bool runEnemyStart = true)
    {
        if (begun) return;
        begun = true;
        BattleLog.Attach(this);
        try
        {
            var start = Emit(BattleEventType.BattleStart, Player, Enemy);
            start.text = $"<b>{Player.DisplayName}</b> vs <b>{Enemy.DisplayName}</b>";
            start.elementMultiplier = DamageCalculator.ElementMul(Player, Enemy);

            // Strongest Hero buff: small chance the enemy starts at half HP
            if (runPlayerStart && Player.strongestHeroChance > 0f && BattleRandom.Value < Player.strongestHeroChance)
            {
                Enemy.health = Mathf.Max(1, Enemy.health - Enemy.maxHealth / 2);
                var sh = Emit(BattleEventType.Info, Player, Enemy);
                sh.text = $"<color=#FFD54F>STRONGEST HERO! {Enemy.DisplayName} loses 50% HP</color>";
            }

            RememberStart(Player); // saved battle logs (web Battle Simulator): the talents and stats before battle-start talents
            RememberStart(Enemy);
            Backfire.Prepare(Player); // before any battle-start talent, so the first debuffs already bounce
            Backfire.Prepare(Enemy);
            TimeDilation.Prepare(Player); // timed buffs given at battle start already follow it
            TimeDilation.Prepare(Enemy);
            if (LunarCycle.InBattle(this)) Player.moonSeen = Enemy.moonSeen = MoonStep; // the moon chip
            BalanceOn = YinYang.InBattle(this);                                           // the Balance meter
            if (runPlayerStart) BattleStartTalents(Player, Enemy);
            if (runEnemyStart) BattleStartTalents(Enemy, Player);
            Underdog.TickRound(this);
            CurrentActor = null;
            CheckBattleEnd();
        }
        finally
        {
            BattleLog.Detach(this);
        }
    }

    static void RememberStart(CardRuntime c)
    {
        if (c == null) return;
        c.startTalents = new List<string>();
        foreach (var t in c.talents) if (t != null) c.startTalents.Add(t.DisplayName);
        c.startEvasion = c.evasion;
        c.startLifesteal = c.lifesteal;
        c.startCrit = c.critRate;
        c.startElement = c.element;
        if (c.IsTeam)
            foreach (var m in c.members)
            {
                m.startTalents = new List<string>();
                foreach (var t in m.talents) if (t != null) m.startTalents.Add(t.DisplayName);
                m.startElement = m.element;
            }
    }

    /// <summary>Executes the next card's turn. Returns false if the battle is already over.</summary>
    public bool Step()
    {
        if (!begun) Begin();
        if (IsOver) return false;

        if (Player.IsTeam || Enemy.IsTeam) return StepTeam();

        BattleLog.Attach(this);
        try
        {
            if (turnInRound == 0)
            {
                Round++;
                if (Round > MaxRounds)
                {
                    Round = MaxRounds;
                    Finish(BattleState.Draw, "Time limit reached");
                    return false;
                }
                DetermineTurnOrder();
                var rs = Emit(BattleEventType.RoundStart, first, second);
                rs.text = $"<color=#9AA4B5>- Round {Round} -</color>";
                if (Round >= EnrageStartRound) ApplyEnrage();
                AnnounceHealingFatigue();
                WeatherTalent.TickRound(this); // Weather talents hit both sides every round
                YinYang.TickRound(this);       // Sun's Grace / Shadow's Grip (start of every round)
                if (SolarSystem.TickRound(this)) DetermineTurnOrder(); // planets orbit (Mercury's SPD, Alignment's +SPD count this round)
                Underdog.TickRound(this);      // Underdog follows the ENEMIES' lead every round
            }

            CardRuntime actor = turnInRound == 0 ? first : second;
            CardRuntime target = actor == Player ? Enemy : Player;
            turnInRound = (turnInRound + 1) % 2;

            ExecuteTurn(actor, target);
            CurrentActor = null;
            CheckBattleEnd();
        }
        finally
        {
            BattleLog.Detach(this);
        }
        return true;
    }

    /// <summary>Runs the whole battle instantly.</summary>
    public BattleState RunToEnd()
    {
        Begin();
        int guard = 0;
        while (!IsOver && guard++ < 10000) Step();
        return State;
    }

    bool enrageOffShown;

    void ApplyEnrage()
    {
        if (Player.finalCountdown || Enemy.finalCountdown) // Final Countdown: no battle damage boost for anyone
        {
            if (!enrageOffShown)
            {
                enrageOffShown = true;
                var off = Emit(BattleEventType.Info, null, null);
                off.text = "<color=#FF8A80>[Final Countdown] No enrage in this battle</color>";
            }
            return;
        }
        foreach (var card in new[] { Player, Enemy })
        {
            if (!card.IsAlive) continue;
            card.attack += Mathf.Max(1, card.baseAttack * EnragePercent / 100);
        }
        var e = Emit(BattleEventType.Info, null, null);
        e.text = $"<color=#FF6B6B>ENRAGE! Both fighters gain +{EnragePercent}% ATK</color>";
    }

    void DetermineTurnOrder()
    {
        // Faster card acts first; ties go to the player. Re-evaluated every round because speed can change.
        if (Player.TotalSpeed >= Enemy.TotalSpeed) { first = Player; second = Enemy; }
        else { first = Enemy; second = Player; }
    }

    void ExecuteTurn(CardRuntime attacker, CardRuntime defender)
    {
        if (!attacker.IsAlive || !defender.IsAlive) return;
        CurrentActor = attacker;
        TurnIndex++;

        var ts = Emit(BattleEventType.TurnStart, attacker, defender);
        ts.text = $"{attacker.DisplayName}'s turn";

        // Burn, Poison, Regeneration, countdowns, Stun / Freeze / Sleep
        bool canAct = StatusEffects.ProcessStatusEffects(attacker);
        if (!attacker.IsAlive) return;
        if (!canAct)
        {
            var skip = Emit(BattleEventType.TurnSkipped, attacker, defender);
            skip.text = $"<color=#FFE14D>{attacker.DisplayName} is {attacker.skipReason ?? "stunned"} and skips the turn!</color>";
            if (defender.IsAlive) RunTalents(defender, attacker, t => t.OnEnemyWhiff(defender, attacker)); // Opportunist
            Song.OnSkip(this, attacker); // Lullaby
            attacker.TickBuffs();
            StatusEffects.EndOfTurn(attacker);
            return;
        }

        RunTalents(attacker, defender, t => t.OnTurnStart(attacker, defender), true);
        if (!attacker.IsAlive || !defender.IsAlive) return;

        bool usedSkill = false;
        var active = attacker.silenceTurns == 0 ? attacker.NextActive(defender) : null;
        if (active != null)
        {
            int cost = CostWithTax(attacker, active, out int tax); // Tax Collector
            bool can = false;
            try { can = active.CanActivate(attacker, defender); } catch (Exception ex) { Debug.LogException(ex); }
            if (can && attacker.mana >= cost)
            {
                attacker.mana -= cost;
                PayTax(attacker, tax);
                attacker.AdvanceActive();
                var sk = Emit(BattleEventType.SkillActivated, attacker, defender);
                sk.text = $"<color=#6FD3FF>{attacker.DisplayName} uses <b>{active.DisplayName}</b>!</color>";
                sk.skill = active;
                CastActive(attacker, defender, active);
                usedSkill = true;
                if (defender.IsAlive && attacker.IsAlive)
                    RunTalents(defender, attacker, t => t.OnEnemySkill(defender, attacker));
            }
        }

        // The talent fires first, then the card still attacks (so buffs/debuffs are not a wasted turn).
        if (attacker.skipAttackThisTurn)
        {
            attacker.skipAttackThisTurn = false;
            var info = Emit(BattleEventType.Info, attacker, defender);
            info.text = $"<color=#FFB300>{attacker.DisplayName} {attacker.skipAttackText ?? "charges up instead of attacking"}</color>";
            attacker.skipAttackText = null;
        }
        else if (attacker.IsAlive && defender.IsAlive)
        {
            NormalAttack(attacker, defender, AttackOptions.Normal);
            // Haste: a faster card may attack twice
            if (attacker.IsAlive && defender.IsAlive && attacker.hasteChance > 0f && attacker.ActingSpeed > defender.TotalSpeed
                && BattleRandom.Value < attacker.hasteChance)
            {
                var h = Emit(BattleEventType.Info, attacker, defender);
                h.tag = "haste";
                h.text = $"<color=#00E5FF>[Haste] {attacker.ActorName} attacks again!</color>";
                NormalAttack(attacker, defender, new AttackOptions { extra = true });
            }
        }

        GainTurnMana(attacker, usedSkill);
        attacker.TickBuffs();
        StatusEffects.EndOfTurn(attacker);
    }

    // =====================================================================================
    // 3v3 team battle
    // Every card has its own SPD: each round all 6 cards act once, fastest first (re-checked before every turn,
    // so SPD changes apply at once; ties go to the player team, then card order). HP / ATK / DEF / mana / evasion and
    // statuses belong to the team. Team statuses (DoTs, regen, countdowns, buffs) tick once per round per team.
    // Stun / Freeze / Sleep skip only the team's next card. Actives can't be used in round 1; each card uses only
    // its own actives and pays their mana cost from the shared pool.
    // =====================================================================================
    readonly Dictionary<TeamMember, int> actedThisRound = new Dictionary<TeamMember, int>();
    int Acted(TeamMember m) => actedThisRound.TryGetValue(m, out int n) ? n : 0;
    static int Actions(TeamMember m) => Mathf.Max(1, m.actionsPerRound);
    /// <summary>SPD of a card's k-th turn this round: a card with several turns (a boss) takes them at full, 2/3, 1/3... SPD.</summary>
    static int ActionSpeed(TeamMember m, CardRuntime side, int k) => Mathf.Max(1, Mathf.RoundToInt(m.Speed(side) * (Actions(m) - k) / (float)Actions(m)));
    readonly HashSet<CardRuntime> tickedThisRound = new HashSet<CardRuntime>();

    bool StepTeam()
    {
        BattleLog.Attach(this);
        try
        {
            var next = NextTeamActor(out var team);
            if (next == null || Round == 0)
            {
                Round++;
                if (Round > MaxRounds)
                {
                    Round = MaxRounds;
                    Finish(BattleState.Draw, "Time limit reached");
                    return false;
                }
                actedThisRound.Clear();
                tickedThisRound.Clear();
                var rs = Emit(BattleEventType.RoundStart, Player, Enemy);
                rs.text = $"<color=#9AA4B5>- Round {Round} -</color>";
                if (Round >= EnrageStartRound) ApplyEnrage();
                AnnounceHealingFatigue();
                WeatherTalent.TickRound(this); // Weather talents hit both sides every round
                YinYang.TickRound(this);       // Sun's Grace / Shadow's Grip (start of every round)
                SolarSystem.TickRound(this);   // planets orbit: free casts, Planetary Alignment
                Underdog.TickRound(this);      // Underdog follows the ENEMIES' lead every round
                next = NextTeamActor(out team);
                if (next == null) { Finish(BattleState.Draw, "No cards"); return false; }
            }
            actedThisRound[next] = Acted(next) + 1;
            var foe = team == Player ? Enemy : Player;
            ExecuteTeamTurn(team, next, foe);
            team.currentMember = null;
            foe.currentMember = null;
            CurrentActor = null;
            CheckBattleEnd();
        }
        finally
        {
            BattleLog.Detach(this);
        }
        return true;
    }

    /// <summary>The fastest card that hasn't acted this round (null when the round is over).</summary>
    TeamMember NextTeamActor(out CardRuntime team)
    {
        TeamMember best = null;
        team = null;
        int bestSpd = int.MinValue;
        foreach (var side in new[] { Player, Enemy })
        {
            if (!side.IsTeam) continue;
            foreach (var m in side.members)
            {
                if (Acted(m) >= Actions(m)) continue;
                int spd = ActionSpeed(m, side, Acted(m));
                if (spd > bestSpd) { best = m; team = side; bestSpd = spd; } // strict: ties keep the player team / lower index
            }
        }
        return best;
    }

    /// <summary>Order of the cards that still act this round (for the UI / logs).</summary>
    public List<TeamMember> TeamTurnOrder()
    {
        var all = new List<(TeamMember m, CardRuntime t, int spd)>();
        foreach (var side in new[] { Player, Enemy })
            if (side.IsTeam)
                foreach (var m in side.members)
                    for (int k = Acted(m); k < Actions(m); k++) all.Add((m, side, ActionSpeed(m, side, k)));
        all.Sort((a, b) =>
        {
            int c = b.spd.CompareTo(a.spd);
            if (c != 0) return c;
            c = (a.t == Player ? 0 : 1).CompareTo(b.t == Player ? 0 : 1);
            return c != 0 ? c : a.m.index.CompareTo(b.m.index);
        });
        var list = new List<TeamMember>();
        foreach (var x in all) list.Add(x.m);
        return list;
    }

    bool IsLastOfTeam(CardRuntime team)
    {
        foreach (var m in team.members) if (Acted(m) < Actions(m)) return false;
        return true;
    }

    void ExecuteTeamTurn(CardRuntime team, TeamMember m, CardRuntime foe)
    {
        if (!team.IsAlive || !foe.IsAlive) return;
        team.currentMember = m;
        CurrentActor = team;
        TurnIndex++;

        var ts = Emit(BattleEventType.TurnStart, team, foe);
        ts.text = $"{m.name} ({team.DisplayName}) - SPD {m.Speed(team)}";

        // Team statuses tick once per round, on the team's first card
        if (tickedThisRound.Add(team))
        {
            StatusEffects.TickStatuses(team);
            if (!team.IsAlive) return;
        }

        bool last = IsLastOfTeam(team);
        if (!StatusEffects.ConsumeSkip(team))
        {
            var skip = Emit(BattleEventType.TurnSkipped, team, foe);
            skip.text = $"<color=#FFE14D>{m.name} is {team.skipReason ?? "stunned"} and skips the turn!</color>";
            if (foe.IsAlive) RunTalents(foe, team, t => t.OnEnemyWhiff(foe, team)); // Opportunist
            team.currentMember = m;
            Song.OnSkip(this, team); // Lullaby
            if (last) EndTeamRound(team);
            return;
        }

        RunTalents(team, foe, t => t.OnTurnStart(team, foe), true);
        if (!team.IsAlive || !foe.IsAlive) return;

        bool usedSkill = false;
        var active = Round >= 2 && team.silenceTurns == 0 ? team.NextActiveOf(m, foe) : null;
        if (active != null)
        {
            int cost = CostWithTax(team, active, out int tax); // Tax Collector
            bool can = false;
            try { can = active.CanActivate(team, foe); } catch (Exception ex) { Debug.LogException(ex); }
            if (can && team.mana >= cost)
            {
                team.mana -= cost;
                PayTax(team, tax);
                m.nextActive++;
                var sk = Emit(BattleEventType.SkillActivated, team, foe);
                sk.text = $"<color=#6FD3FF>{m.name} uses <b>{active.DisplayName}</b>! ({cost} mana)</color>";
                sk.skill = active;
                CastActive(team, foe, active);
                team.currentMember = m; // a talent may have switched the acting card (Counter Stance...)
                usedSkill = true;
                if (foe.IsAlive && team.IsAlive)
                    RunTalents(foe, team, t => t.OnEnemySkill(foe, team));
            }
        }

        if (team.skipAttackThisTurn)
        {
            team.skipAttackThisTurn = false;
            var info = Emit(BattleEventType.Info, team, foe);
            info.text = $"<color=#FFB300>{m.name} {team.skipAttackText ?? "charges up instead of attacking"}</color>";
            team.skipAttackText = null;
        }
        else if (team.IsAlive && foe.IsAlive)
        {
            NormalAttack(team, foe, AttackOptions.Normal);
            team.currentMember = m;
            float haste = Mathf.Max(m.hasteChance, team.hasteChance); // 3v3: Haste is the Haste card's own
            if (team.IsAlive && foe.IsAlive && haste > 0f && m.Speed(team) > foe.TotalSpeed
                && BattleRandom.Value < haste)
            {
                var h = Emit(BattleEventType.Info, team, foe);
                h.tag = "haste";
                h.text = $"<color=#00E5FF>[Haste] {m.name} attacks again!</color>";
                NormalAttack(team, foe, new AttackOptions { extra = true });
            }
        }

        GainTurnMana(team, usedSkill);
        if (last) EndTeamRound(team);
    }

    /// <summary>After the team's last card of the round: timed buffs and Blind / Hex counters tick once.</summary>
    void EndTeamRound(CardRuntime team)
    {
        team.TickBuffs();
        StatusEffects.EndOfTurn(team);
    }

    /// <summary>Options for one attack hit (normal attack, Haste's extra attack, Counter Stance, Flurry...).</summary>
    public class AttackOptions
    {
        public float multiplier = 1f;
        public bool counter;     // Counter Stance riposte: can't be countered, no mana for the attacker
        public bool extra;       // Haste's second attack
        public bool skillHit;    // hit from an active talent (Flurry, Assassinate): no blind/hypnotize/charge checks
        public bool forceCrit;
        public bool unevadable;
        public bool bonus;       // Opportunist's free strike: can't be countered and doesn't trigger Opportunist again
        public bool noCrit;      // Opportunist's free strike can't crit
        public bool potion;      // Alchemy: a Pigments Potion attack (a lower chance to give Pigments)
        public bool ricochet;    // Ricochet's follow-up: its miss doesn't ricochet again
        public static AttackOptions Normal => new AttackOptions();
    }

    /// <summary>Counter Stance: hit back right away after an evade (weaker, no mana, can't be countered).</summary>
    void CounterStrike(CardRuntime defender, CardRuntime attacker)
    {
        if (defender == null || attacker == null || !defender.counterStance || !defender.IsAlive || !attacker.IsAlive) return;
        var prevMember = defender.currentMember;
        var prevAttacker = attacker.currentMember;
        if (defender.IsTeam) defender.currentMember = defender.members[BattleRandom.Range(0, defender.members.Count)];
        var c = Emit(BattleEventType.Info, defender, attacker);
        c.tag = "counter";
        c.text = $"<color=#FFB300>[Counter Stance] {defender.ActorName} strikes back!</color>";
        NormalAttack(defender, attacker, new AttackOptions { counter = true, multiplier = defender.counterDamage });
        defender.currentMember = prevMember;
        attacker.currentMember = prevAttacker;
    }

    /// <summary>
    /// Counter Stance: skill damage (Elemental Strike, Song of Swiftness, Life Sap...) can be evaded with the card's evasion
    /// chance. An evade gives +5 Mana, runs the evade talents and the counter. Returns true if the damage was evaded.
    /// </summary>
    public bool TryEvadeSkill(CardRuntime defender)
    {
        if (defender == null || !defender.IsAlive || !defender.counterStance || defender.sleepTurns > 0 || defender.frozen) return false;
        if (MarkedFor(defender, defender.opponent)) return false; // True Sight's mark: the marking card's skills can't be evaded
        if (!BattleRandom.Chance(GameRules.EvadeChance(defender.evasion))) return false;
        var attacker = defender.opponent;
        var ev = Emit(BattleEventType.Evaded, attacker, defender);
        ev.elementMultiplier = attacker != null ? DamageCalculator.ElementMul(attacker, defender) : 1f;
        ev.text = $"<color=#C9D1DC>[Counter Stance] {defender.DisplayName} evades the skill!</color>";
        defender.GainMana(5);
        Song.OnEvade(this, defender); // Lullaby
        RunTalents(defender, attacker, t => t.OnEvade(defender, attacker));
        CounterStrike(defender, attacker);
        return true;
    }

    /// <summary>
    /// Tax Collector: the cost of an active of a taxed card, with the tax on top (1v1: the Mana bar grows to hold it, once).
    /// tax = the extra part, which the collector gets when the active is cast.
    /// </summary>
    static int CostWithTax(CardRuntime caster, ActiveTalent active, out int tax)
    {
        tax = 0;
        if (!caster.IsTeam && (caster.manaTax <= 0f || caster.taxCollector == null)) return active.GetManaCost(caster);
        if (caster.manaTax <= 0f || caster.taxCollector == null) return Mathf.Max(1, active.TeamCost(caster));
        int untaxed;
        if (caster.IsTeam) untaxed = Mathf.Max(1, active.TeamCost(caster));
        else
        {
            int bar = caster.maxMana;
            caster.maxMana = Mathf.Max(1, bar - caster.taxBarExtra); // the cost as it would be without the tax room
            untaxed = active.GetManaCost(caster);
            caster.maxMana = bar;
        }
        int taxed = Mathf.CeilToInt(untaxed * (1f + caster.manaTax));
        if (!caster.IsTeam && taxed > caster.maxMana)
        {
            caster.taxBarExtra += taxed - caster.maxMana;
            caster.maxMana = taxed;
        }
        taxed = Mathf.Min(taxed, Mathf.Max(untaxed, caster.maxMana)); // never more than the bar can hold
        tax = Mathf.Max(0, taxed - untaxed);
        return taxed;
    }

    static void PayTax(CardRuntime caster, int tax)
    {
        var to = caster.taxCollector;
        if (tax <= 0 || to == null || !to.IsAlive) return;
        BattleLog.Status(to, $"<color=#FFD54F>[Tax Collector] {to.DisplayName} collects {tax} Mana of tax</color>");
        to.GainMana(tax);
    }

    /// <summary>True Sight: the defender is marked against this attacker (3v3: only the card that marked it).</summary>
    public static bool MarkedFor(CardRuntime defender, CardRuntime attacker) =>
        defender != null && defender.markedTurns > 0 && (defender.markOwner == null || attacker == null || defender.markOwner == attacker.currentMember);

    /// <summary>Every enemy card of a fighter (one today; team battles can return several).</summary>
    public List<CardRuntime> EnemiesOf(CardRuntime c) => new List<CardRuntime> { c == Player ? Enemy : Player };

    /// <summary>Lets active talents make attack hits that count as normal-attack damage.</summary>
    public void PerformAttack(CardRuntime attacker, CardRuntime defender, AttackOptions options)
    {
        if (attacker == null || defender == null || !attacker.IsAlive || !defender.IsAlive) return;
        NormalAttack(attacker, defender, options ?? new AttackOptions { skillHit = true });
    }

    /// <summary>Casts an active talent (the mana is already paid), then runs the caster's after-cast talents (Spell Echo, Mana Conduit).</summary>
    void CastActive(CardRuntime caster, CardRuntime foe, ActiveTalent active)
    {
        var prev = ActiveCaster;
        ActiveCaster = caster;
        CastId++;
        var member = caster.currentMember;
        try { Guarded(caster, active, () => active.Activate(caster, foe)); }
        finally { ActiveCaster = prev; }
        caster.currentMember = member;
        Alchemy.RunPending(caster); // a Pigments Potion brewed by the skill (Philosopher's Stone) or its hits
        Alchemy.RunPending(foe);
        caster.currentMember = member;
        if (caster.IsAlive && foe.IsAlive) RunTalents(caster, foe, t => t.OnOwnSkill(caster, foe, active));
        caster.currentMember = member;
    }

    /// <summary>Spell Echo: casts an active talent again at once, at a share of its power, for free.</summary>
    public void EchoSkill(CardRuntime caster, CardRuntime foe, ActiveTalent active, float power)
    {
        if (caster == null || foe == null || active == null || !caster.IsAlive || !foe.IsAlive) return;
        bool can = false;
        try { can = active.CanActivate(caster, foe); } catch (Exception ex) { Debug.LogException(ex); }
        if (!can) return;
        var e = Emit(BattleEventType.SkillActivated, caster, foe);
        e.text = $"<color=#B388FF>[Spell Echo] {active.DisplayName} echoes at {power * 100f:0}% power!</color>";
        e.skill = active;
        float prevMul = caster.powerMultiplier;
        caster.powerMultiplier = prevMul * Mathf.Max(0.05f, power);
        var prev = ActiveCaster;
        ActiveCaster = caster;
        CastId++;
        var member = caster.currentMember;
        bool wasEcho = Echoing;
        Echoing = true;
        try { Guarded(caster, active, () => active.Activate(caster, foe)); }
        finally { ActiveCaster = prev; caster.powerMultiplier = prevMul; caster.currentMember = member; Echoing = wasEcho; }
        Alchemy.RunPending(caster);
        Alchemy.RunPending(foe);
        caster.currentMember = member;
    }

    /// <summary>Solar System: a planet completed its orbit. An active planet casts for free (no Mana), a passive one fires its orbit
    /// effect. power: 1.5 during a Planetary Alignment. 3v3: it acts as the planet's own card.</summary>
    public void OrbitFire(CardRuntime side, CardRuntime foe, SolarSystem.Orbit o, float power, bool aligned)
    {
        if (side == null || foe == null || o == null || o.talent == null || !side.IsAlive || !foe.IsAlive) return;
        var member = side.currentMember;
        if (side.IsTeam && o.owner != null) side.currentMember = o.owner;
        float prevMul = side.powerMultiplier;
        side.powerMultiplier = prevMul * Mathf.Max(0.05f, power);
        var prevCaster = ActiveCaster;
        var prevActor = CurrentActor;
        try
        {
            string boost = aligned ? $" <color=#FFE082>(ALIGNED: {power * 100f:0}% power)</color>" : "";
            if (o.talent is ActiveTalent a)
            {
                if (side.silenceTurns > 0)
                {
                    BattleLog.Status(side, $"<color=#FFA726>[Solar System] {a.DisplayName} completes an orbit, but {side.ActorName} is silenced</color>");
                    return;
                }
                bool can = false;
                try { can = a.CanActivate(side, foe); } catch (Exception ex) { Debug.LogException(ex); }
                if (!can) return;
                var e = Emit(BattleEventType.SkillActivated, side, foe);
                e.text = $"<color=#FFA726>[Orbit] {side.ActorName}'s <b>{a.DisplayName}</b> completes an orbit: free cast!</color>{boost}";
                e.skill = a;
                ActiveCaster = side;
                CastId++;
                CurrentActor = side;
                Guarded(side, a, () => a.Activate(side, foe));
            }
            else if (o.talent is IOrbitTalent p)
            {
                CurrentActor = side;
                BattleLog.Passive(side, $"<color=#FFA726>[Orbit] {side.ActorName}'s {o.talent.DisplayName} completes an orbit</color>{boost}");
                Guarded(side, o.talent, () => p.OnOrbit(side, foe));
            }
        }
        finally
        {
            ActiveCaster = prevCaster;
            CurrentActor = prevActor;
            side.powerMultiplier = prevMul;
            side.currentMember = member;
        }
        Alchemy.RunPending(side);
        Alchemy.RunPending(foe);
        side.currentMember = member;
    }

    /// <summary>Runs a talent that was just added in battle (Mimic, Gamble) as if the battle had started.</summary>
    public void InitTalent(CardRuntime owner, CardRuntime enemy, Talent t)
    {
        if (owner == null || t == null) return;
        if (t.Series == TalentSeries.YinYang) BalanceOn = true; // a copied Yin & Yang talent brings the meter
        Guarded(owner, t, () => t.OnBattleStart(owner, enemy));
        Guarded(owner, t, () => t.OnLearnedInBattle(owner, enemy)); // Nothingness punishes every copy
    }

    /// <summary>Runs a stat change with the stat rules (Blackhole, Chaotic...). Inside a talent call the rules
    /// already run at the end of that call, so the change is made directly.</summary>
    public void ApplyStatChange(CardRuntime owner, Talent t, Action change)
    {
        if (change == null) return;
        if (guardDepth > 0 || owner == null || t == null) { change(); return; }
        Guarded(owner, t, change);
    }

    /// <summary>The round's healing fatigue, announced at the start of every round after round 10.</summary>
    void AnnounceHealingFatigue()
    {
        if (!GameRules.HealingFatigueOn || Round <= GameRules.HealingFatigueAfterRound) return;
        int cut = Mathf.RoundToInt((1f - GameRules.HealingMultiplier(Round)) * 100f);
        var e = Emit(BattleEventType.Info, null, null);
        e.text = cut >= 100 ? "<color=#9CCC65>HEALING FATIGUE! Healing no longer works</color>" : $"<color=#9CCC65>HEALING FATIGUE! All healing received -{cut}%</color>";
    }

    void NormalAttack(CardRuntime attacker, CardRuntime defender, AttackOptions opt)
    {
        opt = opt ?? AttackOptions.Normal;
        var prevAttack = CurrentAttack;
        CurrentAttack = opt;
        try { NormalAttackCore(attacker, defender, opt); }
        finally { CurrentAttack = prevAttack; }
    }

    void NormalAttackCore(CardRuntime attacker, CardRuntime defender, AttackOptions opt)
    {
        attacker.lastAttackLanded = false;
        attacker.attackBoost = 0f;
        attacker.attackDrain = 0f;
        RunTalents(attacker, defender, t => t.OnBeforeAttack(attacker, defender), true);
        // Werewolf's empowered attack: set in OnBeforeAttack, used by this hit only
        float boost = attacker.attackBoost, drain = attacker.attackDrain;
        attacker.attackBoost = 0f;
        attacker.attackDrain = 0f;
        if (!attacker.IsAlive || !defender.IsAlive) return;

        // Bleed (Hemorrhage): every normal attack the bleeding card makes opens one stack
        if (!opt.skillHit && attacker.bleedStacks > 0)
        {
            attacker.bleedStacks--;
            int bleed = Mathf.Max(1, Mathf.RoundToInt(attacker.maxHealth * attacker.bleedPercent));
            BattleLog.From(attacker.bleedSource, () =>
            {
                BattleLog.Status(attacker, $"<color=#E53935>[Bleed] {attacker.ActorName} bleeds as it attacks ({attacker.bleedStacks} stacks left)</color>");
                attacker.TakeTrueDamage(bleed, DamageKind.Bleed);
            });
            if (!attacker.IsAlive) return;
        }

        float elementMul = DamageCalculator.ElementMul(attacker, defender);
        bool plain = !opt.skillHit && !opt.counter && !opt.bonus;

        // Hypnotize: chance to hit itself instead (stacks drop by one)
        if (plain && attacker.hypnoStacks > 0 && BattleRandom.Chance(attacker.hypnoChancePerStack * attacker.hypnoStacks))
        {
            // 3v3: the confused card hits with its full strength (no team scale), so it really hurts a 3-card pool
            float raw = DamageCalculator.NormalAttack(attacker, attacker, false) / Mathf.Max(0.01f, DamageCalculator.TeamScale(attacker));
            int self = Mathf.Max(1, Mathf.RoundToInt(raw * attacker.hypnoSelfDamage));
            attacker.hypnoStacks = Mathf.Max(0, attacker.hypnoStacks - 1);
            attacker.hypnoImmuneTurns = attacker.hypnoImmuneAfter > 0 ? attacker.hypnoImmuneAfter + 1 : 0; // the end of this turn already counts one
            BattleLog.From(attacker.hypnoSource, () => // saved battle logs credit the self-hit to the Hypnotize behind it
            {
                var hy = Emit(BattleEventType.Info, attacker, attacker);
                hy.tag = "hypno";
                hy.text = $"<color=#BA68C8>[Hypnotize] {attacker.ActorName} attacks itself!</color>";
                attacker.TakeSelfDamage(self, DamageKind.Normal, false);
            });
            return;
        }

        // Charge Attack (passive): above the HP threshold the card stores its attacks instead of hitting
        int chargeBonus = 0;
        if (plain && attacker.chargeAttackPassive)
        {
            // Stores a limited number of attacks, then releases (so two charging cards can't stall the battle forever)
            if (attacker.healthPercent > attacker.chargeAttackThreshold && attacker.chargeCount < attacker.chargeAttackMax)
            {
                int would = DamageCalculator.NormalAttack(attacker, defender, false);
                attacker.chargeStored += would;
                attacker.chargeCount++;
                var ch = Emit(BattleEventType.Info, attacker, defender);
                ch.tag = "charge";
                ch.text = $"<color=#FFB300>[Charge Attack] {attacker.DisplayName} stores {would} damage ({attacker.chargeCount}/{attacker.chargeAttackMax}, total {attacker.chargeStored})</color>";
                return;
            }
            if (attacker.chargeStored > 0)
            {
                chargeBonus = Mathf.RoundToInt(attacker.chargeStored * attacker.chargeAttackRelease);
                attacker.chargeStored = 0;
                attacker.chargeCount = 0;
                var rel = Emit(BattleEventType.Info, attacker, defender);
                rel.tag = "release";
                rel.text = $"<color=#FFB300>[Charge Attack] {attacker.DisplayName} releases everything: +{chargeBonus} damage!</color>";
            }
        }

        // Azure Dragon (awakened): ALLIES' first attack each round can't miss (no Blind miss, no evasion)
        bool dragon = plain && attacker.dragonAwake && attacker.dragonRound != Round;
        if (dragon) attacker.dragonRound = Round;

        // Blind: chance to miss
        if (!dragon && plain && attacker.blindTurns > 0 && BattleRandom.Chance(attacker.blindMissChance))
        {
            Missed(attacker, defender, elementMul, $"<color=#B0BEC5>{attacker.DisplayName} is blinded and misses!</color>", true, opt);
            return;
        }

        // Charge Strike: xN and (by default) can't be evaded
        float mult = opt.multiplier;
        bool unevadable = opt.unevadable || dragon;
        if (plain && attacker.chargeStrikeReady && (attacker.chargeOwner == null || attacker.chargeOwner == attacker.currentMember)) // 3v3: the charging card's attack
        {
            attacker.chargeStrikeReady = false;
            mult *= attacker.chargeStrikeMultiplier;
            unevadable |= attacker.chargeStrikeUnevadable;
        }

        // Crit is rolled first so a Precision card's critical hits can skip the evasion check.
        // True Sight's mark: the marker's normal attacks crit more often, and nothing can be evaded
        int critRate = attacker.ActingCritRate;
        bool marked = MarkedFor(defender, attacker);
        if (!opt.skillHit && marked) critRate = Mathf.Min(100, critRate + defender.markCritBonus);
        // Moonblade: during CRESCENT MOON the enemy can't evade ALLIES' attacks, and the Moonblade card crits more
        bool crescent = Moon == MoonPhase.Crescent;
        if (crescent && attacker.moonbladeCrit > 0 && (!attacker.IsTeam || attacker.moonbladeOwner == null || attacker.currentMember == attacker.moonbladeOwner))
            critRate = Mathf.Min(100, critRate + attacker.moonbladeCrit);
        bool moonSight = crescent && attacker.moonbladeSight;
        bool isCrit = !opt.noCrit && (opt.forceCrit || BattleRandom.Chance(critRate));
        bool canEvade = !unevadable && !marked && !moonSight && !(isCrit && attacker.ActingCritIgnoresEvasion) && defender.sleepTurns <= 0 && !defender.frozen;

        // Evasion: the defender's rating goes through the diminishing-returns curve (max 75%)
        if (canEvade && BattleRandom.Chance(GameRules.EvadeChance(defender.evasion)))
        {
            Missed(attacker, defender, elementMul, $"<color=#C9D1DC>{defender.DisplayName} evaded the attack!</color>", false, opt);
            defender.GainMana(5);
            Song.OnEvade(this, defender); // Lullaby
            RunTalents(defender, attacker, t => t.OnEvade(defender, attacker));
            if (!opt.counter && !opt.bonus) CounterStrike(defender, attacker);
            return;
        }
        attacker.lastAttackLanded = true;

        int damage = Mathf.RoundToInt(DamageCalculator.NormalAttack(attacker, defender, isCrit) * mult) + chargeBonus;
        if (attacker.slayerPercent > 0f) // part of the attack, so 3v3 scales it like the rest of the hit
            damage += Mathf.RoundToInt(Mathf.Max(0, defender.health) * attacker.slayerPercent * DamageCalculator.TeamScale(attacker)); // current HP
        // Perfect Rhythm (3v3): ALLIES' next normal attack after a big Note consume hits harder
        if (!opt.skillHit && attacker.rhythmNextBoost > 0f)
        {
            boost += attacker.rhythmNextBoost;
            BattleLog.Status(attacker, $"<color=#F48FB1>[Perfect Rhythm] {attacker.ActorName} strikes on the beat: +{attacker.rhythmNextBoost * 100f:0.#}% damage</color>");
            attacker.rhythmNextBoost = 0f;
        }
        // Alchemy's Minerals Potion and Poker Hand's played hand: the next normal attack that lands hits harder
        // (not a Pigments Potion attack or a Ricochet follow-up: those small hits would waste it)
        int mineralsBurn = 0;
        float mineralsPower = 1f;
        if (!opt.skillHit && !opt.potion && !opt.ricochet)
        {
            boost += Alchemy.TakeMineralsBoost(attacker, out mineralsBurn, out mineralsPower);
            boost += PokerHand.TakeBonus(attacker);
        }
        if (boost > 0f) damage = Mathf.RoundToInt(damage * (1f + boost));

        // Sleep: attacks don't wake the target, but hitting a sleeping card deals less damage
        bool hitSleeper = defender.sleepTurns > 0 && defender.sleepDamageCut > 0f;
        if (hitSleeper) damage = Mathf.Max(1, Mathf.RoundToInt(damage * (1f - Mathf.Clamp01(defender.sleepDamageCut))));

        // Endurance: less damage from normal attacks, part of the blocked damage is reflected as true damage
        // (Piercing Edge weakens the reduction)
        int reflect = 0, enduranceBlocked = 0;
        // Knight (was Thief): its card's hits ignore barriers and damage reduction (Endurance too); its teammates' hits shield the enemy
        bool thiefHit = attacker.thief && (!attacker.IsTeam || attacker.thiefOwner == null || attacker.currentMember == attacker.thiefOwner);
        bool thiefMate = attacker.thief && attacker.IsTeam && attacker.thiefOwner != null && attacker.currentMember != attacker.thiefOwner;
        if (defender.hasEndurance && !thiefHit)
        {
            int original = damage;
            float keep = 1f - Mathf.Clamp01(defender.enduranceReduction) * (1f - Mathf.Clamp01(attacker.reductionPierce));
            damage = Mathf.Max(1, Mathf.RoundToInt(original * keep));
            enduranceBlocked = original - damage;
            reflect = Mathf.RoundToInt(enduranceBlocked * defender.enduranceReflect);
        }

        // Saturn: a ring takes part of the attack, then fades (it may speed Saturn's orbit up)
        if (defender.saturnRings > 0 && !thiefHit) SolarSystem.RingAbsorbs(defender, ref damage);

        foreach (var dt in defender.talents.ToArray())
        {
            try { dt.OnTakeDamage(defender, ref damage); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        var atk = Emit(BattleEventType.NormalAttack, attacker, defender);
        atk.crit = isCrit;
        atk.elementMultiplier = elementMul;
        string effect = ElementSystem.EffectivenessTag(elementMul); // element advantage: super effective, not very effective...
        atk.text = $"{attacker.ActorName} attacks{(isCrit ? " - <color=#FFB23D>CRITICAL!</color>" : "")}" + (effect.Length > 0 ? " - " + effect : "") +
                   (hitSleeper ? $" <color=#9FA8DA>(asleep: -{defender.sleepDamageCut * 100f:0}%)</color>" : "");

        // Infernus: part of the damage is dealt as true damage, and half of it heals the attacker
        // 3v3: the Infernus card's own attacks get it all; its allies' attacks get a share and don't heal
        bool infernusAlly = attacker.IsTeam && attacker.infernusOwner != null && attacker.currentMember != null && attacker.currentMember != attacker.infernusOwner;
        float infernus = attacker.infernusPercent * (infernusAlly ? attacker.infernusAllyShare : 1f);
        int trueDamage = infernus > 0f ? Mathf.RoundToInt(damage * infernus) : 0;
        float reductionScale = 1f - Mathf.Clamp01(attacker.reductionPierce);
        bool wasFull = attacker.fullScale;
        attacker.fullScale = true; // the hit is already team-scaled: its true part and its healing aren't cut again
        defender.bypassDefenses = thiefHit;
        int dealt = defender.TakeDamage(Mathf.Max(1, damage - trueDamage), isCrit ? DamageKind.Critical : DamageKind.Normal, reductionScale);
        if (trueDamage > 0 && defender.IsAlive)
        {
            int td = defender.TakeTrueDamage(trueDamage, DamageKind.True);
            dealt += td;
            if (attacker.infernusHeal > 0f && !infernusAlly) attacker.Heal(Mathf.RoundToInt(td * attacker.infernusHeal));
        }
        attacker.fullScale = wasFull;
        defender.bypassDefenses = false;
        attacker.lastDamageDealt = dealt;
        attacker.lastAttackWasCrit = isCrit;
        if (thiefHit && defender.shield > 0 && attacker.IsAlive)
        {
            int stolen = defender.shield;
            defender.shield = 0; defender.shieldTurns = 0; defender.shieldBurst = 0; defender.cloudBurn = 0;
            attacker.shield += stolen;
            BattleLog.Status(attacker, $"<color=#FFD54F>[Knight] {attacker.ActorName} steals a {stolen} barrier!</color>");
        }
        else if (thiefMate && dealt > 0 && defender.IsAlive && attacker.thiefShieldShare > 0f)
        {
            int gift = Mathf.Max(1, Mathf.RoundToInt(dealt * attacker.thiefShieldShare));
            defender.shield += gift;
            BattleLog.Status(defender, $"<color=#FFD54F>[Knight] {defender.DisplayName} gets a {gift} barrier (bait for the knight)</color>");
        }
        if (enduranceBlocked > 0 && attacker.IsAlive) attacker.ShatterHeal(enduranceBlocked); // Shatter Shield: what Endurance stopped

        if (reflect > 0 && attacker.IsAlive)
        {
            if (attacker.suppressReflect)
            {
                BattleLog.Status(attacker, $"<color=#FFCC80>[Shatter Shield] {attacker.DisplayName} ignores the Endurance reflect</color>");
                attacker.ShatterHeal(reflect);
            }
            else
            {
                BattleLog.Status(attacker, $"<color=#6FD3FF>[Endurance] {defender.DisplayName} reflects {reflect} damage!</color>");
                attacker.TakeTrueDamage(reflect, DamageKind.Reflect);
            }
        }

        // Werewolf: the empowered attack heals ALLIES
        if (drain > 0f && dealt > 0 && attacker.IsAlive)
        {
            attacker.fullScale = true;
            attacker.Heal(Mathf.Max(1, Mathf.RoundToInt(dealt * drain)));
            attacker.fullScale = wasFull;
        }

        // Elemental Reaction: the hit leaves an element mark (a different one reacts)
        if (attacker.reaction != null && !opt.skillHit && defender.IsAlive) ElementalReaction.Mark(attacker, defender);

        // Yin & Yang: a Light card's hit pushes the Balance toward YANG, a Dark card's toward YIN
        if (BalanceOn && !opt.skillHit) YinYang.OnHit(this, attacker);

        // Lifesteal (Blood Surge / Bloodthirster / Guts / Blood Pact)
        int lifesteal = attacker.ActingLifesteal;
        if (lifesteal > 0 && dealt > 0 && attacker.IsAlive)
        {
            attacker.fullScale = true;
            attacker.Heal(dealt * lifesteal / 100);
            attacker.fullScale = wasFull;
        }

        // Defender gains mana when hit
        defender.GainMana(5);
        if (mineralsBurn > 0 && defender.IsAlive) Alchemy.MineralsBurn(attacker, defender, mineralsBurn, mineralsPower);
        if (!opt.skillHit)
        {
            if (attacker.pokerHand != null && attacker.IsAlive) PokerHand.Deal(attacker, 1, "a hit lands");   // Poker Hand: every hit that lands deals a card
            if (defender.pouch != null && defender.IsAlive) Alchemy.OnNormalHitTaken(defender);              // Minerals
        }
        if (opt.counter) { } // the riposte gives the attacker no mana (mana is only gained per turn anyway)

        if (defender.IsAlive)
            RunTalents(defender, attacker, t => t.OnHitTaken(defender, attacker, dealt, isCrit));
        if (dragon && defender.IsAlive) FourSymbols.DragonSlows(this, attacker, defender); // Azure Dragon: the sure hit slows the ENEMIES for good
        RunTalents(attacker, defender, t => t.OnAfterAttack(attacker, defender), true);
        AfterAnyAttack(attacker, defender);
    }

    void Missed(CardRuntime attacker, CardRuntime defender, float elementMul, string text, bool miss, AttackOptions opt = null)
    {
        attacker.lastDamageDealt = 0;
        attacker.lastAttackWasCrit = false;
        var ev = Emit(BattleEventType.Evaded, attacker, defender);
        ev.elementMultiplier = elementMul;
        ev.miss = miss;
        ev.text = text;
        RunTalents(attacker, defender, t => t.OnAttackMissed(attacker, defender), true);
        BlindPenalty(attacker, defender);
        // Opportunist: the defender strikes back for free (not after its own free strike or a counter, so it can't loop)
        if (defender.IsAlive && attacker.IsAlive && (opt == null || (!opt.bonus && !opt.counter)))
            RunTalents(defender, attacker, t => t.OnEnemyWhiff(defender, attacker));
        AfterAnyAttack(attacker, defender);
        // Ricochet (Dec 2026): ANY missed attack (either side's) lets a Ricochet card follow up; the follow-up can't ricochet again
        if (opt == null || !opt.ricochet)
        {
            RicochetFrom(attacker, defender);
            RicochetFrom(defender, attacker);
        }
    }

    /// <summary>Ricochet: the side's Ricochet card attacks the other side at once, for a share of the damage.</summary>
    void RicochetFrom(CardRuntime side, CardRuntime foe)
    {
        if (side == null || foe == null || side.ricochetMul <= 0f || !side.IsAlive || !foe.IsAlive) return;
        var prevSide = side.currentMember;
        var prevFoe = foe.currentMember;
        if (side.IsTeam && side.ricochetOwner != null) side.currentMember = side.ricochetOwner;
        var r = Emit(BattleEventType.Info, side, foe);
        r.tag = "ricochet";
        r.text = $"<color=#90A4AE>[Ricochet] {side.ActorName} follows up the miss!</color>";
        NormalAttack(side, foe, new AttackOptions { bonus = true, ricochet = true, multiplier = side.ricochetMul });
        side.currentMember = prevSide;
        foe.currentMember = prevFoe;
    }

    /// <summary>Alchemy's Pigments Potion: the side attacks at once (normal attacks, on-hit effects included).</summary>
    public void PotionAttack(CardRuntime side, CardRuntime foe, TeamMember by, float multiplier)
    {
        if (side == null || foe == null || !side.IsAlive || !foe.IsAlive) return;
        var prevSide = side.currentMember;
        var prevFoe = foe.currentMember;
        if (side.IsTeam) side.currentMember = by ?? side.currentMember ?? side.members[BattleRandom.Range(0, side.members.Count)];
        NormalAttack(side, foe, new AttackOptions { bonus = true, potion = true, multiplier = multiplier });
        side.currentMember = prevSide;
        foe.currentMember = prevFoe;
    }

    /// <summary>Blind: a blinded card that misses (blind miss or evaded) loses Mana, feeds its opponent and takes true damage.</summary>
    void BlindPenalty(CardRuntime attacker, CardRuntime defender)
    {
        if (attacker.blindTurns <= 0 || !attacker.IsAlive) return;
        if (attacker.blindManaLoss <= 0 && attacker.blindManaGain <= 0 && attacker.blindMissDamage <= 0) return;
        int lost = Mathf.Min(attacker.mana, Mathf.Max(0, attacker.blindManaLoss));
        attacker.mana -= lost;
        var b = Emit(BattleEventType.Info, defender, attacker);
        b.text = $"<color=#B0BEC5>[Blind] {attacker.ActorName} stumbles: -{lost} Mana" + (attacker.blindManaGain > 0 ? $", {defender.DisplayName} +{attacker.blindManaGain} Mana" : "") + "</color>";
        if (attacker.blindManaGain > 0 && defender.IsAlive) defender.GainMana(attacker.blindManaGain);
        if (attacker.blindMissDamage > 0 && attacker.IsAlive) attacker.TakeTrueDamage(attacker.blindMissDamage, DamageKind.True);
    }

    void AfterAnyAttack(CardRuntime attacker, CardRuntime defender)
    {
        if (CurrentAttack == null || !CurrentAttack.skillHit)
        {
            LunarCycle.AfterAttack(this, attacker); // a Lunar Phase card's attack moves the moon
            Song.OnNormalAttack(this, attacker);     // Song of Swiftness, Perfect Rhythm (1v1)
            Adaptation.OnAttack(attacker);           // Adaptation: a random element stack
            PokerHand.OnAnyAttack(attacker, defender); // Card Shark: a card when ALLIES attack or are attacked
            Alchemy.OnAttack(this, attacker, CurrentAttack != null && CurrentAttack.potion); // Pigments
        }
        Alchemy.RunPending(attacker); // a Pigments Potion brewed during this attack: its attacks come now
        Alchemy.RunPending(defender);
        foreach (var card in new[] { Player, Enemy })
        {
            if (!card.IsAlive || card.opponent == null) continue;
            var other = card.opponent;
            RunTalents(card, other, t => t.OnAnyAttack(card, other, attacker));
        }
    }

    void GainTurnMana(CardRuntime attacker, bool usedSkill)
    {
        // Mana per action: 10 after a skill, otherwise ceil(80 / round) + 20 (fills fast early, slower later).
        int full = Mathf.CeilToInt(80f / Mathf.Max(1, Round)) + 20;
        int manaGain = usedSkill ? 10 : full;
        if (attacker.turnManaShare > 0f) // Flurry: every hit counts as an attack (a share of a no-skill turn's Mana each)
        {
            manaGain = Mathf.RoundToInt(full * attacker.turnManaShare);
            attacker.turnManaShare = 0f;
        }
        attacker.GainManaWithRegen(manaGain);
    }

    void CheckBattleEnd()
    {
        if (IsOver) return;
        // Second Wind buff: small chance to survive a lethal blow with 1 HP (once per battle)
        if (!Player.IsAlive && !Player.secondWindUsed && Player.secondWindChance > 0f && BattleRandom.Value < Player.secondWindChance)
        {
            Player.secondWindUsed = true;
            Player.health = 1;
            var sw = Emit(BattleEventType.Info, Player, null);
            sw.text = $"<color=#7CFC6A>SECOND WIND! {Player.DisplayName} gets back up with 1 HP</color>";
        }
        bool playerAlive = Player.IsAlive;
        bool enemyAlive = Enemy.IsAlive;

        if (!playerAlive && !enemyAlive) Finish(BattleState.Draw, "Both fighters fell!");
        else if (!enemyAlive) Finish(BattleState.PlayerWon, $"{Enemy.DisplayName} was defeated!");
        else if (!playerAlive) Finish(BattleState.EnemyWon, $"{Player.DisplayName} was defeated!");
    }

    void Finish(BattleState state, string message)
    {
        // Final Countdown: a draw counts as a win for its side (both sides with it: still a draw)
        if (state == BattleState.Draw && Player.finalCountdown != Enemy.finalCountdown)
        {
            var w = Player.finalCountdown ? Player : Enemy;
            state = Player.finalCountdown ? BattleState.PlayerWon : BattleState.EnemyWon;
            message = $"{message} - Final Countdown: {w.DisplayName} wins the draw!";
        }
        State = state;
        var e = Emit(BattleEventType.BattleEnd, null, null);
        e.text = $"<b>{message}</b>";
    }

    /// <summary>Calls a hook on every talent of a card (a copy of the list, so talents added meanwhile wait).</summary>
    /// <summary>ownerOnly (3v3): only the talents of the card that is acting (its turn, its attack).</summary>
    void RunTalents(CardRuntime owner, CardRuntime enemy, Action<Talent> call, bool ownerOnly = false)
    {
        if (owner == null || owner.talents.Count == 0) return;
        foreach (var t in owner.talents.ToArray())
        {
            if (t == null) continue;
            if (ownerOnly && owner.IsTeam && owner.currentMember != null && owner.OwnerOf(t) != owner.currentMember) continue;
            Guarded(owner, t, () => call(t));
        }
    }

    /// <summary>Battle-start talents; in 3v3 each runs with its own card as the acting card (Gamble gives it its draws).</summary>
    void BattleStartTalents(CardRuntime team, CardRuntime enemy)
    {
        if (!team.IsTeam) { RunTalents(team, enemy, t => t.OnBattleStart(team, enemy)); return; }
        foreach (var t in team.talents.ToArray())
        {
            if (t == null) continue;
            team.currentMember = team.OwnerOf(t);
            Guarded(team, t, () => t.OnBattleStart(team, enemy));
        }
        team.currentMember = null;
    }

    struct StatSnap { public int atk, bonusAtk, def, bonusDef, spd, maxHp; }

    static StatSnap Snap(CardRuntime c) => new StatSnap
    { atk = c.attack, bonusAtk = c.bonusAttack, def = c.defense, bonusDef = c.bonusDefense, spd = c.speed, maxHp = c.maxHealth };

    /// <summary>
    /// Runs one talent call with that talent's strength (Gamble talents 60%), then applies the stat rules to
    /// whatever ATK/DEF/SPD/max HP changes the call made: Purify immunity and Gigantify resist block drops caused
    /// by the enemy, Chaotic flips every change, Blackhole swallows the enemy's gains and halves its owner's, Doppelganger copies 30% of gains.
    /// </summary>
    int guardDepth;

    /// <summary>Stats a Blackhole takes from what it swallowed (applied after both cards' rules).</summary>
    struct Swallowed { public CardRuntime to; public int atk, def, spd, hp; public float share; }

    void Guarded(CardRuntime owner, Talent t, Action call)
    {
        if (owner == null || t == null) return;
        var a = Snap(Player);
        var b = Snap(Enemy);
        float prevPower = owner.talentPower;
        owner.talentPower = owner.PowerOf(t);
        var previous = CurrentActor;
        var previousSource = SourceTalent;
        CurrentActor = owner;
        SourceTalent = t;
        guardDepth++;
        try { call(); }
        catch (Exception ex) { Debug.LogException(ex); }
        finally { guardDepth--; SourceTalent = previousSource; }
        CurrentActor = previous;
        owner.talentPower = prevPower;
        var swallowed = new List<Swallowed>();
        bool wasInRules = InStatRules;
        InStatRules = true;
        try
        {
            ApplyStatRules(Player, a, owner, swallowed);
            ApplyStatRules(Enemy, b, owner, swallowed);
        }
        finally { InStatRules = wasInRules; }
        foreach (var c in new[] { Player, Enemy })
        {
            if (c.pendingAttack != 0) { c.attack += c.pendingAttack; c.pendingAttack = 0; } // Purify's reward
            if (c.pendingChaoticHeal > 0 && c.IsAlive)
            {
                int h = c.pendingChaoticHeal;
                c.pendingChaoticHeal = 0;
                BattleLog.Status(c, $"<color=#FF4081>[Chaotic] {c.DisplayName} feeds on the reversed stats</color>");
                bool was = ChaoticHealing;
                ChaoticHealing = true; // a stat change caused by this heal (Rot) doesn't feed Chaotic again
                try { c.Heal(h); }
                finally { ChaoticHealing = was; }
            }
        }
        foreach (var bn in bounces) // Backfire: stat drops sent back to the card that caused them
        {
            if (bn.to == null || !bn.to.IsAlive) continue;
            bn.to.attack += bn.atk; bn.to.bonusAttack += bn.bonusAtk;
            bn.to.defense += bn.def; bn.to.bonusDefense += bn.bonusDef;
            bn.to.speed += bn.spd;
            bn.to.maxHealth = Mathf.Max(1, bn.to.maxHealth + bn.hp);
            if (bn.to.health > bn.to.maxHealth) bn.to.health = bn.to.maxHealth;
        }
        bounces.Clear();
        foreach (var s in swallowed)
        {
            if (s.to == null || !s.to.IsAlive || s.atk + s.def + s.spd + s.hp <= 0) continue;
            s.to.attack += s.atk;
            s.to.defense += s.def;
            s.to.speed += s.spd;
            s.to.maxHealth += s.hp;
            s.to.health += s.hp;
            var parts = new List<string>();
            if (s.atk > 0) parts.Add($"+{s.atk} ATK");
            if (s.def > 0) parts.Add($"+{s.def} DEF");
            if (s.spd > 0) parts.Add($"+{s.spd} SPD");
            if (s.hp > 0) parts.Add($"+{s.hp} max HP");
            BattleLog.Status(s.to, $"<color=#9E9E9E>[Blackhole] {s.to.DisplayName} absorbs {s.share * 100f:0}% of the swallowed stats: {string.Join(", ", parts)}</color>");
        }
    }

    /// <summary>Backfire: stat drops bounced back to the card that caused them (applied after both cards' rules).</summary>
    struct Bounce { public CardRuntime to; public int atk, bonusAtk, def, bonusDef, spd, hp; }
    readonly List<Bounce> bounces = new List<Bounce>();

    void ApplyStatRules(CardRuntime card, StatSnap before, CardRuntime source, List<Swallowed> swallowed)
    {
        int dAtk = card.attack - before.atk, dBonusAtk = card.bonusAttack - before.bonusAtk;
        int dDef = card.defense - before.def, dBonusDef = card.bonusDefense - before.bonusDef;
        int dSpd = card.speed - before.spd, dHp = card.maxHealth - before.maxHp;
        if (dAtk == 0 && dBonusAtk == 0 && dDef == 0 && dBonusDef == 0 && dSpd == 0 && dHp == 0) return;

        // Debuff protection: stat drops caused by the enemy
        bool anyDrop = dAtk < 0 || dBonusAtk < 0 || dDef < 0 || dBonusDef < 0 || dSpd < 0 || dHp < 0;
        if (anyDrop && source != null && source != card && source == card.opponent && card.backfire && !source.backfire && source.IsAlive)
        {
            bounces.Add(new Bounce { to = source, atk = Mathf.Min(0, dAtk), bonusAtk = Mathf.Min(0, dBonusAtk), def = Mathf.Min(0, dDef),
                                     bonusDef = Mathf.Min(0, dBonusDef), spd = Mathf.Min(0, dSpd), hp = Mathf.Min(0, dHp) });
            if (dAtk < 0) dAtk = 0; if (dBonusAtk < 0) dBonusAtk = 0; if (dDef < 0) dDef = 0;
            if (dBonusDef < 0) dBonusDef = 0; if (dSpd < 0) dSpd = 0; if (dHp < 0) dHp = 0;
            BattleLog.Status(card, $"<color=#FF7043>[Backfire] {card.DisplayName} sends the stat drop back to {source.DisplayName}!</color>");
        }
        else if (anyDrop && source != card && card.ResistsDebuff())
        {
            if (dAtk < 0) dAtk = 0; if (dBonusAtk < 0) dBonusAtk = 0; if (dDef < 0) dDef = 0;
            if (dBonusDef < 0) dBonusDef = 0; if (dSpd < 0) dSpd = 0; if (dHp < 0) dHp = 0;
        }

        bool chaotic = Player.HasTalent<Chaotic>() || Enemy.HasTalent<Chaotic>();
        int sn = card.StatN; // 3v3 ATK / DEF are averages: heal from their summed points, as before
        if (chaotic) Chaotic.QueueHeal(Player, Enemy, dAtk * sn, dBonusAtk * sn, dDef * sn, dBonusDef * sn, dSpd, dHp);
        if (chaotic) { dAtk = -dAtk; dBonusAtk = -dBonusAtk; dDef = -dDef; dBonusDef = -dBonusDef; dSpd = -dSpd; dHp = -dHp; }
        // Blackhole: the enemy's gains are swallowed (part of them goes to the Blackhole card), the owner keeps half of its own
        float kept = Blackhole.GainKept(card);
        bool anyGain = dAtk > 0 || dBonusAtk > 0 || dDef > 0 || dBonusDef > 0 || dSpd > 0 || dHp > 0;
        bool blackhole = kept < 1f && anyGain;
        if (blackhole)
        {
            var hole = Blackhole.EnemyHoleOf(card);
            if (hole != null && hole.swallowedToYou > 0f && card.opponent != null)
            {
                float share = (1f - Mathf.Clamp01(hole.enemyGainKept)) * Mathf.Clamp01(hole.swallowedToYou);
                int S(int d) => d > 0 ? Mathf.RoundToInt(d * share) : 0;
                swallowed.Add(new Swallowed { to = card.opponent, atk = S(dAtk) + S(dBonusAtk), def = S(dDef) + S(dBonusDef), spd = S(dSpd), hp = S(dHp), share = Mathf.Clamp01(hole.swallowedToYou) });
            }
            int K(int d) => d > 0 ? Mathf.RoundToInt(d * kept) : d;
            dAtk = K(dAtk); dBonusAtk = K(dBonusAtk); dDef = K(dDef); dBonusDef = K(dBonusDef); dSpd = K(dSpd); dHp = K(dHp);
        }

        // Black Tortoise: the enemy of an awakened Tortoise can't increase its DEF
        if (card.defLocked && (dDef > 0 || dBonusDef > 0))
        {
            dDef = Mathf.Min(0, dDef); dBonusDef = Mathf.Min(0, dBonusDef);
            BattleLog.Status(card, $"<color=#80E27E>[Black Tortoise] {card.DisplayName} can't raise its DEF</color>");
        }

        int wasHealth = card.health;
        card.attack = before.atk + dAtk;
        card.bonusAttack = before.bonusAtk + dBonusAtk;
        card.defense = before.def + dDef;
        card.bonusDefense = before.bonusDef + dBonusDef;
        card.speed = before.spd + dSpd;
        card.maxHealth = Mathf.Max(1, before.maxHp + dHp);
        if (card.health > card.maxHealth) card.health = card.maxHealth;

        if (chaotic || blackhole)
        {
            var note = Emit(BattleEventType.Info, card, null);
            note.text = blackhole && !chaotic
                ? (kept <= 0f ? $"<color=#9E9E9E>[Blackhole] {card.DisplayName}'s stat gain is swallowed</color>" : $"<color=#9E9E9E>[Blackhole] {card.DisplayName} keeps {kept * 100f:0}% of the stat gain</color>")
                : "<color=#FF4081>[Chaotic] The stat change is reversed!</color>";
        }

        // Doppelganger: the opponent copies part of every gain
        var other = card.opponent;
        if (other != null && other.doppelgangerPercent > 0f && other.IsAlive)
        {
            int gAtk = Mathf.Max(0, dAtk) + Mathf.Max(0, dBonusAtk), gDef = Mathf.Max(0, dDef) + Mathf.Max(0, dBonusDef);
            int gSpd = Mathf.Max(0, dSpd), gHp = Mathf.Max(0, dHp);
            if (gAtk + gDef + gSpd + gHp > 0)
            {
                float cp = other.doppelgangerPercent;
                other.attack += Mathf.RoundToInt(gAtk * cp);
                other.defense += Mathf.RoundToInt(gDef * cp);
                other.speed += Mathf.RoundToInt(gSpd * cp);
                int hp = Mathf.RoundToInt(gHp * cp);
                other.maxHealth += hp;
                other.health += hp;
                BattleLog.Status(other, $"<color=#7986CB>[Doppelganger] {other.DisplayName} copies {cp * 100f:0}% of the gain</color>");
            }
        }
        // Harmony: stat changes add Notes to the Song
        Song.OnStatChange(card, dAtk > 0 || dBonusAtk > 0 || dDef > 0 || dBonusDef > 0 || dSpd > 0 || dHp > 0,
                                dAtk < 0 || dBonusAtk < 0 || dDef < 0 || dBonusDef < 0 || dSpd < 0 || dHp < 0);
        _ = wasHealth;
    }

    /// <summary>Creates, snapshots and records an event. Used by BattleLog too.</summary>
    public BattleEvent Emit(BattleEventType type, CardRuntime actor, CardRuntime target)
    {
        var e = new BattleEvent
        {
            type = type,
            actor = actor,
            target = target,
            member = actor != null ? actor.currentMember : null,
            source = SourceTalent,
            round = Round,
            playerHp = Player.health,
            playerMaxHp = Player.maxHealth,
            playerMana = Player.mana,
            playerMaxMana = Player.maxMana,
            enemyHp = Enemy.health,
            enemyMaxHp = Enemy.maxHealth,
            enemyMana = Enemy.mana,
            enemyMaxMana = Enemy.maxMana,
            playerShield = Player.shield,
            enemyShield = Enemy.shield,
            moonStep = Player.moonSeen,
            balanceOn = BalanceOn,
            balance = Balance,
            playerNotes = Player.notes,
            enemyNotes = Enemy.notes,
            playerPouch = Alchemy.Pack(Player),
            enemyPouch = Alchemy.Pack(Enemy),
            playerHand = PokerHand.Pack(Player),
            enemyHand = PokerHand.Pack(Enemy),
            playerPokerBonus = Mathf.RoundToInt(Player.pokerBonus * 100f),
            enemyPokerBonus = Mathf.RoundToInt(Enemy.pokerBonus * 100f)
        };
        Events.Add(e);
        return e;
    }
}

/// <summary>
/// Damage math. Formula from the community Anigame calculator
/// (github.com/julietperushia/calculator, anigame_simulator_update.c):
///   damage = (100 * baseATK * currentATK + 638000) / (8.7 * DEF * 10)  x element multiplier
/// HP is the HP stat x 10. Talent damage that is "X% of a stat" is also x10 so it lives on the HP scale.
/// </summary>
public static class DamageCalculator
{
    public const float AtkCoefficient = 100f;
    public const float FlatConstant = 638000f;
    public const float DefCoefficient = 87f; // 8.7 * 10

    /// <summary>
    /// 3v3 hit scale: a team adds up the ATK of its cards, so each hit is cut (x0.33 for 3 cards). A team of fewer cards
    /// (a boss fighting alone) adds up less, so its hits are cut less: x(scale x 3 / cards), at most 1.
    /// </summary>
    public static float TeamScale(CardRuntime attacker)
    {
        if (attacker == null || !attacker.IsTeam) return 1f;
        return Mathf.Min(1f, GameRules.TeamAttackScale * 3f / Mathf.Max(1, attacker.members.Count));
    }

    /// <summary>
    /// 3v3 talent scale (Dec 2026): skill / true damage a team deals and the healing of its own actives, x0.33 for 3 cards.
    /// Only team against team (Hidden Location, NPCs, simulator): Boss fights keep their own tuning (the boss acts alone,
    /// and the gates were balanced around the team's full talents).
    /// </summary>
    public static float SkillScale(CardRuntime c)
    {
        if (c == null || !c.IsTeam) return 1f;
        var foe = c.opponent;
        if (foe == null || !foe.IsTeam || foe.members.Count < 2 || c.members.Count < 2) return 1f;
        return Mathf.Min(1f, GameRules.TeamSkillScale * 3f / Mathf.Max(1, c.members.Count));
    }

    /// <summary>Normal attack damage that rolls its own crit.</summary>
    public static int NormalAttack(CardRuntime attacker, CardRuntime defender, out bool isCrit)
    {
        isCrit = BattleRandom.Chance(attacker.ActingCritRate);
        return NormalAttack(attacker, defender, isCrit);
    }

    /// <summary>Normal attack damage with the crit already decided.</summary>
    public static int NormalAttack(CardRuntime attacker, CardRuntime defender, bool isCrit)
    {
        // 3v3 ATK / DEF are averages (Dec 2026): x card count gives the totals the formula and the team scale were tuned for
        // Attacking Shield: the DEF stat (ATK included) takes ATK's place, and the hit is cut
        bool shieldAtk = attacker.atkToDef;
        float baseAtk = Mathf.Max(1, shieldAtk ? attacker.baseDefense + attacker.baseAttack : attacker.baseAttack) * attacker.StatN;
        float currentAtk = (shieldAtk ? attacker.TotalDefense : attacker.TotalAttack) * attacker.StatN * (1f + attacker.momentumPerStack * attacker.momentumStacks); // Momentum
        float def = Mathf.Max(1f, defender.TotalDefense * defender.StatN * (1f - Mathf.Clamp01(attacker.defIgnore)));        // Piercing Edge

        float damage = (AtkCoefficient * baseAtk * currentAtk + FlatConstant) / (DefCoefficient * def);
        damage *= ElementMul(attacker, defender);
        damage *= TeamScale(attacker); // 3v3: totals of 3 cards on both sides
        if (shieldAtk) damage *= 1f - Mathf.Clamp01(attacker.atkToDefCut);

        if (isCrit) damage *= Mathf.Max(100, attacker.ActingCritDamage) / 100f;

        return Mathf.Max(1, Mathf.RoundToInt(damage));
    }

    /// <summary>Talent damage equal to <paramref name="percent"/> of a stat, on the HP (x10) scale.</summary>
    public static int FromStat(int stat, float percent)
    {
        return Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(0, stat) * percent * 10f));
    }

    /// <summary>Applies the attacker-vs-defender element multiplier to talent damage.</summary>
    public static int WithElement(int damage, CardRuntime attacker, CardRuntime defender)
    {
        float mul = ElementMul(attacker, defender);
        string effect = ElementSystem.EffectivenessTag(mul);
        if (effect.Length > 0) BattleLog.Info($"{ElementSystem.DisplayName(attacker.Element)} vs {ElementSystem.DisplayName(defender.Element)}: {effect}");
        return Mathf.Max(1, Mathf.RoundToInt(damage * mul));
    }

    /// <summary>
    /// Element bonus of an attack. 1v1: attacker element vs defender element.
    /// 3v3: the attacking card's element vs EVERY card of the defending team, averaged
    /// (Water vs Fire, Fire, Lightning = (+25% +25% -25%) / 3 = +8.3%).
    /// </summary>
    public static float ElementMul(CardRuntime attacker, CardRuntime defender)
    {
        var atk = attacker.Element;
        if (defender.IsTeam)
        {
            float sum = 0f;
            foreach (var m in defender.members)
            {
                float v = ElementSystem.GetElementMultiplier(atk, m.element);
                sum += m.ignoreWeakness ? Mathf.Min(1f, v) : v; // a weather card can't be hit super-effectively
            }
            return sum / defender.members.Count;
        }
        float mul = ElementSystem.GetElementMultiplier(atk, defender.element);
        if (defender.ignoreWeakness) mul = Mathf.Min(1f, mul);
        if (mul > 1.01f && attacker.harmonyElementBonus > 0f) mul += attacker.harmonyElementBonus + attacker.harmonyPerNote * attacker.notes; // Harmony (1v1), +per Note
        return mul;
    }

    /// <summary>Element bonus of talent damage from a given element (Requiem: the marking card's element), like <see cref="ElementMul"/>.</summary>
    public static float ElementMulFrom(CardElement atk, CardRuntime defender)
    {
        if (defender.IsTeam)
        {
            float sum = 0f;
            foreach (var m in defender.members)
            {
                float v = ElementSystem.GetElementMultiplier(atk, m.element);
                sum += m.ignoreWeakness ? Mathf.Min(1f, v) : v;
            }
            return sum / Mathf.Max(1, defender.members.Count);
        }
        float mul = ElementSystem.GetElementMultiplier(atk, defender.element);
        return defender.ignoreWeakness ? Mathf.Min(1f, mul) : mul;
    }
}
