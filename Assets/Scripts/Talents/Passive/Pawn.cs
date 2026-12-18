using UnityEngine;

/// <summary>
/// Pawn (Chess Piece series, Dec 2026): THIS CARD deals less damage but gets a barrier from what it deals (CardRuntime.DamageMultiplier /
/// ApplyHpDamage). After its own turns it promotes to a QUEEN: big stat boost, and the penalty and barrier end.
/// A promoted Pawn lets a King on its team castle (3v3).
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/Pawn")]
public class Pawn : PassiveTalent
{
    [Tooltip("THIS CARD deals this much less damage until it promotes (0.5 = -50%).")]
    [LowerIsBetter] public float damageCut = 0.5f;
    [Tooltip("Barrier gained from the damage THIS CARD deals until it promotes (1 = 100%).")]
    public float barrierShare = 1f;
    [Tooltip("THIS CARD's own turns before it promotes to a Queen (at the start of the next one).")]
    [LowerIsBetter] public int promoteAfterTurns = 6;
    [Tooltip("Queen: ATK, DEF, SPD and max HP gained, in % of THIS CARD's base stats (0.5 = +50%).")]
    public float queenBonus = 0.5f;

    public override TalentSeries Series => TalentSeries.ChessPiece;
    public override string DefaultName => "Pawn";
    public override string DefaultDescription =>
        $"THIS CARD deals {P(damageCut)} less damage, but gains a barrier equal to {PctF(barrierShare)} of the damage it deals. " +
        $"At the start of its {Ordinal(promoteAfterTurns + 1)} own turn it promotes to a QUEEN: +{PctF(queenBonus)} ATK, DEF, SPD and max HP, and the damage cut and barrier end.";

    static string Ordinal(int n) => n + (n % 100 >= 11 && n % 100 <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th");

    string Key => $"pawn.turns#{GetInstanceID()}";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.pawnCut = Mathf.Clamp01(damageCut);
        self.pawnBarrier = Mathf.Max(0f, Scaled(barrierShare, self));
        self.pawnOwner = self.Holder(this);
        self.SetTalentState(Key, 0);
    }

    public override void OnTurnStart(CardRuntime self, CardRuntime enemy)
    {
        if (self.pawnOwner != self.Holder(this) || (self.pawnCut <= 0f && self.pawnBarrier <= 0f)) return; // promoted already
        int n = self.GetTalentState(Key, 0) + 1;
        self.SetTalentState(Key, n);
        if (n <= Mathf.Max(0, promoteAfterTurns)) return;
        Promote(self, enemy);
    }

    void Promote(CardRuntime self, CardRuntime enemy)
    {
        var m = self.Holder(this);
        float q = Scaled(queenBonus, self);
        int atk = Mathf.RoundToInt(self.SelfBaseAttack(this) * q), def = Mathf.RoundToInt(self.SelfBaseDefense(this) * q);
        int spd = Mathf.RoundToInt(self.SelfBaseSpeed(this) * q), hp = Mathf.RoundToInt(self.SelfBaseHealth(this) * q);
        self.pawnCut = 0f;
        self.pawnBarrier = 0f;
        self.attack += atk;
        self.defense += def;
        self.AddSelfSpeed(this, spd);
        self.maxHealth += hp;
        self.health += hp;
        self.hasQueen = true;
        self.queenMember = m;
        BattleLog.Passive(self, $"<color=#FFD54F>[Pawn] {(m != null ? m.name : self.DisplayName)} reaches the last rank and promotes to a QUEEN! +{atk} ATK, +{def} DEF, +{spd} SPD, +{hp} max HP</color>");
        foreach (var t in self.talents.ToArray())
            if (t is King k) k.TryCastle(self, enemy); // 3v3: a King and a Queen on the team
    }
}
