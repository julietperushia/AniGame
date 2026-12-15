using UnityEngine;

/// <summary>Weather talent (Dec 2026): Fire cards are immune; see <see cref="WeatherTalent"/>.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Heatwave")]
public class Heatwave : WeatherTalent
{
    public override string DefaultName => "Heatwave";
    public override CardElement WeatherElement => CardElement.Fire;
}
