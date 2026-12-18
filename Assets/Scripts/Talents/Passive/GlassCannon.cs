using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/GlassCannon")]
public class GlassCannon : PassiveTalent
{
    [Tooltip("DEF lost at the start of the battle (0.25 = 25% of base).")]
    [LowerIsBetter] public float defLoss = 0.25f;
    [Tooltip("Max HP lost at the start of the battle (0.10 = 10%).")]
    [LowerIsBetter] public float hpLoss = 0.10f;
    [Tooltip("ATK gained at the start of the battle (0.35 = +35% of base).")]
    public float atkGain = 0.35f;
    [Tooltip("Crit chance gained (% points; crit chance can't go above 100%). Was crit damage before 11 Dec 2026.")]
    public int critRateGain = 20;

    public override string DefaultName => "Glass Cannon";
    public override string DefaultDescription =>
        $"ALLIES start with -{P(defLoss)} DEF and -{P(hpLoss)} max HP, but +{PctF(atkGain)} ATK and +{Pct(critRateGain)} crit chance.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        int def = Mathf.RoundToInt(self.baseDefense * defLoss);
        int hp = Mathf.RoundToInt(self.baseMaxHealth * hpLoss);
        int atk = Mathf.RoundToInt(self.baseAttack * Scaled(atkGain, self));
        int cr = Scaled(critRateGain, self);
        self.defense -= def;
        self.maxHealth = Mathf.Max(1, self.maxHealth - hp);
        self.health = Mathf.Min(self.health, self.maxHealth);
        self.attack += atk;
        self.critRate = Mathf.Min(100, self.critRate + cr); // 3v3: the team's crit buff counts for every card
        BattleLog.Passive(self, $"<color=#FF8A80>[Glass Cannon] -{def} DEF, -{hp} max HP, +{atk} ATK, +{cr}% crit chance</color>");
    }
}
