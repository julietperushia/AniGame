using System.Text.Json;
using System.Text.Json.Serialization;

namespace BattleLogAnalyzer.Models;

// The DATA block the game writes at the end of a saved battle log (Assets/Scripts/Battle/BattleLogFile.cs, format v1).

public class BattleData
{
    public string? Format { get; set; }
    public int Version { get; set; }
    public string? SavedAt { get; set; }
    public string? Game { get; set; }
    public string? Mode { get; set; }
    public string? Result { get; set; }
    public int Location { get; set; }
    public int Floor { get; set; }
    public int Rounds { get; set; }
    public string? State { get; set; }
    /// <summary>v3 (25 Dec 2026): the battle's random seed (0: not saved). With the log's numbers it replays the battle exactly.</summary>
    public int? Seed { get; set; }
    /// <summary>v3: a campaign floor battle (Aura Farming's instant win works only there).</summary>
    public bool? CampaignFloor { get; set; }
    public Dictionary<string, double>? Rules { get; set; }
    public Dictionary<string, JsonElement>? Balance { get; set; }
    public List<SideData> Sides { get; set; } = new();
    public List<EventData> Events { get; set; } = new();
}

public class SideData
{
    public string? Side { get; set; }
    public string? Name { get; set; }
    public bool Team { get; set; }
    public string? Rarity { get; set; }
    public int Tier { get; set; }
    public string? Element { get; set; }
    public Dictionary<string, double>? Start { get; set; }
    public Dictionary<string, double>? End { get; set; }
    public List<CardData>? Cards { get; set; }
    public List<TalentData> Talents { get; set; } = new();
    /// <summary>v3 (25 Dec 2026): the element when the battle began (Element is the one at the end).</summary>
    public string? StartElement { get; set; }
    /// <summary>v3 (25 Dec 2026): the talent names when the battle began (Gamble and Mimic add more during it).</summary>
    public List<string>? StartTalents { get; set; }
    /// <summary>v3: the player's battle buffs ("secondWind", "strongestHero" chances).</summary>
    public Dictionary<string, double>? Buffs { get; set; }
}

public class CardData
{
    public string? Name { get; set; }
    public string? Rarity { get; set; }
    public string? Element { get; set; }
    public int Hp { get; set; }
    public int Atk { get; set; }
    public int Def { get; set; }
    public int Spd { get; set; }
    public int CritRate { get; set; }
    public int CritDamage { get; set; }
    public int Evasion { get; set; }
    public List<string> Talents { get; set; } = new();
    /// <summary>v3: turns per round (a boss alone against a team acts 3 times).</summary>
    public int? ActionsPerRound { get; set; }
    /// <summary>v3: this card's element when the battle began (Prism Shift and weather can change it).</summary>
    public string? StartElement { get; set; }
    /// <summary>v3: this card's talent names when the battle began.</summary>
    public List<string>? StartTalents { get; set; }
}

public class TalentData
{
    public string? Name { get; set; }
    public string? ClassName { get; set; }
    public bool Active { get; set; }
    public string? Series { get; set; }
    public string? Group { get; set; }
    public string? Owner { get; set; }
    public double Power { get; set; }
    public string? Description { get; set; }
    public Dictionary<string, JsonElement>? Fields { get; set; }
    /// <summary>Log v2: fields where a smaller number is better ("lower") or neither is ("tradeoff"); others: bigger is better.</summary>
    public Dictionary<string, string>? Better { get; set; }
}

public class EventData
{
    [JsonPropertyName("r")] public int Round { get; set; }
    [JsonPropertyName("t")] public string? Type { get; set; }
    [JsonPropertyName("a")] public string? Actor { get; set; }
    [JsonPropertyName("g")] public string? Target { get; set; }
    [JsonPropertyName("m")] public string? Member { get; set; }
    [JsonPropertyName("n")] public int Amount { get; set; }
    [JsonPropertyName("k")] public string? Kind { get; set; }
    [JsonPropertyName("c")] public bool Crit { get; set; }
    [JsonPropertyName("miss")] public bool Miss { get; set; }
    [JsonPropertyName("s")] public string? Skill { get; set; }
    [JsonPropertyName("tag")] public string? Tag { get; set; }
    /// <summary>Log v2: the talent whose effect made this event (none = a plain attack or the rules).</summary>
    [JsonPropertyName("src")] public string? Source { get; set; }
    [JsonPropertyName("el")] public double? Element { get; set; }
    [JsonPropertyName("hp")] public int[]? Hp { get; set; }
    [JsonPropertyName("sh")] public int[]? Shield { get; set; }
    [JsonPropertyName("mp")] public int[]? Mana { get; set; }
    [JsonPropertyName("moon")] public int? Moon { get; set; }
    [JsonPropertyName("bal")] public int? Balance { get; set; }
    [JsonPropertyName("notes")] public int[]? Notes { get; set; }
    [JsonPropertyName("x")] public string? Text { get; set; }
}
