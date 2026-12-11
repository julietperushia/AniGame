using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Talents/Active/PrismShift")]
public class PrismShift : ActiveTalent
{
    [Tooltip("Turns an element change lasts (counted at the start of your turns).")]
    public int turns = 3;
    [Tooltip("Elemental skill damage, in % of your ATK (0.15 = 15%).")]
    public float atkPercent = 0.15f;

    class Shift { public CardRuntime card; public TeamMember member; public CardElement original; public int turns; }
    string Key => "PrismShift" + GetInstanceID();

    public override string DefaultName => "Prism Shift";
    public override string DefaultDescription =>
        $"Turn into the element that counters the enemy best (3v3: the best average against all enemy cards) for {N(turns, "turn")}, " +
        $"then strike for {PctF(atkPercent)} of your ATK as elemental skill damage. If your element is already effective, Prism Shift reshapes another card instead: " +
        "1v1, the enemy turns into an element that is weak against yours and weak against you; 3v3, your ally with the worst element turns into the best one.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        var shifts = Shifts(self);
        float now = DamageCalculator.ElementMul(self, enemy);
        if (now <= 1.01f)
        {
            var best = Best(enemy, out float mul);
            if (mul > now + 0.001f)
            {
                Set(shifts, self, self.IsTeam ? self.currentMember : null, best);
                BattleLog.Info($"<color=#E1BEE7>[Prism Shift] {self.ActorName} turns {ElementSystem.DisplayName(best)} for {turns} turns</color>");
            }
            else BattleLog.Info($"<color=#E1BEE7>[Prism Shift] No element does better against {enemy.DisplayName}</color>");
        }
        else Reshape(self, enemy, shifts);
        int dmg = DamageCalculator.WithElement(DamageCalculator.FromStat(self.TotalAttack, Scaled(atkPercent, self)), self, enemy);
        enemy.TakeDamage(dmg, DamageKind.Skill);
    }

    public override void OnTurnStart(CardRuntime self, CardRuntime enemy)
    {
        var shifts = self.GetTalentState<List<Shift>>(Key, null);
        if (shifts == null) return;
        for (int i = shifts.Count - 1; i >= 0; i--)
        {
            var s = shifts[i];
            if (--s.turns > 0) continue;
            if (s.member != null) s.member.element = s.original; else s.card.element = s.original;
            shifts.RemoveAt(i);
            BattleLog.Passive(self, $"<color=#E1BEE7>[Prism Shift] {(s.member != null ? s.member.name : s.card.DisplayName)} returns to {ElementSystem.DisplayName(s.original)}</color>");
        }
    }

    List<Shift> Shifts(CardRuntime self)
    {
        var list = self.GetTalentState<List<Shift>>(Key, null);
        if (list == null) { list = new List<Shift>(); self.SetTalentState(Key, list); }
        return list;
    }

    void Set(List<Shift> shifts, CardRuntime card, TeamMember member, CardElement e)
    {
        var s = shifts.Find(x => x.card == card && x.member == member);
        if (s == null)
        {
            s = new Shift { card = card, member = member, original = member != null ? member.element : card.element };
            shifts.Add(s);
        }
        s.turns = Mathf.Max(1, turns);
        if (member != null) member.element = e; else card.element = e;
    }

    /// <summary>Element bonus of an attack with element <paramref name="atk"/> (3v3: averaged over the defending team).</summary>
    static float MulVs(CardElement atk, CardRuntime defender)
    {
        if (!defender.IsTeam) return ElementSystem.GetElementMultiplier(atk, defender.element);
        float sum = 0f;
        foreach (var m in defender.members) sum += ElementSystem.GetElementMultiplier(atk, m.element);
        return sum / Mathf.Max(1, defender.members.Count);
    }

    static CardElement Best(CardRuntime enemy, out float bestMul)
    {
        var best = CardElement.Neutral;
        bestMul = -1f;
        foreach (var e in ElementSystem.All)
        {
            float m = MulVs(e, enemy);
            if (m > bestMul + 0.0001f) { best = e; bestMul = m; }
        }
        return best;
    }

    void Reshape(CardRuntime self, CardRuntime enemy, List<Shift> shifts)
    {
        if (self.IsTeam)
        {
            TeamMember worst = null;
            float worstMul = float.MaxValue;
            foreach (var m in self.members)
            {
                float v = MulVs(m.element, enemy);
                if (v < worstMul) { worst = m; worstMul = v; }
            }
            var best = Best(enemy, out float bm);
            if (worst != null && bm > worstMul + 0.001f)
            {
                Set(shifts, self, worst, best);
                BattleLog.Info($"<color=#E1BEE7>[Prism Shift] {self.ActorName} is already effective: {worst.name} turns {ElementSystem.DisplayName(best)}</color>");
            }
            else BattleLog.Info("<color=#E1BEE7>[Prism Shift] The whole team is already in its best elements</color>");
            return;
        }
        // 1v1: the enemy turns into an element yours beats and that hits you weakly
        var mine = self.Element;
        var pick = enemy.element;
        float score = ElementSystem.GetElementMultiplier(mine, pick) - ElementSystem.GetElementMultiplier(pick, mine);
        foreach (var e in ElementSystem.All)
        {
            float atk = ElementSystem.GetElementMultiplier(mine, e);
            if (atk <= 1.01f) continue;
            float sc = atk - ElementSystem.GetElementMultiplier(e, mine);
            if (sc > score + 0.0001f) { pick = e; score = sc; }
        }
        if (pick != enemy.element)
        {
            Set(shifts, enemy, null, pick);
            BattleLog.Info($"<color=#E1BEE7>[Prism Shift] {enemy.DisplayName} is twisted into {ElementSystem.DisplayName(pick)} for {turns} turns</color>");
        }
        else BattleLog.Info($"<color=#E1BEE7>[Prism Shift] {enemy.DisplayName} is already in the worst element for it</color>");
    }
}
