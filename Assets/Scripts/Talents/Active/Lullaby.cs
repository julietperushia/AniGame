using UnityEngine;

/// <summary>
/// Lullaby (Song &amp; Chorus series; called Sleep until 15 Dec 2026): the enemy sleeps (skips turns, can't evade). Each Note consumed
/// (up to a limit) makes the damage cut on the sleeper smaller. Any card skipping a turn or evading adds Notes to the Song.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/Lullaby")]
public class Lullaby : ActiveTalent
{
    [Tooltip("Turns the enemy sleeps. Attacks don't wake it up.")]
    public int turns = 2;
    [Tooltip("Normal attacks on the sleeping enemy deal this much less damage (0.3 = -30%).")]
    [LowerIsBetter] public float attackDamageCut = 0.3f;
    [Tooltip("Your Mana Regeneration while the enemy sleeps (0.5 = half), so you can't chain it.")]
    public float manaRegenWhileAsleep = 0.5f;
    [Tooltip("Each Note consumed makes the damage cut this much smaller (0.05 = 5 points).")]
    public float perNote = 0.05f;
    [Tooltip("Most Notes one cast consumes.")]
    public int maxNotes = 12;
    [Tooltip("Notes added to the Song whenever any card skips a turn (Stun, Freeze, Sleep) or evades.")]
    public int notesPerSkip = 2;

    public override TalentSeries Series => TalentSeries.SongAndChorus;
    public override string DefaultName => "Lullaby";
    public override string DefaultDescription =>
        $"Put the enemy to sleep for {N(turns, "turn")}: it skips its turns and can't evade (attacks don't wake it). " +
        $"Meanwhile ALLIES' normal attacks on it deal {P(attackDamageCut)} less damage and ALLIES' Mana Regeneration is {(manaRegenWhileAsleep <= 0f ? "stopped" : $"cut to {P(manaRegenWhileAsleep)}")}. " +
        $"Consumes up to {maxNotes} Notes: each makes that damage cut {P(perNote)} less. " +
        $"When any card skips its turn (Stun, Freeze, Sleep) or evades, add {N(notesPerSkip, "Note")} to the Song.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        int notes = Song.Consume(self, DisplayName, Mathf.Max(0, maxNotes));
        float cut = Mathf.Max(0f, attackDamageCut - notes * Mathf.Max(0f, perNote));
        if (notes > 0) BattleLog.Info($"<color=#9FA8DA>[Lullaby] {notes} Notes soften it: attacks on the sleeper -{cut * 100f:0.#}%</color>");
        StatusEffects.ApplySleep(enemy, turns, cut, manaRegenWhileAsleep);
    }
}
