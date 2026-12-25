using UnityEngine;

/// <summary>Underdog (Dec 2026): when the ENEMIES have more ATK or DEF, ALLIES gain part of the bigger lead (crossed: their DEF lead
/// gives ATK, their ATK lead gives DEF). Updated at the start of every round.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Underdog")]
public class Underdog : PassiveTalent
{
    [Tooltip("Share of the ENEMIES' bigger lead gained (0.3 = 30%).")]
    public float share = 0.3f;

    public override string DefaultName => "Underdog";
    public override string DefaultDescription =>
        $"If the ENEMIES have more ATK or more DEF than ALLIES, ALLIES gain {PctF(share)} of the bigger lead: a DEF lead gives ATK, an ATK lead gives DEF " +
        "(only the bigger one counts). It follows the stats at the start of every round.";

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => self.underdogShare = Mathf.Max(self.underdogShare, Scaled(share, self));

    /// <summary>Start of every round (and of the battle): both sides' Underdog bonuses from the stats without them.</summary>
    public static void TickRound(BattleEngine e)
    {
        if (e == null) return;
        var a = e.Player;
        var b = e.Enemy;
        if (a.underdogShare <= 0f && b.underdogShare <= 0f) return;
        int pa = a.underdogAtk, pd = a.underdogDef, qa = b.underdogAtk, qd = b.underdogDef;
        a.underdogAtk = a.underdogDef = b.underdogAtk = b.underdogDef = 0;
        int aAtk = a.TotalAttack, aDef = a.TotalDefense, bAtk = b.TotalAttack, bDef = b.TotalDefense;
        Set(a, aAtk, aDef, bAtk, bDef, pa, pd);
        Set(b, bAtk, bDef, aAtk, aDef, qa, qd);
    }

    static void Set(CardRuntime me, int atk, int def, int foeAtk, int foeDef, int prevAtk, int prevDef)
    {
        if (me.underdogShare <= 0f || !me.IsAlive) return;
        int atkLead = foeAtk - atk, defLead = foeDef - def;
        if (atkLead > 0 || defLead > 0)
        {
            if (defLead >= atkLead) me.underdogAtk = Mathf.RoundToInt(defLead * me.underdogShare);
            else me.underdogDef = Mathf.RoundToInt(atkLead * me.underdogShare);
        }
        if (me.underdogAtk == prevAtk && me.underdogDef == prevDef) return;
        string now = me.underdogAtk > 0 ? $"+{me.underdogAtk} ATK (the ENEMIES lead by {defLead} DEF)"
                   : me.underdogDef > 0 ? $"+{me.underdogDef} DEF (the ENEMIES lead by {atkLead} ATK)"
                   : "no bonus (the ENEMIES don't lead)";
        BattleLog.Status(me, $"<color=#BCAAA4>[Underdog] {me.DisplayName}: {now}</color>");
    }
}
