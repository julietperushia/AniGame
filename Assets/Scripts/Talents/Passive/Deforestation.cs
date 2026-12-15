using UnityEngine;

/// <summary>Weather talent (Dec 2026): Tree cards are immune; see <see cref="WeatherTalent"/>.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/Deforestation")]
public class Deforestation : WeatherTalent
{
    public override string DefaultName => "Deforestation";
    public override CardElement WeatherElement => CardElement.Tree;
}
