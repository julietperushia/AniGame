using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/AmplifierDEF")]
public class AmplifierDEF : ActiveTalent
{
    [Tooltip("DEF gained per cast, in % of base DEF.")]
    public int defBonus = 14;
    [Tooltip("Extra DEF (%) for every other Amplifier (ATK or DEF) in the team.")]
    public int perAmplifier = 5;

    public override string DefaultName => "Amplifier DEF";
    public override string DefaultDescription =>
        $"Permanently raise THIS CARD's DEF by {Pct(defBonus)}, +{perAmplifier}% for every other Amplifier (ATK or DEF) in YOUR TEAM. Stacks.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int pct = Scaled(defBonus, self) + perAmplifier * AmplifierATK.OtherAmplifiers(self, this);
        int bonusDef = Mathf.Max(1, self.SelfBaseDefense(this) * pct / 100); // 3v3: THIS CARD's share
        self.defense += bonusDef;
        BattleLog.Info($"<color=#6FD3FF>[Amplifier DEF] {self.ActorName} +{pct}%: +{bonusDef} DEF (now {self.TotalDefense})</color>");
    }
}
