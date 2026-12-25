// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>Gold flows over an equivalent-stage band.</summary>
/// <param name="MinLevel">First stage.</param>
/// <param name="MaxLevel">Last stage.</param>
/// <param name="Hours">Play hours in the band.</param>
/// <param name="MonsterGold">Gold looted.</param>
/// <param name="VendorSales">Gold from selling.</param>
/// <param name="CraftingFees">Station fees.</param>
/// <param name="VendorBuys">Vendor purchases (materials, fuel, consumables).</param>
/// <param name="Repairs">Repairs.</param>
/// <param name="Forge">Forge fees.</param>
/// <param name="Enchanting">Enchant fees.</param>
/// <param name="DeathLoss">Gold dropped on death.</param>
/// <param name="GoldAtEnd">Wallet at the band's end.</param>
internal sealed record GoldBandRow(
    int MinLevel,
    int MaxLevel,
    double Hours,
    long MonsterGold,
    long VendorSales,
    long CraftingFees,
    long VendorBuys,
    long Repairs,
    long Forge,
    long Enchanting,
    long DeathLoss,
    long GoldAtEnd)
{
    /// <summary>Gets the gold in.</summary>
    public long Faucets => this.MonsterGold + this.VendorSales;

    /// <summary>Gets the gold out.</summary>
    public long Sinks => this.CraftingFees + this.VendorBuys + this.Repairs + this.Forge + this.Enchanting + this.DeathLoss;

    /// <summary>Gets the net gold per hour.</summary>
    public double NetPerHour => this.Hours <= 0d ? 0d : (this.Faucets - this.Sinks) / this.Hours;

    /// <summary>Gets the share of faucet gold the sinks removed.</summary>
    public double SinkShare => this.Faucets <= 0 ? 0d : (double)this.Sinks / this.Faucets;
}
