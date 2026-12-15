using UnityEngine;

/// <summary>
/// Werewolf (Lunar Phase series, Dec 2026): every cast stores 1 Blood stack. When FULL MOON comes (on any card's turn) every
/// Blood stack becomes one empowered attack: THIS CARD's next attacks (one per stack) deal more damage and heal ALLIES.
/// A missed or evaded attack keeps its stack.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/Werewolf")]
public class Werewolf : ActiveTalent
{
    [Tooltip("Blood stacks gained per cast.")]
    public int bloodPerCast = 1;
    [Tooltip("Empowered attacks: extra damage (0.8 = +80%).")]
    public float damageBoost = 0.8f;
    [Tooltip("Empowered attacks: ALLIES heal this part of the damage dealt (0.8 = 80%).")]
    public float heal = 0.8f;

    public override TalentSeries Series => TalentSeries.LunarPhase;
    public override string DefaultName => "Werewolf";
    public override string DefaultDescription =>
        $"Gain {Num(bloodPerCast)} Blood stack{(bloodPerCast == 1 ? "" : "s")}. When FULL MOON comes (even on another card's turn), every Blood stack turns into one empowered attack: " +
        $"THIS CARD's next attacks (one per stack) deal +{PctF(damageBoost)} damage and heal ALLIES {P(heal)} of the damage dealt. A missed attack keeps its stack.";

    string Key(string what) => $"werewolf.{what}#{GetInstanceID()}";
    public int Blood(CardRuntime self) => self.GetTalentState(Key("blood"), 0);
    public int Frenzy(CardRuntime self) => self.GetTalentState(Key("frenzy"), 0);

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy) => LunarCycle.MakeDark(self, this);

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int b = Blood(self) + Mathf.Max(1, bloodPerCast);
        self.SetTalentState(Key("blood"), b);
        BattleLog.Info($"<color=#A1887F>[Werewolf] {self.ActorName} gathers Blood ({b} stack{(b == 1 ? "" : "s")}, {Frenzy(self)} empowered attack{(Frenzy(self) == 1 ? "" : "s")} ready) - {LunarCycle.Name(LunarCycle.Current)}</color>");
    }

    public override void OnMoonPhase(CardRuntime self, CardRuntime enemy, MoonPhase phase)
    {
        if (phase != MoonPhase.FullMoon) return;
        int b = Blood(self);
        if (b <= 0) return;
        int f = Frenzy(self) + b;
        self.SetTalentState(Key("blood"), 0);
        self.SetTalentState(Key("frenzy"), f);
        var m = self.Holder(this);
        BattleLog.Passive(self, $"<color=#A1887F>[Werewolf] FULL MOON! {(m != null ? m.name : self.DisplayName)} turns: {f} empowered attack{(f == 1 ? "" : "s")}</color>");
    }

    public override void OnBeforeAttack(CardRuntime self, CardRuntime enemy)
    {
        var e = BattleLog.Current;
        self.SetTalentState(Key("pending"), false);
        if (Frenzy(self) <= 0 || (e != null && e.CurrentAttack != null && e.CurrentAttack.skillHit)) return;
        self.attackBoost += Scaled(damageBoost, self);
        self.attackDrain += heal;
        self.SetTalentState(Key("pending"), true);
    }

    public override void OnAfterAttack(CardRuntime self, CardRuntime enemy)
    {
        if (!self.GetTalentState(Key("pending"), false)) return;
        self.SetTalentState(Key("pending"), false);
        if (!self.lastAttackLanded) return;
        int f = Mathf.Max(0, Frenzy(self) - 1);
        self.SetTalentState(Key("frenzy"), f);
        BattleLog.Status(self, $"<color=#A1887F>[Werewolf] A wolf's bite! ({f} empowered attack{(f == 1 ? "" : "s")} left)</color>");
    }
}
