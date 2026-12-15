using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/Purify")]
public class Purify : ActiveTalent
{
    [Tooltip("Turns you can't get new debuffs after the cast.")]
    public int immuneTurns = 2;
    [Tooltip("Heal on every cast, in % of your max HP (0.05 = 5%).")]
    public float baseHeal = 0.05f;
    [Tooltip("Extra heal per effect removed, in % of your max HP (0.04 = 4%).")]
    public float healPerEffect = 0.04f;
    [Tooltip("While immune: permanent ATK per debuff blocked, in % of your base ATK (0.05 = 5%).")]
    public float blockAtkPercent = 0.05f;
    [Tooltip("While immune: Mana per debuff blocked.")]
    public int blockMana = 15;
    [Tooltip("While immune: heal per debuff blocked, in % of your max HP (0.03 = 3%).")]
    public float blockHeal = 0.03f;

    public override string DefaultName => "Purify";
    public override string DefaultDescription =>
        "Remove every debuff from ALLIES (Burn, Poison, Bleed, mark, Stun, Freeze, Sleep, Blind, Hypnotize, Silence, Mana stop, stat drops) " +
        $"and heal ALLIES {PctF(baseHeal)} of max HP +{PctF(healPerEffect)} per debuff removed. For {N(immuneTurns, "turn")} ALLIES can't get debuffs: " +
        $"each one blocked gives THIS CARD +{P(blockAtkPercent)} of its base ATK for good, ALLIES +{blockMana} Mana and a heal of {P(blockHeal)} of max HP.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int removed = StatusEffects.Cleanse(self);
        self.debuffImmuneTurns = Mathf.Max(self.debuffImmuneTurns, self.BuffTurns(immuneTurns)); // Time Dilation
        self.purifyBlockAtk = blockAtkPercent;
        self.purifyOwner = self.Holder(this); // 3v3: the ATK reward is THIS CARD's
        self.purifyBlockMana = blockMana;
        self.purifyBlockHeal = blockHeal;
        BattleLog.Info($"<color=#E0F7FA>[Purify] {self.DisplayName} removes {removed} effect(s) and is immune for {immuneTurns} turns</color>");
        self.Heal(Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * (Scaled(baseHeal, self) + Scaled(healPerEffect, self) * removed))));
    }
}
