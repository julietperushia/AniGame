using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/CounterStance")]
public class CounterStance : PassiveTalent
{
    [Tooltip("Evasion rating gained.")]
    public int evasionBonus = 5;
    [Tooltip("Damage of the counter, as a part of a normal attack (0.4 = 40%).")]
    public float counterDamage = 0.4f;

    public override string DefaultName => "Counter Stance";
    public override string DefaultDescription =>
        $"ALLIES gain +{Num(evasionBonus)} evasion rating and can evade skill damage too. Every evade strikes back for {PctF(counterDamage)} of a normal attack (can't be countered, no Mana).";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.evasion += Scaled(evasionBonus, self);
        self.counterStance = true;
        self.counterDamage = Scaled(counterDamage, self);
    }
}
