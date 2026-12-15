using UnityEngine;

/// <summary>
/// Perfect Rhythm (Song &amp; Chorus series, Dec 2026): fills the Song at the start (3 Notes per Song &amp; Chorus talent in the battle).
/// 3v3: when 2+ Notes are consumed at once, a Note comes back and ALLIES' next normal attack hits harder (Song.Consume).
/// 1v1: THIS CARD deals more damage for each Note in the Song (CardRuntime.DamageMultiplier), and every normal attack adds a Note.
/// </summary>
[CreateAssetMenu(menuName = "Talents/Passive/PerfectRhythm")]
public class PerfectRhythm : PassiveTalent
{
    [Tooltip("Notes at the start of the battle for each Song & Chorus talent in it (both sides, this one included).")]
    public int notesPerSeriesTalent = 3;
    [Tooltip("3v3: Note given back when 2 or more Notes are consumed at once.")]
    public int teamNoteBack = 1;
    [Tooltip("3v3: ALLIES' next normal attack after such a consume deals this much more (0.05 = +5%).")]
    public float teamNextAttack = 0.05f;
    [Tooltip("1v1: THIS CARD's damage per Note in the Song (0.05 = +5%). The Notes aren't used up.")]
    public float soloPerNote = 0.05f;
    [Tooltip("1v1: Notes added to the Song when any card makes a normal attack (if the chance below hits).")]
    public int soloNotesPerAttack = 1;
    [Tooltip("1v1: chance that a normal attack adds the Notes (0.15 = 15%).")]
    public float soloNoteChance = 0.15f;

    public override TalentSeries Series => TalentSeries.SongAndChorus;
    public override string DefaultName => "Perfect Rhythm";
    public override string DefaultDescription =>
        $"Add {N(notesPerSeriesTalent, "Note")} to the Song for each Song & Chorus talent in the battle. " + ByMode(
            $"When 2 or more Notes are consumed at once, add {N(teamNoteBack, "Note")} to the Song and ALLIES' next normal attack deals +{PctF(teamNextAttack)} damage.",
            $"THIS CARD deals +{P(soloPerNote)} damage for each Note in the Song. When any card makes a normal attack, {P(soloNoteChance)} chance to add {N(soloNotesPerAttack, "Note")} to the Song.");

    public override void OnBattleStart(CardRuntime self, CardRuntime enemy)
    {
        if (!self.IsTeam) self.rhythmPerNote = Mathf.Max(self.rhythmPerNote, soloPerNote);
        var e = BattleLog.Current;
        int n = 0;
        foreach (var side in e != null ? new[] { e.Player, e.Enemy } : new[] { self, enemy })
            if (side != null) foreach (var t in side.talents) if (t != null && t.Series == TalentSeries.SongAndChorus) n++;
        Song.Gain(self, n * Mathf.Max(0, notesPerSeriesTalent), $"Perfect Rhythm ({n} Song & Chorus talent{(n == 1 ? "" : "s")} in the battle)");
    }
}
