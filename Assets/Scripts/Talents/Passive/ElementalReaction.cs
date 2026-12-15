using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Elemental Reaction (Dec 2026): ALLIES' normal attacks leave an element mark on the enemy (the attacking card's element;
/// Neutral and Non-Neutral cards leave none). A new mark that replaces a different one reacts: the ENEMIES take true damage
/// (a share of their max HP) and ALLIES heal part of it. THIS CARD always leaves a random mark different from the one there.
/// Works in BattleEngine.NormalAttack (<see cref="Mark"/>).
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/ElementalReaction")]
public class ElementalReaction : PassiveTalent
{
    [Tooltip("Reaction damage: true damage in % of the ENEMIES' max HP (0.04 = 4%).")]
    public float reactionDamage = 0.04f;
    [Tooltip("ALLIES heal this part of the reaction damage dealt (0.5 = 50%).")]
    public float healShare = 0.5f;

    public override string DefaultName => "Elemental Reaction";
    public override string DefaultDescription =>
        "ALLIES' normal attacks leave an element mark (the attacker's element; Neutral and Non-Neutral cards leave none) on the ENEMIES. When a new mark replaces a different one, it reacts: " +
        $"the ENEMIES take true damage equal to {PctF(reactionDamage)} of their max HP and ALLIES heal {P(healShare)} of the damage dealt. " +
        "THIS CARD always leaves a random element mark, different from the one already there.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.reaction = this;
        self.reactionOwner = self.Holder(this);
    }

    static readonly CardElement[] Marks =
        { CardElement.Fire, CardElement.Water, CardElement.Tree, CardElement.Lightning, CardElement.Rock, CardElement.Light, CardElement.Dark };

    public static string Short(CardElement e) => ElementSystem.DisplayName(e).ToUpperInvariant();

    /// <summary>Called by the engine after a normal attack of a side with Elemental Reaction landed.</summary>
    public static void Mark(CardRuntime attacker, CardRuntime defender)
    {
        var r = attacker != null ? attacker.reaction : null;
        if (r == null || defender == null || !defender.IsAlive) return;
        bool own = !attacker.IsTeam || attacker.reactionOwner == null || attacker.currentMember == attacker.reactionOwner;
        CardElement e;
        if (own)
        {
            var pool = new List<CardElement>(Marks);
            if (defender.hasMark) pool.Remove(defender.mark);
            e = pool[BattleRandom.Range(0, pool.Count)];
        }
        else
        {
            e = attacker.Element;
            if (e == CardElement.Neutral || e == CardElement.NonNeutral) return;
        }
        bool react = defender.hasMark && defender.mark != e;
        var old = defender.mark;
        defender.mark = e;
        defender.hasMark = true;
        if (!react)
        {
            BattleLog.Status(defender, $"<color=#4DD0E1>[Elemental Reaction] {attacker.ActorName} leaves a {Short(e)} mark on {defender.DisplayName}</color>");
            return;
        }
        float power = attacker.PowerOf(r);
        int dmg = Mathf.Max(1, Mathf.RoundToInt(defender.maxHealth * r.reactionDamage * power));
        BattleLog.Status(defender, $"<color=#4DD0E1>[Elemental Reaction] {Short(e)} meets {Short(old)} on {defender.DisplayName}: it reacts!</color>");
        int dealt = defender.TakeTrueDamage(dmg, DamageKind.True);
        if (dealt > 0 && attacker.IsAlive && r.healShare > 0f)
        {
            bool was = attacker.fullScale;
            attacker.fullScale = true; // in proportion to the damage (already scaled)
            attacker.Heal(Mathf.Max(1, Mathf.RoundToInt(dealt * r.healShare)));
            attacker.fullScale = was;
        }
    }
}
