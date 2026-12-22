namespace BattleLogAnalyzer.Services;

/// <summary>One way to answer something: a talent and why it works.</summary>
public record CounterPick(string Talent, string Why);

/// <summary>
/// Which talents counter which (Dec 2026), written from the talents' current descriptions. Two parts:
/// <list type="bullet">
/// <item><see cref="ByEnemyTalent"/>: the enemy has talent X, so these talents answer it.</item>
/// <item><see cref="Situations"/>: something happened in the battle (higher enemy ATK, lots of healing, lost turns...).</item>
/// </list>
/// Names are display names; a counter that isn't in the game any more is skipped at run time (renamed talents are
/// found through <see cref="GameDataService.FindByName"/>). When a talent changes what it does, update its lines here.
/// </summary>
public static class CounterBook
{
    // ---------------------------------------------------------------- shared answers
    static readonly CounterPick[] HealCut =
    {
        new("Rot", "its healing and lifesteal are 75% weaker"),
        new("Blaze", "Burn cuts its healing by 80%"),
        new("Greedy", "80% of every heal it gets heals you instead"),
    };
    static readonly CounterPick[] LifestealCut =
    {
        new("Rot", "its lifesteal is 75% weaker"),
        new("Dispel", "strips its lifesteal and raised stats"),
        new("Time Dilation", "its timed buffs last half as long"),
    };
    static readonly CounterPick[] BarrierBreak =
    {
        new("Shatter Shield", "your hits do double damage to its barrier"),
        new("Knight", "your normal attacks ignore its barrier and steal it"),
        new("Dispel", "strips its barrier"),
    };
    static readonly CounterPick[] AntiEvasion =
    {
        new("True Sight", "takes 40% of its evasion, and your attacks can't be evaded"),
        new("Precision", "your critical hits can't be evaded"),
        new("Charge Strike", "a 3x hit that can't be evaded"),
        new("Dispel", "strips evasion above 5"),
    };
    static readonly CounterPick[] AntiControl =
    {
        new("Purify", "removes Stun, Freeze, Sleep, Blind, Silence and stops new debuffs for 2 turns"),
        new("Gigantify", "60% chance to shrug off each debuff"),
        new("Backfire", "its debuffs land on it instead"),
    };
    static readonly CounterPick[] AntiDot =
    {
        new("Purify", "removes Burn, Poison and Bleed and heals per debuff removed"),
        new("Gigantify", "60% chance to shrug off each stack"),
        new("Backfire", "its debuffs land on it instead"),
    };
    static readonly CounterPick[] AntiStatDrop =
    {
        new("Backfire", "its stat drops land on it instead"),
        new("Chaotic", "drops become raises (and heal you); careful, it reverses your raises too"),
        new("Purify", "removes stat drops"),
        new("Gigantify", "60% chance to shrug off each drop"),
    };
    static readonly CounterPick[] AntiStatRaise =
    {
        new("Blackhole", "it can't raise ATK, DEF, SPD or max HP"),
        new("Dispel", "strips its raised stats"),
        new("Doppelganger", "you gain 110% of every stat it raises"),
    };
    /// <summary>Comet against a Solar System planet: the planet's orbit is knocked back.</summary>
    static CounterPick Comet(string planet) => new("Comet", $"knocks {planet}'s orbit back, so its free casts come later");
    static readonly CounterPick[] AntiBigHit =
    {
        new("Ironclad", "no single hit can take more than 15% of your max HP"),
        new("Mecha Suit", "a big hit stops at each HP line"),
    };
    static readonly CounterPick[] AntiTrueDamage =
    {
        new("Mirror Coat", "cuts skill and true damage by 35% and reflects 65% of what it blocks"),
        new("Ironclad", "no single hit can take more than 15% of your max HP"),
    };
    static readonly CounterPick[] AntiCaster =
    {
        new("Restricted Instinct", "silences it: no active talent for 2 turns"),
        new("Cursed", "every cast costs it 8% of its max HP"),
        new("Tax Collector", "its casts cost 30% more Mana and you get the extra"),
        new("Silence", "after each cast it gets no Mana for 4 turns, and you take less damage"),
    };
    static readonly CounterPick[] ManyHits =
    {
        new("Poison", "small % max HP ticks aren't capped like one big hit"),
        new("Blaze", "small % max HP ticks aren't capped like one big hit"),
        new("Flurry", "3 small hits instead of one big one"),
    };

    /// <summary>The enemy has this talent: these answer it (best first).</summary>
    public static readonly Dictionary<string, CounterPick[]> ByEnemyTalent = new(StringComparer.OrdinalIgnoreCase)
    {
        // ---- healing and lifesteal
        ["Regeneration"] = Concat(HealCut, new CounterPick("Dispel", "strips its Regeneration stacks")),
        ["Celestial Blessing"] = Concat(HealCut[..1], new CounterPick("Tax Collector", "its casts cost 30% more Mana"), new CounterPick("Celestial Influence", "its Mana Regeneration is cut by 40%, and it takes true damage whenever either side gains Mana")),
        ["Leech"] = HealCut,
        ["Life Sap"] = HealCut,
        ["Infernus"] = Concat(HealCut[..2], new CounterPick("Mirror Coat", "cuts its true damage")),
        ["Werewolf"] = HealCut[..2],
        ["Lethal Clarity"] = new[] { AntiBigHit[0], new CounterPick("Rot", "its critical-hit heals are 75% weaker"), new CounterPick("Thorns", "reflects 25% of crit damage") },
        ["Elemental Reaction"] = new[] { new CounterPick("Mirror Coat", "cuts its reaction true damage"), HealCut[0] },
        ["Moon Priestess"] = HealCut,
        ["Sun's Grace"] = HealCut,
        ["Mana Conduit"] = new[] { HealCut[0], BarrierBreak[0] },
        ["Blood Pact"] = LifestealCut,
        ["Blood Surge"] = LifestealCut[..2],
        ["Bloodthirster"] = LifestealCut[..2],
        ["Guts"] = new[] { new CounterPick("Hemorrhage", "Guts clears Burn and Poison, not Bleed"), LifestealCut[0] },
        ["Death's Elegy"] = new[] { new CounterPick("Rot", "less healing means less Elegy damage to you"), new CounterPick("Mirror Coat", "cuts its true damage") },
        ["Doppelganger"] = new[] { new CounterPick("Blackhole", "it can't raise stats by copying yours"), new CounterPick("Rot", "its copied heals are 75% weaker") },
        ["Greedy"] = new[] { new CounterPick("Rot", "the heals it steals are 75% weaker") },

        // ---- evasion and misses
        ["Evasion"] = Concat(AntiEvasion, new CounterPick("Moonblade", "during CRESCENT MOON it can't evade")),
        ["Counter Stance"] = Concat(AntiEvasion[..3], new CounterPick("Frostbite", "a frozen card can't evade")),
        ["Blind"] = AntiControl,
        ["Momentum"] = new[] { new CounterPick("Evasion", "every evade resets all its stacks"), new CounterPick("Blind", "every miss resets all its stacks"), new CounterPick("Counter Stance", "evades reset its stacks and strike back") },
        ["Slayer"] = new[] { new CounterPick("Blind", "half its attacks miss"), new CounterPick("Evasion", "dodge the % HP hits") },

        // ---- damage reduction and reflect
        ["Endurance"] = new[] { new CounterPick("Shatter Shield", "its reflect can't hurt you"), new CounterPick("Piercing Edge", "its damage reduction loses half its effect"), new CounterPick("Knight", "your normal attacks ignore damage reduction"), new CounterPick("Dispel", "strips Endurance"), new CounterPick("Time Dilation", "Endurance lasts half as long") },
        ["Thorns"] = new[] { new CounterPick("Shatter Shield", "Thorns can't hurt you"), new CounterPick("Elemental Strike", "skill damage isn't reflected by Thorns") },
        ["Mirror Coat"] = new[] { new CounterPick("Restricted Instinct", "it can't cast Mirror Coat"), new CounterPick("Time Dilation", "Mirror Coat lasts half as long"), new CounterPick("Dispel", "strips its timed buffs") },
        ["Silence"] = new[] { new CounterPick("Poison", "true damage ignores Silence's damage cut"), new CounterPick("Blaze", "true damage ignores Silence's damage cut") },
        ["Equilibrium"] = new[] { new CounterPick("Shadow's Grip", "a DARK card: its hits push the meter out of the balanced zone"), new CounterPick("Sun's Grace", "a LIGHT card: its hits push the meter out of the balanced zone") },
        // Four Symbols and Solar System (21 Dec 2026): only answers the 1v1 matrix backs (Attacking Shield and White Tiger have none yet)
        ["Venus"] = new[] { new CounterPick("Knight", "your normal attacks ignore its cloud barrier and steal it (a stolen cloud doesn't burn you)") },
        ["Saturn"] = new[] { new CounterPick("Knight", "your normal attacks go past its rings") },
        ["Earth"] = new[] { Comet("Earth"), HealCut[0], HealCut[1] },
        ["Jupiter"] = new[] { HealCut[0], Comet("Jupiter") },
        ["Mars"] = new[] { Comet("Mars"), AntiBigHit[0] },
        ["Mercury"] = new[] { Comet("Mercury"), AntiStatRaise[0] },
        ["Sun Core"] = new[] { new CounterPick("Comet", "knocks every planet back, so they align less often") },
        ["Azure Dragon"] = new[] { new CounterPick("Purify", "removes the Dragon's SPD cuts and blocks new ones") },
        ["Vermilion Bird"] = new[] { HealCut[1], HealCut[0] },
        ["Black Tortoise"] = new[] { new CounterPick("Piercing Edge", "your attacks ignore part of its raised DEF") },

        // ---- barriers and HP floors
        ["Burst Barrier"] = BarrierBreak,
        ["Damaged Shield"] = BarrierBreak,
        ["Protector"] = BarrierBreak[..2],
        ["Mother of Nature"] = BarrierBreak[..2],
        ["Pawn"] = new[] { BarrierBreak[0], BarrierBreak[1], new CounterPick("Blackhole", "its Queen can't raise its stats") },
        ["Mecha Suit"] = new[] { new CounterPick("Poison", "small ticks lose little at each HP line"), new CounterPick("Flurry", "3 small hits waste less at each line"), new CounterPick("Hemorrhage", "Bleed ticks are small hits") },
        ["Ironclad"] = ManyHits,
        ["Final Countdown"] = new[] { new CounterPick("Slayer", "a % of its current HP on every attack, to finish it before time runs out"), new CounterPick("Poison", "steady % max HP damage") },

        // ---- stat raises
        ["Amplifier ATK"] = Concat(AntiStatRaise, new CounterPick("Chaotic", "its raises become drops (yours too)")),
        ["Amplifier DEF"] = Concat(AntiStatRaise, new CounterPick("Chaotic", "its raises become drops (yours too)")),
        ["Lucky Coin"] = AntiStatRaise,
        ["Song of Swiftness"] = new[] { new CounterPick("Blackhole", "it can't raise its SPD"), new CounterPick("Frostbite", "slows it back down") },
        ["Haste"] = new[] { new CounterPick("Frostbite", "slow it below you so it stops attacking twice"), new CounterPick("Song of Swiftness", "get faster than it"), new CounterPick("Blackhole", "it can't raise its SPD") },
        ["Berserker"] = new[] { new CounterPick("Blackhole", "it can't raise its ATK"), new CounterPick("Assassinate", "finishes a low-HP target with true damage") },
        ["Dominance"] = new[] { new CounterPick("Blackhole", "it can't raise its ATK"), new CounterPick("Soul Swap", "swap HP% when you are behind, which turns its bonus off") },
        ["Harmony"] = AntiStatRaise[..2],
        ["Divine Blessing"] = new[] { new CounterPick("Time Dilation", "its 5-turn blessing lasts half as long"), new CounterPick("Dispel", "strips its raised stats") },
        ["Overcharge"] = new[] { new CounterPick("Time Dilation", "its 3-turn boost lasts half as long"), new CounterPick("Dispel", "strips its raised stats") },
        ["Overload ATK"] = new[] { new CounterPick("Endurance", "40% less normal-attack damage while its ATK is at its peak"), new CounterPick("Charge Strike", "you take 20% less damage while charging"), AntiBigHit[0] },
        ["Overload DEF"] = new[] { new CounterPick("Vengeance DEF", "true damage from its own (high) DEF"), new CounterPick("Poison", "true damage ignores its DEF") },
        ["Glass Cannon"] = new[] { AntiBigHit[0], new CounterPick("Thorns", "reflects 25% of crit damage"), new CounterPick("Hex", "swaps its high ATK with its low DEF"), new CounterPick("Vengeance ATK", "true damage from its own ATK") },
        ["Precision"] = new[] { AntiBigHit[0], new CounterPick("Thorns", "reflects 25% of crit damage") },
        ["Moonblade"] = new[] { AntiBigHit[0], new CounterPick("Thorns", "reflects 25% of crit damage") },

        // ---- big hits and true damage
        ["Charge Attack"] = new[] { AntiBigHit[0], AntiBigHit[1], new CounterPick("Evasion", "dodge the big release") },
        ["Charge Strike"] = AntiBigHit,
        ["Assassinate"] = AntiBigHit,
        ["Final Gambit"] = AntiTrueDamage,
        ["Echo of Pain"] = AntiTrueDamage,
        ["Balancing Strike"] = AntiTrueDamage[..1],
        ["Vengeance ATK"] = AntiTrueDamage[..1],
        ["Vengeance DEF"] = AntiTrueDamage[..1],
        ["Celestial Influence"] = new[] { new CounterPick("Mirror Coat", "cuts the true damage it deals when Mana is gained") },

        // ---- casters
        ["Spell Echo"] = AntiCaster[..2],
        ["Mimic"] = new[] { AntiCaster[0] },
        ["Jackpot"] = new[] { AntiCaster[0], AntiCaster[1] },
        ["Prism Shift"] = new[] { AntiCaster[0], new CounterPick("Moon Priestess", "Lunar Phase cards are Dark for good and weakness-proof") },

        // ---- control and damage over time
        ["Lullaby"] = AntiControl,
        ["Frostbite"] = AntiControl,
        ["Paralysis"] = AntiControl,
        ["Hypnotize"] = AntiControl[..2],
        ["Restricted Instinct"] = AntiControl,
        ["Blaze"] = Concat(AntiDot, new CounterPick("Guts", "clears Burn when it saves you")),
        ["Poison"] = Concat(AntiDot, new CounterPick("Guts", "clears Poison when it saves you")),
        ["Hemorrhage"] = AntiDot,
        ["Elemental Fury"] = new[] { AntiDot[0] },

        // ---- stat drops and steals
        ["Breaker ATK"] = AntiStatDrop,
        ["Breaker DEF"] = AntiStatDrop,
        ["Unlucky Coin"] = AntiStatDrop,
        ["Grievous Limiter"] = AntiStatDrop,
        ["Shadow's Grip"] = AntiStatDrop[..3],
        ["Bishop"] = new[] { AntiStatDrop[0], AntiStatDrop[1], new CounterPick("Blackhole", "it can't raise the stats it takes") },
        ["Trick Room ATK"] = new[] { AntiStatDrop[0], new CounterPick("Blackhole", "it can't raise the ATK it takes"), AntiStatDrop[1] },
        ["Trick Room DEF"] = new[] { AntiStatDrop[0], new CounterPick("Blackhole", "it can't raise the DEF it takes"), AntiStatDrop[1] },
        ["Hex"] = new[] { new CounterPick("Hex", "only another Hex swaps ATK and DEF back") },

        // ---- speed
        ["Vanguard"] = new[] { new CounterPick("Rook", "lowers your own SPD (into ATK and DEF), so Vanguard gains less") },
    };

    /// <summary>A weather talent and the element that is immune to it.</summary>
    public static readonly Dictionary<string, string> WeatherImmunity = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Heatwave"] = "Fire", ["Tsunami"] = "Water", ["Deforestation"] = "Tree", ["Sandstorm"] = "Rock",
        ["Weatherstorm"] = "Lightning", ["Solar Eclipse"] = "Light", ["Lunar Eclipse"] = "Dark",
    };

    /// <summary>Answers to things that happened in a battle (see <see cref="BattleAnalyzer"/> for when each fires).</summary>
    public static class Situations
    {
        public static readonly CounterPick[] HigherAtk =
        {
            new("Trick Room ATK", "takes 80% of the ATK difference: you gain it, it loses it"),
            new("Breaker ATK", "lowers its ATK by 18% of base, stacking"),
            new("Grievous Limiter", "its ATK starts 72% lower and only slowly comes back"),
            new("Vengeance ATK", "true damage equal to 15% of its ATK"),
        };
        public static readonly CounterPick Hex = new("Hex", "swaps its high ATK with its low DEF for good");
        public static readonly CounterPick[] HigherDef =
        {
            new("Trick Room DEF", "takes 80% of the DEF difference: you gain it, it loses it"),
            new("Breaker DEF", "lowers its DEF by 14% of base, stacking"),
            new("Piercing Edge", "your normal attacks ignore 20% of its DEF"),
            new("Vengeance DEF", "true damage equal to 15% of its DEF"),
        };
        public static readonly CounterPick[] Faster =
        {
            new("Frostbite", "lowers its SPD and can Freeze it"),
            new("Vanguard", "you deal more and take less for every 5 SPD it has over you"),
            new("Rook", "being the slowest card makes your team take less damage"),
        };
        public static readonly CounterPick[] MoreHp =
        {
            new("Slayer", "every normal attack adds 5% of its current HP"),
            new("Poison", "ticks of 4% of its max HP"),
            new("Hemorrhage", "Bleed opens for 3% of its max HP on each of its attacks"),
        };
        public static readonly CounterPick[] Healing = HealCut;
        public static readonly CounterPick[] LostTurns = AntiControl;
        public static readonly CounterPick[] SkillDamage = { AntiTrueDamage[0], AntiCaster[0], AntiCaster[3], AntiCaster[1] };
        public static readonly CounterPick[] NormalDamage =
        {
            new("Endurance", "40% less normal-attack damage, with reflect"),
            new("Thorns", "reflects 20% of normal-attack damage (25% from crits)"),
            new("Blind", "half its normal attacks miss"),
            new("Counter Stance", "evade and strike back"),
        };
        public static readonly CounterPick[] Dots = AntiDot[..2];
        public static readonly CounterPick[] Reflect = { new("Shatter Shield", "Endurance reflect and Thorns can't hurt you") };
        public static readonly CounterPick[] BigHits = AntiBigHit;
        public static readonly CounterPick[] YourMisses = AntiEvasion[..3];
        public static readonly CounterPick[] TimeRanOut = { new("Final Countdown", "no enrage, and a draw counts as your win") };
        public static readonly CounterPick[] CloseLoss =
        {
            new("Soul Swap", "swaps HP% with it once when you are behind"),
            new("Balancing Strike", "true damage of 15% of your max HP while your HP% is lower"),
            new("Guts", "survive one knockout hit with 1 HP"),
        };
        public static readonly CounterPick[] Burst =
        {
            AntiBigHit[0],
            new("Guts", "survive one knockout hit with 1 HP"),
            new("Protector", "a barrier, DEF and damage cut when your HP drops below 30%"),
            AntiBigHit[1],
        };
    }

    /// <summary>Every talent name used above, to check them against the game's talents.</summary>
    public static IEnumerable<string> AllNames()
    {
        foreach (var kv in ByEnemyTalent) { yield return kv.Key; foreach (var c in kv.Value) yield return c.Talent; }
        foreach (var w in WeatherImmunity.Keys) yield return w;
        foreach (var f in typeof(Situations).GetFields())
        {
            if (f.GetValue(null) is CounterPick[] arr) foreach (var c in arr) yield return c.Talent;
            else if (f.GetValue(null) is CounterPick one) yield return one.Talent;
        }
    }

    static CounterPick[] Concat(CounterPick[] a, params CounterPick[] b) => a.Concat(b).ToArray();
}
