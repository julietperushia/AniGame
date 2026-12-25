// AniGame Battle Simulator: stand-ins for game classes the battle code touches outside the battle (the save, the player's art).
public static partial class PlayerProfile
{
    /// <summary>The player's picture for a card (the simulator draws nothing).</summary>
    public static Card Art(CardInstance card, BuildData build) => null;
}
