using UnityEngine;

/// <summary>Weather talent (Dec 2026): Water cards are immune; see <see cref="WeatherTalent"/>.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Tsunami")]
public class Tsunami : WeatherTalent
{
    public override string DefaultName => "Tsunami";
    public override CardElement WeatherElement => CardElement.Water;
}
