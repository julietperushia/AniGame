using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One card of a 3v3 team. The team shares one HP / ATK / DEF / mana / evasion pool (a team CardRuntime);
/// each card keeps its own SPD (turn order), element (its attacks), crit and active talent.
/// </summary>
public class TeamMember
{
    public string name = "Card";
    public CardRarity rarity = CardRarity.God;
    public CardElement element = CardElement.Neutral;
    public int baseSpeed = 100;
    public int critRate = 5;
    public int critDamage = 135;
    public int evasion = 5;
    public int hp, atk, def;           // this card's share of the team pool
    public readonly List<Talent> talents = new List<Talent>();
    public int index;                  // 0..2 inside its team
    public Card art;                   // optional (names / pictures)
    /// <summary>Turns per round (a boss fighting a team alone acts 3 times: at full, 2/3 and 1/3 of its SPD).</summary>
    public int actionsPerRound = 1;
    /// <summary>Talent names when the battle began (saved battle logs: the web Battle Simulator re-runs from them).</summary>
    public List<string> startTalents;
    /// <summary>Element when the battle began (Prism Shift and weather can change it during the battle).</summary>
    public CardElement? startElement;
    public Sprite portrait;            // optional picture when there is no Card (bosses)
    internal int nextActive;

    // 3v3 (Dec 2026): what an active talent gives that only works while attacking stays on the card that cast it
    // (Precision's crit, Blood Pact's lifesteal). Global stats (HP, ATK, DEF, evasion, mana) and passives stay team-wide.
    public int bonusCrit;
    public int bonusCritDamage;
    public bool critIgnoresEvasion;
    public int lifestealTimed;
    public int lifestealTurns;
    // 3v3 scope (Dec 2026): SPD a "THIS CARD" talent gave only this card (Haste, Song of Swiftness, Lucky Coin, Overcharge...)
    public int bonusSpeed;
    public float hasteChance;          // Haste: this card's chance to attack again while it is faster
    public bool elementLocked;         // Weather talents: this card keeps its weather element (Prism Shift can't change it)
    public bool ignoreWeakness;        // Weather talents: enemy element advantage (and weather double damage) can't hurt it

    public int Tier => GameRules.Tier(rarity);

    /// <summary>Current SPD: this card's base SPD scaled by the team's SPD changes (Frostbite...), plus its own SPD (Haste, Song of Swiftness...).</summary>
    public int Speed(CardRuntime team)
    {
        if (team == null || team.baseSpeed <= 0) return Mathf.Max(1, baseSpeed + bonusSpeed);
        return Mathf.Max(1, Mathf.RoundToInt(baseSpeed * team.TotalSpeed / (float)team.baseSpeed) + bonusSpeed);
    }

    /// <summary>Mana this card adds to the team pool: 100, or more when its active talent costs more (Soul Swap 200).</summary>
    public int PoolShare
    {
        get
        {
            int share = 100;
            foreach (var t in talents) if (t is ActiveTalent a) share = Mathf.Max(share, a.BaseCost);
            return share;
        }
    }

    public string TalentNames => string.Join(" + ", talents.ConvertAll(t => t != null ? t.DisplayName : "-"));
}
