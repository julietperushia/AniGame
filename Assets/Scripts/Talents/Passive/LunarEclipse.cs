using UnityEngine;

/// <summary>Weather talent (Dec 2026): Dark cards are immune; see <see cref="WeatherTalent"/>.</summary>
[CreateAssetMenu(menuName = "Talents/Passive/LunarEclipse")]
public class LunarEclipse : WeatherTalent
{
    public override string DefaultName => "Lunar Eclipse";
    public override CardElement WeatherElement => CardElement.Dark;
}
