// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Hud.Crafting.Enhancing;

/// <summary>What the enhance tab means now for the chosen piece: the next step, its odds, its price and why it cannot run.</summary>
/// <param name="Step">The next step, or null when the piece takes none.</param>
/// <param name="Level">The piece's level.</param>
/// <param name="Odds">What the server rolls, with the picked scroll when it applies and is carried.</param>
/// <param name="ScrollItemId">The picked scroll that applies to the step, or 0.</param>
/// <param name="Reason">The text key of why the forge cannot start, or null.</param>
/// <param name="WearOnly">Whether a level raises the durability alone.</param>
/// <param name="ValueNow">The stat share in percent, or the durability, now.</param>
/// <param name="ValueNext">The same after the step.</param>
/// <param name="Affordable">Whether the gold covers the step.</param>
/// <param name="Payable">How many attempts the bag and purse pay for at this step's price.</param>
internal readonly record struct EnhancePlan(
    EnhancementStep? Step,
    byte Level,
    ForgeOdds Odds,
    uint ScrollItemId,
    string? Reason,
    bool WearOnly,
    long ValueNow,
    long ValueNext,
    bool Affordable,
    int Payable)
{
    /// <summary>Gets whether an attempt could destroy the piece, with the scroll that is picked and carried.</summary>
    public bool CanBreak => this.Step is not null && this.Odds.Destroy > 0;

    /// <summary>Gets whether the forge can start, with the hammer <paramref name="working"/> or not.</summary>
    public bool CanStart(bool working) => !working && this.Step is not null && this.Reason is null;
}
