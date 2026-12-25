// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>Material use over the run.</summary>
/// <param name="Code">Item code.</param>
/// <param name="Tier">Item tier.</param>
/// <param name="Obtained">Units obtained.</param>
/// <param name="Consumed">Units used by crafts and upgrades.</param>
/// <param name="Sold">Units sold.</param>
/// <param name="Held">Units held at the end.</param>
internal sealed record MaterialRow(string Code, int Tier, long Obtained, long Consumed, long Sold, long Held)
{
    /// <summary>Gets the used share.</summary>
    public double UsedShare => this.Obtained <= 0 ? 0d : (double)this.Consumed / this.Obtained;
}
