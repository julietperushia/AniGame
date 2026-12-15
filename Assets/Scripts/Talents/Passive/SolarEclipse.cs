using UnityEngine;

/// <summary>Weather talent (Dec 2026): Light cards are immune; see <see cref="WeatherTalent"/>.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/SolarEclipse")]
public class SolarEclipse : WeatherTalent
{
    public override string DefaultName => "Solar Eclipse";
    public override CardElement WeatherElement => CardElement.Light;
}
