using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Passive/Infernus")]
public class Infernus : PassiveTalent
{
    [Tooltip("Part of your normal attack damage dealt as true damage (0.15 = 15%).")]
    public float truePart = 0.15f;
    [Tooltip("The true part can't go above this, even with rarity bonus (0.9 = 90%).")]
    public float maxTruePart = 0.9f;
    [Tooltip("You heal this part of the true damage (0.5 = 50%).")]
    public float heal = 0.5f;
    [Tooltip("3v3: the other cards' attacks get this share of the true damage, and don't heal (0.5 = half).")]
    [BalancerFixed] public float allyEffect = 0.5f;

    public override string DefaultName => "Infernus";
    public override string DefaultDescription =>
        $"{PctF(truePart, maxTruePart)} of THIS CARD's normal attack damage is dealt as true damage, and ALLIES heal {P(heal)} of it. " +
        $"Its TEAMMATES' attacks get {(Mathf.Approximately(allyEffect, 0.5f) ? "half" : P(allyEffect))} of the true damage and no healing.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.infernusPercent = Mathf.Min(maxTruePart, Scaled(truePart, self));
        self.infernusHeal = heal;
        self.infernusOwner = self.Holder(this);
        self.infernusAllyShare = Mathf.Clamp01(allyEffect);
    }
}
