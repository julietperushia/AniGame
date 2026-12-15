using UnityEngine;

/// <summary>Weather talent (Dec 2026): Rock cards are immune; see <see cref="WeatherTalent"/>.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Sandstorm")]
public class Sandstorm : WeatherTalent
{
    public override string DefaultName => "Sandstorm";
    public override CardElement WeatherElement => CardElement.Rock;
}
