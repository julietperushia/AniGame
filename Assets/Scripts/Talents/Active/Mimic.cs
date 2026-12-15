using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Copies a talent. Priority (Dec 2026):
///  0. Nothingness on its OWN side: copied instead of an enemy talent, and the enemy pays a share of the price;
///  1. Nothingness, if any enemy card has it (a trap: every copy costs HP, set on the Nothingness asset; Mimic never
///     keeps it, so the next cast copies it again and pays again);
///  2. the active talent of a random enemy card that has one (Mimic casts it itself);
///  3. a passive talent of the strongest enemy card (kept for the rest of the battle).
/// Once Mimic has learned a passive, every later cast heals instead.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/Mimic")]
public class Mimic : ActiveTalent
{
    [Tooltip("Heal per cast once Mimic has learned a passive, in % of your max HP (0.10 = 10%).")]
    public float healPercent = 0.10f;

    const string Key = "MimicLearned";

    public override string DefaultName => "Mimic";
    public override string DefaultDescription =>
        "Copy one talent per cast: Nothingness first if either side has it, otherwise the active talent of a random enemy card (cast at once), " +
        $"otherwise a passive talent of the strongest enemy card, kept for the battle. Once Mimic has learned a passive, every cast heals ALLIES {PctF(healPercent)} of max HP instead.";

    static int Strength(CardRuntime c) =>
        c.maxHealth / Mathf.Max(1, GameRules.HpMultiplier) + c.TotalAttack + c.TotalDefense + c.TotalSpeed;

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        // 0. Nothingness on your own side: copied instead, and the enemy pays (Dec 2026)
        var own = self.Passives().FirstOrDefault(p => p is Nothingness) as Nothingness;
        if (own != null && enemy != null && enemy.IsAlive) { own.AllyCopy(self, enemy, Power(self)); return; }

        var engine = BattleLog.Current;
        List<CardRuntime> enemies = engine != null ? engine.EnemiesOf(self) : new List<CardRuntime> { enemy };
        enemies = enemies.Where(e => e != null && e.IsAlive).OrderByDescending(Strength).ToList();

        // 1. Nothingness first (from any enemy card)
        var nothing = enemies.SelectMany(e => e.Passives()).FirstOrDefault(p => p is Nothingness);
        if (nothing != null) { CopyNothingness(self, enemy, nothing); return; }

        if (self.GetTalentState(Key, false)) { Heal(self); return; }

        // 2. The active talent of a random enemy card (3v3: a random card among those with a usable active)
        var usable = new List<(CardRuntime e, ActiveTalent a, TeamMember owner)>();
        foreach (var e in enemies)
            foreach (var a in e.Actives())
            {
                if (a is Mimic) continue;
                bool can = true;
                try { can = a.CanActivate(self, e); } catch { can = false; }
                if (can) usable.Add((e, a, e.OwnerOf(a)));
            }
        if (usable.Count > 0)
        {
            var cards = usable.Select(u => u.owner).Distinct().ToList();
            var card = cards[BattleRandom.Range(0, cards.Count)];
            var pick = usable.First(u => u.owner == card);
            BattleLog.Info($"<color=#CE93D8>[Mimic] {self.ActorName} copies {(card != null ? card.name : pick.e.DisplayName)}'s {pick.a.DisplayName}!</color>");
            pick.a.Activate(self, pick.e);
            return;
        }

        // 3. A passive talent of the strongest enemy
        foreach (var e in enemies)
        {
            var p = e.Passives().FirstOrDefault(x => !self.HasTalent(x));
            if (p != null) { Learn(self, enemy, p); return; }
        }
        Heal(self);
    }

    /// <summary>Nothingness is never learned: Mimic pays its price and stays free to copy (it again) next time.</summary>
    static void CopyNothingness(CardRuntime self, CardRuntime enemy, Talent nothing)
    {
        BattleLog.Info($"<color=#CE93D8>[Mimic] {self.DisplayName} copies Nothingness... and learns nothing!</color>");
        nothing.OnLearnedInBattle(self, enemy); // the HP price, every time
    }

    void Learn(CardRuntime self, CardRuntime enemy, Talent passive)
    {
        self.SetTalentState(Key, true);
        self.AddTalent(passive);
        BattleLog.Info($"<color=#CE93D8>[Mimic] {self.DisplayName} learns {passive.DisplayName} for the rest of the battle!</color>");
        BattleLog.Current?.InitTalent(self, enemy, passive); // Nothingness takes its price there (OnLearnedInBattle)
    }

    void Heal(CardRuntime self)
    {
        BattleLog.Info($"<color=#CE93D8>[Mimic] Nothing new to copy: {self.DisplayName} heals instead</color>");
        self.Heal(Mathf.RoundToInt(self.maxHealth * Scaled(healPercent, self)));
    }
}
