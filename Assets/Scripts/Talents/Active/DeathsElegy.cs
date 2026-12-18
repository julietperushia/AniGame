using UnityEngine;

/// <summary>
/// Death's Elegy (Song &amp; Chorus series; called Soul Link until 15 Dec 2026): links ALLIES' Music with the enemy. Healing ALLIES receive
/// also hits the enemy, part of the damage ALLIES take from it is passed on. Each time the enemy heals the link consumes Notes, and
/// breaks if the Song hasn't enough. Damage from the Music adds Notes. Works in CardRuntime (MirrorAndLink, SoulLinkOnHeal).
/// </summary>
[CreateAssetMenu(menuName = "Talents/Active/DeathsElegy")]
public class DeathsElegy : ActiveTalent
{
    [Tooltip("Turns the link lasts (counted at the start of your turns).")]
    public int turns = 2;
    [Tooltip("Part of the healing you receive that also hits the enemy as true damage (0.5 = 50%).")]
    public float healToDamage = 0.5f;
    [Tooltip("Part of the damage you take from the enemy's attacks and skills that it takes instead (0.25 = 25%).")]
    public float damageShare = 0.25f;
    [Tooltip("Notes the link consumes each time the enemy heals (it breaks if the Song has fewer).")]
    [LowerIsBetter] public int notesPerEnemyHeal = 3;
    [Tooltip("Notes added to the Song when the Music damages the enemy (if the chance below hits).")]
    public int notesPerMusicHit = 1;
    [Tooltip("Chance that a Music hit adds the Notes (0.5 = 50%).")]
    public float noteChance = 0.5f;

    public override TalentSeries Series => TalentSeries.SongAndChorus;
    public override string DefaultName => "Death's Elegy";
    public override string DefaultDescription =>
        $"Link ALLIES' Music with the enemy for {N(turns, "turn")}: {PctF(healToDamage)} of the healing ALLIES receive hits the enemy as true damage, " +
        $"and {P(damageShare)} of the damage ALLIES take from its attacks and skills is passed on to it. " +
        $"Each time the enemy heals, the link consumes {notesPerEnemyHeal} Notes, and breaks if there aren't enough. " +
        $"When the ENEMIES take damage from the Music, {P(noteChance)} chance to add {N(notesPerMusicHit, "Note")} to the Song.";

    public override void Activate(CardRuntime self, CardRuntime enemy)
    {
        self.soulLinkTurns = Mathf.Max(self.soulLinkTurns, self.BuffTurns(turns)); // Time Dilation
        self.soulLinkHeal = Scaled(healToDamage, self);
        self.soulLinkShare = damageShare;
        self.soulLinkNoteCost = Mathf.Max(0, notesPerEnemyHeal);
        self.soulLinkNoteGain = Mathf.Max(0, notesPerMusicHit);
        self.soulLinkNoteChance = Mathf.Clamp01(noteChance);
        BattleLog.Info($"<color=#F48FB1>[Death's Elegy] {self.DisplayName} links its Music with {enemy.DisplayName} for {turns} turns</color>");
    }
}
