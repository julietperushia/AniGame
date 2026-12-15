using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/AmplifierATK")]
public class AmplifierATK : ActiveTalent
{
    [Tooltip("ATK gained per cast, in % of base ATK.")]
    public int atkBonus = 14;
    [Tooltip("Extra ATK (%) for every other Amplifier (ATK or DEF) in the team.")]
    public int perAmplifier = 5;

    public override string DefaultName => "Amplifier ATK";
    public override string DefaultDescription =>
        $"Permanently raise THIS CARD's ATK by {Pct(atkBonus)}, +{perAmplifier}% for every other Amplifier (ATK or DEF) in YOUR TEAM. Stacks.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int pct = Scaled(atkBonus, self) + perAmplifier * OtherAmplifiers(self, this);
        int bonusAtk = Mathf.Max(1, self.SelfBaseAttack(this) * pct / 100); // 3v3: THIS CARD's share
        self.attack += bonusAtk;
        BattleLog.Info($"<color=#6FD3FF>[Amplifier ATK] {self.ActorName} +{pct}%: +{bonusAtk} ATK (now {self.TotalAttack})</color>");
    }

    /// <summary>Amplifier talents (ATK or DEF) of the team other than this one (Dec 2026: +perAmplifier% each).</summary>
    public static int OtherAmplifiers(CardRuntime self, Talent me)
    {
        int n = 0;
        foreach (var t in self.talents) if (t != me && (t is AmplifierATK || t is AmplifierDEF)) n++;
        return n;
    }
}
