// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Growth;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Progression;

/// <summary>
/// The primary attributes a player buys with Potential and takes back (ADR-080, ADR-081). Called only under the world lock.
/// </summary>
internal sealed class AttributeAllocation
{
    private readonly WorldSimulation _simulation;
    private readonly DerivedStats _derived;
    private readonly Action<PlayerState> _markCharacterDirty;

    /// <summary>Initializes a new instance of the <see cref="AttributeAllocation"/> class.</summary>
    /// <param name="simulation">World simulation (player health components).</param>
    /// <param name="derived">The progression tuning in use and what recomputes the stats.</param>
    /// <param name="markCharacterDirty">Queues a character for persistence.</param>
    public AttributeAllocation(WorldSimulation simulation, DerivedStats derived, Action<PlayerState> markCharacterDirty)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _derived = derived ?? throw new ArgumentNullException(nameof(derived));
        _markCharacterDirty = markCharacterDirty ?? throw new ArgumentNullException(nameof(markCharacterDirty));
    }

    /// <summary>
    /// Purchases <paramref name="requested"/> upgrade steps on <paramref name="attribute"/> by spending Potential (TN, ADR-080).
    /// </summary>
    public OpStatus TryAllocate(PlayerState state, PrimaryAttributeId attribute, ushort requested)
    {
        ArgumentNullException.ThrowIfNull(state);
        ProgressionConfig config = _derived.Config;
        if (config.Attributes.Get(attribute) is null)
        {
            return OpStatus.Invalid;
        }

        if (requested is 0 or > 1000)
        {
            return OpStatus.Invalid;
        }

        AttributeCostConfig costCurve = config.AttributeSteps.GetAttributeCost(attribute);
        uint currentSteps = state.Progression.GetAttribute(attribute);
        uint remaining = config.AttributeSteps.GetRemainingSteps(attribute, currentSteps, state.Power);
        if (remaining == 0U || requested > remaining)
        {
            return OpStatus.Conflict;
        }

        ulong cost = costCurve.ComputeBatchCost(currentSteps, requested);
        if (state.Potential < cost)
        {
            return OpStatus.Conflict;
        }

        state.Potential -= cost;
        state.Progression.AddAttribute(attribute, requested);
        this.ApplyChange(state);
        return OpStatus.Ok;
    }

    /// <summary>
    /// Resets all 9 direct primary attributes to <c>0</c> and refunds 100% of spent Potential (<c>TN</c>) using
    /// 128-bit saturating arithmetic, preserving <c>Power</c> (<c>SM</c>), learned skills, equipped skill slots, and
    /// active timed training (ADR-081). Refuses with <see cref="OpStatus.Conflict"/> when no attribute steps are allocated.
    /// </summary>
    public OpStatus TryReset(PlayerState state, out ulong refundedPotential)
    {
        ArgumentNullException.ThrowIfNull(state);
        refundedPotential = 0UL;
        if (state.Progression.GetTotalSpentAttributePoints() == 0)
        {
            return OpStatus.Conflict;
        }

        ulong refund = _derived.Config.AttributeSteps.ComputeTotalSpentPotential(state.Progression.AttributePoints);
        Clear(state.Progression);
        UInt128 nextPotential = (UInt128)state.Potential + refund;
        state.Potential = nextPotential >= ulong.MaxValue ? ulong.MaxValue : (ulong)nextPotential;
        refundedPotential = refund;
        this.ApplyChange(state);
        return OpStatus.Ok;
    }

    /// <summary>
    /// Recomputes stats after an allocation change. Raised maxima grant the difference (a Vitality point heals the HP it
    /// adds); lowered maxima clamp the current values.
    /// </summary>
    public void ApplyChange(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        (float Health, float Mana, float Stamina) previousMax = VitalPools.Capture(state);
        _derived.Recompute(state);
        VitalPools.AddGrowth(_simulation, state, previousMax);
        state.IsStatsDirty = true;
        _markCharacterDirty(state);
    }

    // Sets every attribute allocation to 0.
    private static void Clear(CharacterProgressionState progression)
    {
        for (int i = 0; i < CharacterProgressionState.MaxAttributeSlots; i++)
        {
            progression.SetAttribute((PrimaryAttributeId)i, 0);
        }
    }
}
