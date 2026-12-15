using UnityEngine;

/// <summary>
/// King (Chess Piece series, Dec 2026): every cast turns THIS CARD into a random piece until its next cast (1/3 each):
/// ROOK (Rook's move at once, and its guard while it lasts), BISHOP (Bishop's move at once) or KNIGHT (Knight's attacks).
/// CASTLING keeps all three for good: Knight always on, and every cast makes the Rook and the Bishop moves together.
/// 1v1: a small chance to castle on each cast. 3v3: no random castling; the King castles when YOUR TEAM has a Queen (a promoted Pawn).
/// The pieces use the numbers of the Rook, Bishop and Knight talents.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/King")]
public class King : ActiveTalent
{
    [Tooltip("1v1: chance to castle on each cast (0.1 = 10%).")]
    public float castlingChance = 0.1f;

    public override TalentSeries Series => TalentSeries.ChessPiece;
    public override string DefaultName => "King";

    const string Pieces = "THIS CARD becomes a random piece until its next cast (each 1/3): ROOK (casts Rook at once and keeps Rook's guard), BISHOP (casts Bishop at once) or KNIGHT (gains Knight).";
    const string Castled = "If YOUR TEAM has a King and a Queen (a promoted Pawn), YOUR King castles: it gains the 3 Chess Piece talents permanently (Knight always on, and every cast casts Rook and Bishop together).";
    public override string DefaultDescription => Pieces + " " + ByMode("No random Castling.", $"{PctF(castlingChance)} chance to castle on each cast.") + " " + Castled;

    string Key(string what) => $"king.{what}#{GetInstanceID()}";
    public bool IsCastled(CardRuntime self) => self.GetTalentState(Key("castled"), false);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var m = self.Holder(this);
        string who = m != null ? m.name : self.DisplayName;
        if (!IsCastled(self))
        {
            // a King and a Queen on YOUR TEAM always castle; 1v1 also has a small chance on every cast
            bool castle = self.hasQueen || (!self.IsTeam && BattleRandom.Value < Mathf.Clamp01(Scaled(castlingChance, self)));
            if (castle) Castle(self, enemy);
        }
        if (IsCastled(self))
        {
            BattleLog.Info($"<color=#FFD54F>[King] {who} commands the castled board: Rook and Bishop move together!</color>");
            Rook.Move(self, this, ChessBoard.Piece<Rook>());
            Bishop.Move(self, enemy, ChessBoard.Piece<Bishop>());
            return;
        }
        Drop(self);
        int roll = BattleRandom.Range(0, 3);
        self.SetTalentState(Key("piece"), roll + 1);
        switch (roll)
        {
            case 0:
                BattleLog.Info($"<color=#FFD54F>[King] {who} becomes a ROOK</color>");
                HoldRook(self);
                Rook.Move(self, this, ChessBoard.Piece<Rook>());
                break;
            case 1:
                BattleLog.Info($"<color=#FFD54F>[King] {who} becomes a BISHOP</color>");
                Bishop.Move(self, enemy, ChessBoard.Piece<Bishop>());
                break;
            default:
                BattleLog.Info($"<color=#FFD54F>[King] {who} becomes a KNIGHT</color>");
                HoldKnight(self);
                break;
        }
    }

    /// <summary>A Pawn of YOUR TEAM just promoted (1v1: THIS CARD's own Pawn): the King castles at once.</summary>
    public void TryCastle(CardRuntime self, CardRuntime enemy)
    {
        if (!self.hasQueen || IsCastled(self)) return;
        Castle(self, enemy);
    }

    void Castle(CardRuntime self, CardRuntime enemy)
    {
        Drop(self);
        self.SetTalentState(Key("castled"), true);
        HoldRook(self);
        HoldKnight(self);
        var m = self.Holder(this);
        BattleLog.Passive(self, $"<color=#FFD54F>[King] CASTLING! {(m != null ? m.name : self.DisplayName)} keeps the Rook, the Bishop and the Knight for good</color>");
    }

    void HoldRook(CardRuntime self)
    {
        var r = ChessBoard.Piece<Rook>();
        self.SetTalentState(Key("rookGuard"), true);
        self.rookGuard = Mathf.Max(self.rookGuard, Mathf.Clamp01(r.slowGuard * Power(self)));
        self.rookOwner = self.Holder(this);
    }

    void HoldKnight(CardRuntime self)
    {
        self.SetTalentState(Key("knight"), true);
        self.thief = true;
        self.thiefOwner = self.Holder(this);
        self.thiefShieldShare = Mathf.Max(self.thiefShieldShare, ChessBoard.Piece<Knight>().baitShield);
    }

    /// <summary>The piece held since the last cast ends (a real Rook / Knight talent on the side keeps its own effect).</summary>
    void Drop(CardRuntime self)
    {
        if (self.GetTalentState(Key("rookGuard"), false))
        {
            self.SetTalentState(Key("rookGuard"), false);
            if (!self.HasTalent<Rook>()) { self.rookGuard = 0f; self.rookOwner = null; }
        }
        if (self.GetTalentState(Key("knight"), false))
        {
            self.SetTalentState(Key("knight"), false);
            if (!self.HasTalent<Knight>()) { self.thief = false; self.thiefOwner = null; self.thiefShieldShare = 0f; }
        }
        self.SetTalentState(Key("piece"), 0);
    }

    /// <summary>For the status chip: 0 none, 1 Rook, 2 Bishop, 3 Knight, 4 castled.</summary>
    public int PieceOf(CardRuntime self) => IsCastled(self) ? 4 : self.GetTalentState(Key("piece"), 0);
}
