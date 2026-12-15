using UnityEngine;

/// <summary>Weather talent (Dec 2026): Lightning cards are immune; see <see cref="WeatherTalent"/>.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Weatherstorm")]
public class Weatherstorm : WeatherTalent
{
    public override string DefaultName => "Weatherstorm";
    public override CardElement WeatherElement => CardElement.Lightning;
}
