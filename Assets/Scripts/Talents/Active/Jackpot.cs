using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Jackpot (Dec 2026): draws a playing card. Heart heals, Diamond hits for a share of the enemy's max HP, Spade casts a random
/// active talent (or Nothingness), Club gives the enemy a random debuff, Joker does all four. The Joker starts as likely as
/// each suit (1 in 5) and its chance halves with every Joker drawn; the third Joker wins the battle (a boss takes a big hit instead).
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/Jackpot")]
public class Jackpot : ActiveTalent
{
    [Tooltip("Heart: heal, in % of max HP (0.05 = 5%).")]
    public float heartHeal = 0.05f;
    [Tooltip("Diamond: true damage, in % of the enemy's max HP (0.05 = 5%).")]
    public float diamondDamage = 0.05f;
    [Tooltip("Joker chance on the first draw (0.2 = as likely as each of the 4 suits). Every Joker drawn halves it.")]
    [BalancerFixed] public float jokerChance = 0.2f;
    [Tooltip("Jokers needed to win the battle.")]
    [BalancerFixed] [LowerIsBetter] public int jokersToWin = 3;
    [Tooltip("Against a boss the winning Joker deals this part of its max HP as true damage instead (0.3 = 30%).")]
    public float bossJokerDamage = 0.3f;

    public Jackpot() { manaCost = 50; }

    string JokerKey => "JackpotJokers" + GetInstanceID();

    public override string DefaultName => "Jackpot";
    public override bool ShowManaCost => true;
    /// <summary>1v1: fires at its own cost, not at a full bar.</summary>
    public override int GetManaCost(CardRuntime self) => Mathf.Max(1, manaCost);

    public override string DefaultDescription =>
        $"Draw a card: Heart heals ALLIES {PctF(heartHeal)} of max HP; Diamond deals true damage equal to {PctF(diamondDamage)} of the enemy's max HP; " +
        "Spade casts a random active talent; Club gives the enemy a random debuff; Joker does all four. " +
        $"Each Joker halves the Joker chance. {jokersToWin} Jokers win the battle (a boss takes {P(bossJokerDamage)} of its max HP instead).";

    /// <summary>A boss fighting a team alone (Boss gates).</summary>
    static bool IsBoss(CardRuntime c) => c != null && c.IsTeam && c.members.Count == 1;

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int jokers = self.GetTalentState(JokerKey, 0);
        float joker = Mathf.Clamp01(jokerChance) * Mathf.Pow(0.5f, jokers);
        float roll = BattleRandom.Value;
        if (roll < joker)
        {
            jokers++;
            self.SetTalentState(JokerKey, jokers);
            BattleLog.Info($"<color=#FFD54F>[Jackpot] {self.ActorName} draws a JOKER! ({jokers}/{jokersToWin})</color>");
            Heart(self); Diamond(self, enemy); Spade(self, enemy); Club(self, enemy);
            if (jokers >= jokersToWin && enemy.IsAlive) Win(self, enemy);
            return;
        }
        int suit = Mathf.Min(3, (int)((roll - joker) / Mathf.Max(0.0001f, 1f - joker) * 4f));
        switch (suit)
        {
            case 0: BattleLog.Info($"<color=#FF5252>[Jackpot] {self.ActorName} draws a HEART</color>"); Heart(self); break;
            case 1: BattleLog.Info($"<color=#80D8FF>[Jackpot] {self.ActorName} draws a DIAMOND</color>"); Diamond(self, enemy); break;
            case 2: BattleLog.Info($"<color=#B0BEC5>[Jackpot] {self.ActorName} draws a SPADE</color>"); Spade(self, enemy); break;
            default: BattleLog.Info($"<color=#69F0AE>[Jackpot] {self.ActorName} draws a CLUB</color>"); Club(self, enemy); break;
        }
    }

    void Heart(CardRuntime self)
    {
        if (self.IsAlive) self.Heal(Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * Scaled(heartHeal, self))));
    }

    void Diamond(CardRuntime self, CardRuntime enemy)
    {
        if (enemy.IsAlive) enemy.TakeTrueDamage(Mathf.Max(1, Mathf.RoundToInt(enemy.maxHealth * Scaled(diamondDamage, self))), DamageKind.True);
    }

    /// <summary>A random active talent (not Jackpot) or Nothingness: getting Nothingness from YOUR TEAM's own talent makes the enemy pay half its price.</summary>
    void Spade(CardRuntime self, CardRuntime enemy)
    {
        if (!self.IsAlive || !enemy.IsAlive) return;
        var db = CardDatabase.Instance;
        if (db == null) return;
        var pool = db.talents.Where(t => t != null && ((t is ActiveTalent && !(t is Jackpot) && !(t is SoulSwap)) || t is Nothingness)).ToList();
        if (pool.Count == 0) return;
        for (int tries = 0; tries < 6; tries++)
        {
            var t = pool[BattleRandom.Range(0, pool.Count)];
            if (t is Nothingness n)
            {
                BattleLog.Info($"<color=#9E9E9E>[Jackpot] The Spade turns into Nothingness...</color>");
                n.AllyCopy(self, enemy, Power(self));
                return;
            }
            var a = (ActiveTalent)t;
            bool can = false;
            try { can = a.CanActivate(self, enemy); } catch { can = false; }
            if (!can) continue;
            BattleLog.Info($"<color=#B0BEC5>[Jackpot] The Spade casts {a.DisplayName}!</color>");
            a.Activate(self, enemy);
            return;
        }
    }

    /// <summary>A random debuff on the enemy.</summary>
    void Club(CardRuntime self, CardRuntime enemy)
    {
        if (!enemy.IsAlive) return;
        switch (BattleRandom.Range(0, 10))
        {
            case 0: StatusEffects.ApplyStun(enemy, 5); break;
            case 1: StatusEffects.ApplyHypnotize(enemy, 1, 20, 0.5f, 0); break;
            case 2: StatusEffects.ApplyBurn(enemy, 1, 0.03f, 5, 0.8f, 12, 7); break;
            case 3: StatusEffects.ApplyPoison(enemy, 1, 0.04f, 5, 15, 7); break;
            case 4: StatusEffects.ApplyFreeze(enemy); break;
            case 5: StatusEffects.ApplySleep(enemy, 1, 0.6f, 0.8f); break;
            case 6: StatusEffects.ApplyBlind(enemy, 2, 50); break;
            case 7: StatusEffects.ApplySilence(enemy, 2, false); break;
            case 8: StatusEffects.ApplyBleed(enemy, 2, 0.03f); break;
            default: StatusEffects.ApplyMark(enemy, 2, 20, self.Holder(this)); break;
        }
    }

    /// <summary>The winning Joker: the battle is won (a boss takes a big hit instead).</summary>
    void Win(CardRuntime self, CardRuntime enemy)
    {
        if (IsBoss(enemy))
        {
            BattleLog.Info($"<color=#FFD54F>[Jackpot] JACKPOT! {enemy.DisplayName} takes {bossJokerDamage * 100f:0}% of its max HP!</color>");
            bool was = self.fullScale;
            self.fullScale = true;
            enemy.TakeTrueDamage(Mathf.Max(1, Mathf.RoundToInt(enemy.maxHealth * bossJokerDamage)), DamageKind.True);
            self.fullScale = was; // every later Joker (2.5%, 1.25%...) hits the boss again
            return;
        }
        BattleLog.Info($"<color=#FFD54F>[Jackpot] JACKPOT! {self.ActorName} wins the battle with {jokersToWin} Jokers!</color>");
        int rest = enemy.health;
        enemy.health = 0;
        BattleLog.Damaged(enemy, rest, DamageKind.True);
    }
}
