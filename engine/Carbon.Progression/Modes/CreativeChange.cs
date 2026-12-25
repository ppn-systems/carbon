// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Modes;

/// <summary>The answer of <see cref="CreativeModeRule.OnChange"/>.</summary>
/// <param name="Kind">Whether the players are switched at all.</param>
/// <param name="Creative">The mode every player is switched to.</param>
/// <param name="KeepsFlight">Whether a player who flies goes on flying, where the mode is creative.</param>
/// <param name="EndsGodMode">Whether god mode ends with the change, as it does where the cheats are locked.</param>
public readonly record struct CreativeChange(CreativeChangeKind Kind, bool Creative, bool KeepsFlight, bool EndsGodMode)
{
    /// <summary>Gets how a player stands after the change.</summary>
    /// <param name="wasFlying">Whether the player flew before it.</param>
    public CreativeStanding StandingOf(bool wasFlying) =>
        CreativeModeRule.OnSwitch(this.Creative, this.KeepsFlight && wasFlying);
}
