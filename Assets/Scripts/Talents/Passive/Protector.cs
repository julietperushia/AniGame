using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(menuName = "Talents/Passive/Protector")]
public class Protector : PassiveTalent
{
    [Tooltip("Triggers when your HP is below this at the start of your turn (0.3 = 30%).")]
    public float triggerHp = 0.3f;
    [FormerlySerializedAs("healPercent")]
    [Tooltip("Barrier gained, in % of your max HP (it lasts until it breaks). Was a heal before Dec 2026.")]
    public int shieldPercent = 20;
    [Tooltip("DEF gained, in % of base DEF.")]
    public int defBonusPercent = 35;
    [Tooltip("Less damage taken for the rest of the battle (%).")]
    public int damageTakenReductionPercent = 5;

    public override string DefaultName => "Protector";
    public override string DefaultDescription =>
        $"The first time your HP is below {P(triggerHp)} at the start of your turn: gain a barrier of {Pct(shieldPercent)} of your max HP (it lasts until it breaks), " +
        $"raise your DEF by {Pct(defBonusPercent)} of base DEF and take {Pct(damageTakenReductionPercent)} less damage for the rest of the battle. Once per battle.";

    public override void OnTurnStart(CardRuntime self, CardRuntime enemy)
    {
        bool triggered = self.GetTalentState("ProtectorTriggered", false);
        if (triggered || self.healthPercent >= triggerHp) return;
        self.SetTalentState("ProtectorTriggered", true);
        int defBonus = self.baseDefense * Scaled(defBonusPercent, self) / 100;
        self.defense += defBonus;
        self.damageTakenReduction += Scaled(damageTakenReductionPercent, self) / 100f;
        int shield = Mathf.Max(1, self.maxHealth * Scaled(shieldPercent, self) / 100);
        self.shield += shield; // no shieldTurns: it stays until it breaks (unless a timed barrier on top of it fades first)
        BattleLog.Passive(self, $"<color=#6FD3FF>[Protector] {self.DisplayName} raises a {shield} barrier, DEF +{defBonus}, damage taken -{damageTakenReductionPercent}%</color>");
    }
}
