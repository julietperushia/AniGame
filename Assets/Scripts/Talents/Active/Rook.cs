using UnityEngine;

/// <summary>
/// Rook (Chess Piece series, Dec 2026): trades THIS CARD's SPD for ATK and DEF, point for point. While THIS CARD is the slowest card
/// in the battle, ALLIES take less damage (CardRuntime.DamageMultiplier). The King casts it too.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/Rook")]
public class Rook : ActiveTalent
{
    [Tooltip("SPD THIS CARD loses per cast, in % of its current SPD (0.12 = 12%).")]
    [TradeOff] public float speedCut = 0.12f;
    [Tooltip("ATK and DEF gained for each SPD point lost.")]
    public float statPerSpeed = 1f;
    [Tooltip("While THIS CARD is the slowest card in the battle, ALLIES take this much less damage (0.08 = 8%).")]
    public float slowGuard = 0.08f;

    public override TalentSeries Series => TalentSeries.ChessPiece;
    public override string DefaultName => "Rook";
    public override string DefaultDescription =>
        $"Decrease THIS CARD's SPD by {P(speedCut)} of its current SPD, and give it {Dec(statPerSpeed)} ATK and DEF for each SPD point lost. " +
        $"While THIS CARD is the slowest card in the battle, ALLIES take {PctF(slowGuard)} less damage.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        self.rookGuard = Mathf.Max(self.rookGuard, Mathf.Clamp01(Scaled(slowGuard, self)));
        self.rookOwner = self.Holder(this);
    }

    public override void Activate(CardRuntime self, CardRuntime enemy) => Move(self, this, this);

    /// <summary>The Rook's move for the card that holds <paramref name="scope"/> (the Rook, or a King casting it).</summary>
    public static void Move(CardRuntime self, Talent scope, Rook r)
    {
        var m = self.Holder(scope);
        int spd = ChessBoard.SpeedOf(self, m);
        int cut = Mathf.RoundToInt(spd * Mathf.Clamp01(r.speedCut));
        if (cut <= 0) return;
        self.AddSelfSpeed(scope, -cut);
        int pts = Mathf.Max(0, Mathf.RoundToInt(cut * r.statPerSpeed * Power(self)));
        int avg = Mathf.Max(0, Mathf.RoundToInt(pts / (float)self.StatN)); // 3v3: THIS CARD's part of the team's average ATK / DEF
        self.attack += avg;
        self.defense += avg;
        BattleLog.Info($"<color=#A1887F>[Rook] {(m != null ? m.name : self.DisplayName)} digs in: -{cut} SPD, +{pts} ATK and DEF</color>");
    }
}
