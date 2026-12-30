// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;
using Carbon.Simulation.Fishing;

namespace Carbon.Application.World.Players.Activities;

/// <summary>The contest on one line (ADR-208). The fish is known here and nowhere else until it is landed.</summary>
/// <param name="setup">What the angler was sent.</param>
/// <param name="fishId">The fish that took the bait.</param>
/// <param name="grams">Its weight, rolled at the strike.</param>
/// <param name="size">The size of that weight.</param>
/// <param name="startTick">The tick of the strike, which the pace is counted from.</param>
internal sealed class FishFight(FishFightSetup setup, uint fishId, uint grams, FishSize size, ulong startTick)
{
    private FishFightState _state = FishFightRule.Start(setup);

    public FishFightSetup Setup { get; } = setup;

    public uint FishId { get; } = fishId;

    public uint Grams { get; } = grams;

    public FishSize Size { get; } = size;

    public ulong StartTick { get; } = startTick;

    /// <summary>Gets where the contest stands; the rule moves it in place.</summary>
    public ref FishFightState State => ref _state;

    /// <summary>Gets the steps of time passed since the strike.</summary>
    public long Elapsed(ulong tick, ushort tickRate) => (long)((tick - this.StartTick) * FishFightRule.StepsPerSecond / tickRate);
}
