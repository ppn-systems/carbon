// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Replication;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Stamina;

namespace Carbon.Application.World.Stamina;

/// <summary>
/// Server-authoritative stamina (ADR-033): validates every physical action against the player's
/// <see cref="StaminaMeter"/>, drains sprint and build work, regenerates after the delay (slower while moving, tired or
/// hungry), and pushes exhaustion and refusals to the owning client. Runs inside the world tick lock.
/// </summary>
internal sealed class StaminaService
{
    private readonly WorldSimulation _simulation;
    private readonly OutboundTickBuffer _outbound;

    /// <summary>Initializes a new instance of the <see cref="StaminaService"/> class.</summary>
    /// <param name="simulation">World simulation (needs components).</param>
    /// <param name="config">Stamina tuning.</param>
    /// <param name="outbound">Outbound buffer for status pushes.</param>
    public StaminaService(WorldSimulation simulation, StaminaConfig config, OutboundTickBuffer outbound)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        this.Config = config ?? throw new ArgumentNullException(nameof(config));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
    }

    /// <summary>Gets the tuning the world currently runs on.</summary>
    public StaminaConfig Config { get; private set; }

    /// <summary>Swaps in new tuning (ADR-014 hot reload). Current meters keep their values.</summary>
    /// <param name="config">New tuning.</param>
    public void Reconfigure(StaminaConfig config) => this.Config = config ?? throw new ArgumentNullException(nameof(config));

    /// <summary>Gets the stamina cost of one primary swing with the item in <paramref name="activeSlot"/>.</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="activeSlot">Held slot.</param>
    /// <returns>The swing cost.</returns>
    public float GetSwingCost(ItemRules rules, in ItemSlot activeSlot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ItemArchetype? item = !activeSlot.IsEmpty && activeSlot.Quantity > 0 && rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? def)
            ? def
            : null;
        return this.Config.GetSwingCost(item);
    }

    /// <summary>
    /// Gets the stamina cost of one primary swing by <paramref name="state"/> with <paramref name="activeSlot"/>, lowered
    /// by the player's Lightweight lines and, for a tool, Steady Grip lines (ADR-052; at most half the cost).
    /// </summary>
    /// <param name="state">Player.</param>
    /// <param name="rules">Item rules.</param>
    /// <param name="activeSlot">Held slot.</param>
    /// <returns>The swing cost.</returns>
    public float GetSwingCost(PlayerState state, ItemRules rules, in ItemSlot activeSlot)
    {
        ArgumentNullException.ThrowIfNull(state);
        float cost = this.GetSwingCost(rules, in activeSlot);
        ref readonly EnchantProfile enchants = ref state.Enchants;
        float reduction = enchants.Fraction(EnchantEffect.StaminaCostPercent);
        if (!activeSlot.IsEmpty && rules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? def) && def.Category == ItemCategory.Tool)
        {
            reduction += enchants.Fraction(EnchantEffect.ToolStaminaPercent);
        }

        return cost * (1f - Math.Clamp(reduction, 0f, 0.5f));
    }

    /// <summary>
    /// Pays for a discrete action. A refused action is counted (the client flashes the bar) and must not run. A dead
    /// player (ADR-031) cannot act: the action is refused without counting.
    /// </summary>
    /// <param name="state">Player.</param>
    /// <param name="cost">Stamina cost.</param>
    /// <returns><see langword="true"/> when paid.</returns>
    public bool TrySpend(PlayerState state, float cost)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsDead)
        {
            return false;
        }

        if (state.IsCreative)
        {
            return true;
        }

        if (state.Stamina.TrySpend(cost, this.Config))
        {
            if (cost > 0f)
            {
                state.IsStatsDirty = true;
            }

            return true;
        }

        state.StaminaRefusals++;
        state.IsStatsDirty = true;
        return false;
    }

    // The client predicts sprint and swim drain (not build work), so for those the bar goes out at the regular rate, and
    // at once only when it runs dry.
    private void SyncIfDrainedEmpty(PlayerState state)
    {
        if (state.Stamina.IsExhausted)
        {
            state.IsStatsDirty = true;
        }
    }

    /// <summary>Drains one tick of sprinting; returns whether the player may sprint this tick.</summary>
    /// <param name="state">Player.</param>
    /// <param name="deltaSeconds">Tick length.</param>
    /// <returns><see langword="true"/> when sprinting.</returns>
    public bool TrySprint(PlayerState state, float deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsDead)
        {
            return false;
        }

        if (state.IsCreative)
        {
            return true;
        }

        if (!state.Stamina.TryDrain(this.Config.SprintDrainPerSecond * deltaSeconds, this.Config))
        {
            return false;
        }

        this.SyncIfDrainedEmpty(state);
        return true;
    }

    /// <summary>Gets whether a build or demolition job may make progress this tick.</summary>
    /// <param name="state">Player.</param>
    /// <returns><see langword="false"/> while dead, exhausted or empty.</returns>
    public bool CanWork(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return !state.IsDead && (state.IsCreative || this.Config.BuildWorkPerSecond <= 0f || state.Stamina.CanSprint);
    }

    /// <summary>Drains the stamina of one tick of build or demolition work that made progress.</summary>
    /// <param name="state">Player.</param>
    /// <param name="deltaSeconds">Tick length.</param>
    public void DrainWork(PlayerState state, float deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsCreative)
        {
            return;
        }

        if (state.Stamina.TryDrain(this.Config.BuildWorkPerSecond * deltaSeconds, this.Config) && this.Config.BuildWorkPerSecond > 0f)
        {
            state.IsStatsDirty = true;
        }
    }

    /// <summary>
    /// Advances one fixed tick using shared <see cref="StaminaTick.Step"/> rules (ADR-032, ADR-033, DUP-5):
    /// sprint drain takes priority over swimming strokes, otherwise regenerates after the delay.
    /// </summary>
    public StaminaTickOutcome StepTick(
        PlayerState state,
        float deltaSeconds,
        bool wantsSprint,
        bool isSwimming,
        bool isMoving,
        float effectScale = 1f)
    {
        ArgumentNullException.ThrowIfNull(state);
        (RestState fatigue, HungerState hunger) = this.ReadNeedsState(state);
        StaminaTickInput input = new(
            deltaSeconds,
            state.Stats.MaxStamina,
            wantsSprint,
            isSwimming,
            isMoving,
            state.RestMode != Contracts.Entities.RestMode.None,
            fatigue,
            hunger,
            effectScale,
            state.IsDead);
        StaminaTickOutcome result = StaminaTick.Step(ref state.Stamina, this.Config, in input);
        if (result.IsDrained)
        {
            this.SyncIfDrainedEmpty(state);
        }

        return result;
    }

    /// <summary>
    /// Regenerates one tick: nothing during the regen delay, then the still or moving rate scaled by rest, fatigue and
    /// hunger and
    /// status effects. A dead player does not regenerate; respawn refills the meter.
    /// </summary>
    /// <param name="state">Player.</param>
    /// <param name="deltaSeconds">Tick length.</param>
    /// <param name="isMoving">Whether the player moved this tick.</param>
    /// <param name="effectScale">Stamina regen multiplier from status effects (ADR-029); 1 without effects.</param>
    public void Regenerate(PlayerState state, float deltaSeconds, bool isMoving, float effectScale = 1f)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsDead)
        {
            return;
        }

        (RestState fatigue, HungerState hunger) = this.ReadNeedsState(state);
        StaminaRegenContext context = new(isMoving, state.RestMode != Contracts.Entities.RestMode.None, fatigue, hunger, effectScale);
        state.Stamina.Regenerate(deltaSeconds, state.Stats.MaxStamina, this.Config.GetRegenPerSecond(in context), this.Config);
    }

    private (RestState Fatigue, HungerState Hunger) ReadNeedsState(PlayerState state)
    {
        if (_simulation.Entities.TryGetComponent(state.Entity, out NeedsComponent needs))
        {
            return (needs.Fatigue, needs.Hunger);
        }

        return (RestState.Rested, HungerState.Fed);
    }

    /// <summary>Queues a <c>StaminaStatusSync</c> when exhaustion or the refusal count changed since the last push.</summary>
    /// <param name="state">Player.</param>
    public void QueueStatusIfChanged(PlayerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        (bool Exhausted, uint Refusals) current = (state.Stamina.IsExhausted, state.StaminaRefusals);
        if (current == state.StaminaStatusSent)
        {
            return;
        }

        state.StaminaStatusSent = current;
        _outbound.Pending.StaminaStatuses.Add(new OutboundStaminaStatus(state.Session.ConnectionId, current.Exhausted, current.Refusals));
    }
}
