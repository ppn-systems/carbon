// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>One legal build.</summary>
/// <param name="Tier">Gear tier.</param>
/// <param name="Level">Character level.</param>
/// <param name="Forge">Forge level of every piece.</param>
/// <param name="Enchanted">Whether every piece carries its best legal enchant set.</param>
/// <param name="Power">Strength.</param>
internal sealed record BuildRow(int Tier, int Level, byte Forge, bool Enchanted, Power Power)
{
    /// <summary>Gets the power index.</summary>
    public double PowerIndex => this.Power.Index;

    /// <summary>Gets a short label.</summary>
    public string Name => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"tier {this.Tier} +{this.Forge}{(this.Enchanted ? " enchanted" : string.Empty)} @ L{this.Level}");
}
