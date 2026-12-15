using UnityEngine;

/// <summary>
/// Requiem (Song &amp; Chorus series, Dec 2026): marks the enemy; whenever it takes damage it takes extra elemental damage from THIS CARD's
/// ATK (more for each Note consumed by the cast). Whenever an ALLY takes damage, a Note is added to the Song. Works in Song.OnDamaged.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/Requiem")]
public class Requiem : ActiveTalent
{
    [Tooltip("Turns the mark lasts (counted at the end of the marked card's turns).")]
    public int turns = 3;
    [Tooltip("Extra elemental damage each time the marked enemy takes damage, in % of THIS CARD's ATK (0.05 = 5%).")]
    public float atkPercent = 0.05f;
    [Tooltip("Extra % of ATK per Note consumed by the cast (0.01 = +1%).")]
    public float perNote = 0.01f;
    [Tooltip("Notes added to the Song when an ALLY takes damage (if the chance below hits).")]
    public int notesPerAllyHit = 1;
    [Tooltip("Chance that an ALLY taking damage adds the Notes (0.5 = 50%).")]
    public float noteChance = 0.5f;

    public override TalentSeries Series => TalentSeries.SongAndChorus;
    public override string DefaultName => "Requiem";
    public override string DefaultDescription =>
        $"Mark the enemy with Requiem for {N(turns, "turn")}: whenever it takes damage, it takes extra elemental damage equal to {PctF(atkPercent)} of THIS CARD's ATK. " +
        $"Consumes all Notes: +{P(perNote)} of ATK for each. Whenever an ALLY takes damage, {P(noteChance)} chance to add {N(notesPerAllyHit, "Note")} to the Song.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int notes = Song.Consume(self, DisplayName);
        float p = Scaled(atkPercent, self) + notes * Mathf.Max(0f, perNote);
        var target = StatusEffects.Aim(enemy); // Backfire
        if (target.ResistsDebuff()) return;
        target.requiemTurns = Mathf.Max(target.requiemTurns, turns);
        target.requiemPercent = p; // Spell Echo's weaker copy is already in Scaled
        target.requiemSource = self;
        target.requiemOwner = self.Holder(this);
        BattleLog.Status(target, $"<color=#9575CD>[Requiem] {target.DisplayName} is marked: +{p * 100f:0.#}% of ATK on every hit for {turns} turns</color>");
    }
}
