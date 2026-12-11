using System.Linq;
using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/RestrictedInstinct")]
public class RestrictedInstinct : ActiveTalent
{
    [Tooltip("Turns of Silence.")]
    public int silenceDuration = 3;
    [Tooltip("The silenced enemy's max Mana is cut to this (Mana above it is lost). 3v3: per card.")]
    public int manaCap = 100;
    [Tooltip("Enemy with no active talent: when the Silence ends you heal this part of your max HP per passive talent it has (0.05 = 5%).")]
    public float healPerPassive = 0.05f;

    string Key => "RIHeal" + GetInstanceID();

    public override string DefaultName => "Restricted Instinct";
    public override string DefaultDescription =>
        $"Silence the enemy for {TurnsS(silenceDuration)}: it can't use its active talent, and its max Mana is cut to {manaCap} (any Mana above that is lost). " +
        $"If the enemy has no active talent, you heal {PctF(healPerPassive)} of your max HP for each passive talent it has when the Silence ends.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        StatusEffects.ApplySilence(enemy, Scaled(silenceDuration, self), true, manaCap);
        if (healPerPassive <= 0f || enemy.silenceTurns <= 0 || enemy.Actives().Any()) return;
        int passives = enemy.Passives().Count();
        if (passives > 0) self.SetTalentState(Key, Scaled(healPerPassive, self) * passives);
    }

    public override void OnTurnStart(CardRuntime self, CardRuntime enemy)
    {
        float heal = self.GetTalentState(Key, 0f);
        if (heal <= 0f || enemy == null || enemy.silenceTurns > 0) return;
        self.SetTalentState(Key, 0f);
        BattleLog.Passive(self, $"<color=#C78BFF>[Restricted Instinct] The silence ends: {self.DisplayName} heals {heal * 100f:0.#}% max HP</color>");
        self.Heal(Mathf.Max(1, Mathf.RoundToInt(self.maxHealth * heal)));
    }
}
