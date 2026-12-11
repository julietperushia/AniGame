using System;

/// <summary>
/// A talent number that defines what the talent IS (Flurry's 3 hits, the coins' d20 and jackpot range...):
/// the Talent Balancer measures the talent but never changes this number (Dec 2026).
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public class BalancerFixedAttribute : Attribute { }
