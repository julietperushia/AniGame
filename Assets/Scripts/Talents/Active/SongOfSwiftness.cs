using UnityEngine;

/// <summary>
/// Song of Swiftness (Song &amp; Chorus series; called Dexterity Drive until 15 Dec 2026): THIS CARD gains SPD for good, then deals
/// elemental damage from its SPD, more for each Note consumed. A slower card's normal attack adds a Note to the Song.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/SongOfSwiftness")]
public class SongOfSwiftness : ActiveTalent
{
    [Tooltip("SPD gained for the rest of the battle on every cast, before the hit, in % of base SPD.")]
    public int speedGainPercent = 10;
    [Tooltip("Base damage in % of your SPD (0.05 = 5%).")]
    public float spdPercent = 0.05f;
    [Tooltip("Extra damage per Note consumed, in % of your SPD (0.01 = +1%).")]
    public float perNote = 0.01f;
    [Tooltip("Notes added to the Song when a card slower than THIS CARD makes a normal attack (if the chance below hits).")]
    public int notesPerSlowerAttack = 1;
    [Tooltip("Chance that a slower card's normal attack adds the Notes (0.3 = 30%).")]
    public float noteChance = 0.3f;

    public override TalentSeries Series => TalentSeries.SongAndChorus;
    public override string DefaultName => "Song of Swiftness";
    public override string DefaultDescription =>
        $"Raise THIS CARD's SPD by {Pct(speedGainPercent)} for the rest of the battle, then deal elemental damage equal to {PctF(spdPercent)} of its SPD, " +
        $"+{P(perNote)} of its SPD for each Note consumed. When any card slower than THIS CARD makes a normal attack, {P(noteChance)} chance to add {N(notesPerSlowerAttack, "Note")} to the Song.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        // The SPD gain goes through the stat rules after this call (Blackhole, Chaotic...): count it the same way here.
        int gain = Mathf.Max(0, self.SelfBaseSpeed(this) * Scaled(speedGainPercent, self) / 100);
        self.AddSelfSpeed(this, gain); // 3v3: THIS CARD's own SPD (the stat rules are applied there)
        int speed = self.IsTeam ? self.SelfSpeed(this) : Mathf.Max(1, self.TotalSpeed - gain + Blackhole.EffectiveGain(self, gain));
        int notes = Song.Consume(self, DisplayName);
        float percent = Scaled(spdPercent, self) + notes * Mathf.Max(0f, perNote);
        int damage = DamageCalculator.WithElement(DamageCalculator.FromStat(speed, percent), self, enemy);
        BattleLog.Info($"<color=#6FD3FF>[Song of Swiftness] SPD {speed}: {percent * 100f:0.#}% of it{(notes > 0 ? $" ({notes} Notes)" : "")}</color>");
        self.lastDamageDealt = enemy.TakeDamage(damage, DamageKind.Skill);
    }
}
