using UnityEngine;

/// <summary>Bishop (Chess Piece series, Dec 2026): the ENEMIES' fastest card loses part of its current ATK and DEF, ALLIES' slowest card gets them.
/// 3v3 ATK / DEF are team averages: a card's points count as points / card count. The King casts it too.</summary>
[CreateAssetMenu(menuName = "Talents/Active/Bishop")]
public class Bishop : ActiveTalent
{
    [Tooltip("Part of the current ATK and DEF taken (0.08 = 8%).")]
    public float steal = 0.08f;

    public override TalentSeries Series => TalentSeries.ChessPiece;
    public override string DefaultName => "Bishop";
    public override string DefaultDescription => ByMode(
        $"The ENEMIES' fastest card loses {PctF(steal)} of its current ATK and DEF, and ALLIES' slowest card gains them.",
        $"The enemy loses {PctF(steal)} of its current ATK and DEF, and THIS CARD gains them.");

    public override void Activate(CardRuntime self, CardRuntime enemy) => Move(self, enemy, this);

    public static void Move(CardRuntime self, CardRuntime enemy, Bishop b)
    {
        float p = Mathf.Clamp01(b.steal * Power(self));
        var fast = ChessBoard.Fastest(enemy);
        // the card's own current ATK / DEF, in card points
        float atk = fast != null ? fast.atk * enemy.TotalAttack / (float)Mathf.Max(1, enemy.baseAttack) : enemy.TotalAttack;
        float def = fast != null ? fast.def * enemy.TotalDefense / (float)Mathf.Max(1, enemy.baseDefense) : enemy.TotalDefense;
        int a = Mathf.RoundToInt(atk * p), d = Mathf.RoundToInt(def * p);
        if (a + d <= 0) return;
        enemy.attack -= Mathf.RoundToInt(a / (float)enemy.StatN);
        enemy.defense -= Mathf.RoundToInt(d / (float)enemy.StatN);
        self.attack += Mathf.RoundToInt(a / (float)self.StatN);
        self.defense += Mathf.RoundToInt(d / (float)self.StatN);
        var slow = ChessBoard.Slowest(self);
        BattleLog.Info($"<color=#BA68C8>[Bishop] {(fast != null ? fast.name : enemy.DisplayName)} loses {a} ATK and {d} DEF to {(slow != null ? slow.name : self.DisplayName)}</color>");
    }
}
