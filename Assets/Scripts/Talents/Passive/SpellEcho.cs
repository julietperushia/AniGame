using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/SpellEcho")]
public class SpellEcho : PassiveTalent
{
    [Tooltip("Chance (%) an active talent you cast fires again.")]
    public int chance = 25;
    [Tooltip("Every Nth active cast always echoes (0 = never guaranteed).")]
    [BalancerFixed] public int guaranteedEvery = 3;
    [Tooltip("Power of the echo (0.4 = 40%: every number of the talent that grows with rarity x0.4).")]
    public float echoPower = 0.4f;

    string CountKey => "EchoCount" + GetInstanceID();
    string TurnKey => "EchoTurn" + GetInstanceID();

    public override string DefaultName => "Spell Echo";
    public override string DefaultDescription =>
        $"When you cast an active talent (3v3: any card of your team), {Pct(chance)} chance to cast it again at once at {P(echoPower)} power for no Mana" +
        (guaranteedEvery > 0 ? $"; every {Ordinal(guaranteedEvery)} cast always echoes" : "") + ". Once per turn.";

    static string Ordinal(int n) => n == 1 ? "1st" : n == 2 ? "2nd" : n == 3 ? "3rd" : n + "th";

    public override void OnOwnSkill(CardRuntime self, CardRuntime enemy, ActiveTalent skill)
    {
        var engine = BattleLog.Current;
        if (engine == null || skill == null) return;
        int n = self.GetTalentState(CountKey, 0) + 1;
        self.SetTalentState(CountKey, n);
        if (self.GetTalentState(TurnKey, -1) == engine.TurnIndex) return;
        bool fire = (guaranteedEvery > 0 && n % guaranteedEvery == 0) || BattleRandom.Chance(Scaled(chance, self));
        if (!fire) return;
        self.SetTalentState(TurnKey, engine.TurnIndex);
        engine.EchoSkill(self, enemy, skill, echoPower);
    }
}
